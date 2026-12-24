# Design: data pipeline

**Goal:** never hand-copy 200+ challenges, ~40 environments and ~100 monsters. Generate the
tables from the game, layer hand-curated data and the logic file on top, and produce one catalog
for the apworld. The client gets what it needs from slot data.

```
RoR2 (with mod, dev build)                 repo
──────────────────────────                 ────
ap_dump console command  ─────────────▶  data/dump/game_dump.json         (generated, committed)
                                         data/logic_overrides.yaml         (hand-curated: names, specials, trackers, ...)
                                         data/logic.txt                    (hand-curated: all logic and tags, since M11)
                                         data/id_registry.json             (append-only, committed)
                                                      │
                                         tools/build_catalog.py  (+ tools/logic_file.py)
                                                      │
                                                      ▼
                                   apworld/ror2_challenges/catalog.json ──▶ slot data ──▶ client
```

## 1. `ap_dump` (in the client mod, dev only)

Runs after the catalogs load (`RoR2Application.onLoadFinished`) and writes JSON with:

| Section | Fields | Source |
|---|---|---|
| `achievements` | identifier, nameToken→English, descriptionToken→English, unlockableRewardIdentifier, prerequisite, lunarCoinReward, trackerType, serverTrackerType, requiredExpansion (via the reward's unlockable) | `AchievementManager` + `Language.GetString` |
| `unlockables` | cachedName, nameToken→English, expansion, kind (character, skill, skin, item, equipment, artifact, other), linked object (SurvivorDef, SkillDef + family, SkinDef + body, ItemDef, EquipmentDef, ArtifactDef) | `UnlockableCatalog` + reverse lookups from the survivor, skill, skin, item, equipment and artifact catalogs |
| `survivors` | cachedName, bodyPrefab name, displayName, unlockableDef (or null = default), requiredExpansion, hidden | `SurvivorCatalog` |
| `scenes` | cachedName, nameToken→English, sceneType, stageOrder, requiredExpansion, validForRandomSelection, destinations, looped destinations | `SceneCatalog` |
| `bodies` | every body: name, display name, subtitle, champion, survivor, logbook entry, expansion | `BodyCatalog` + `DeathRewards.logUnlockableDef` |
| `spawn_pools` | every `DccsPool` asset: categories (Standard / Family / VoidInvasion), entries with required expansions | Addressables |
| `spawn_tables` | every `DirectorCardCategorySelection`: categories and cards (body, weight, minimum stage completions, unlockable conditions) | Addressables |
| `portals` | every portal prefab: destination, "use next stage", alternate-path tier destinations | Addressables + `SceneExitController` |
| `survivors[].skill_slots` (M9) | each survivor's skill slots: slot (primary/secondary/utility/special, or the slot's own name for passives), family, variants with their unlockable, default variant | `SkillLocator` + `GenericSkill` |
| `interactables` (M6) | every InteractableSpawnCard: prefab, display-name token, English name, cost, director cost, spawn limit, components | Addressables |
| `portal_spawners` (M4) | every `PortalSpawner` on teleporters, shrines and mission prefabs: which portal, spawn chance, valid stages and stage tiers, minimum cleared stages, required and banned event flags, required expansion, and the component that drives it | Addressables |
| `music_tracks` (M10) | every music track: name, comment (often the song title), sound bank and the Wwise states it sets; scenes also list their `main_track` and `boss_track` | `MusicTrackCatalog`, `SceneCatalog` |
| `teleporter_sounds` (M10) | every Wwise event, state and sound name on the teleporter prefabs | Addressables |
| `endings` | GameEndingDef cachedName, isWin | `GameEndingCatalog` |
| `meta` | game build id, mod version, dump time | |

`data/achievements_snapshot.csv` in this repo is a preview of the `achievements` section, made by
reading the decompiled attributes directly (each tracker's base class, body and scene references).
It was the head start on logic; the build no longer reads it.

## 2. `logic_overrides.yaml` and `logic.txt` (hand-curated)

Since M11, **`data/logic.txt` holds all logic and tags**: every location's, environment's and
ending's requirements in a plain AND/OR notation (its header explains it), spawn lists for monsters
and interactables, groups such as `Can Win`, and per-difficulty lines (`requires (hard):`).
`tools/logic_file.py` parses it, checks every name against the catalog, and compiles it into
expression trees (`catalog["logic"]`, plus `catalog["logic_difficulty"]` for the differences of
other levels). The build fails with the line number of anything wrong. Its first version was
exported (by a since-removed tool) from the rules `logic_overrides.yaml` used to hold; those rules
were removed on 2026-10-27.

`data/logic_overrides.yaml` holds what can't be derived from the dump and isn't logic: display
name fixes, scene variants, realms and floating stages, endings, special monsters and bosses,
final bosses, interactables, custom challenges and skill challenges with their trackers, elite
types, music and traps.

A validator fails the build if an override names an unknown identifier, scene, body or item.
That's how we notice game updates that rename things.

### Kill checks from spawn data (M3.1)

Normal monsters and teleporter bosses are **generated**: every body in a stage pool's "Standard"
category becomes a kill check. Bodies are grouped by logbook entry (or display name) and given
logic from the scenes they spawn in and their minimum stage completions. Special monsters and
special bosses are curated in `logic_overrides.yaml` (`special_monsters`, `special_bosses`). The
current split, 43 / 16 / 14 / 13, matches the in-game breakdown. The table below is kept as the
reference for multi-phase bosses.

### Boss table: one entry per encounter

The dump's `bodies` section lists every champion **body**, and several bosses span multiple
bodies. `logic_overrides.yaml` must define each boss as an encounter: its id, its display name,
the **final** body whose death counts, and where it can appear. The build fails if a champion
body from the dump is neither counted, nor aliased, nor explicitly ignored, so new DLC phases
can't slip through. Candidates from the 2026-10-15 dump:

| Boss | Bodies in the dump | Counting body |
|---|---|---|
| Mithrix | `BrotherBody`, `BrotherThroneBody`, `BrotherHurtBody`, `BrotherPhantomBody`; `BrotherBodyLogbook` (ignore), `ITBrotherBody` (Simulacrum, ignore) | `BrotherHurtBody` (confirmed by the playtest order) |
| Voidling | `MiniVoidRaidCrabBodyBase`, `...Phase1`, `...Phase2`, `...Phase3` | `MiniVoidRaidCrabBodyPhase3` (to verify) |
| False Son | `FalseSonBossBody`, `FalseSonBossBodyLunarShard`, `FalseSonBossBodyBrokenLunarShard` | to verify in game |
| Echo of Providence | `ProvBody`, `ProvDesperationBody`, `ProvFinalBody`, `ProvStationaryBody` | probably `ProvFinalBody`, to verify |
| Anima Harvester | `ReaperBody`, `ReaperBossBody`, `ReaperBossMalachiteBody` | to verify |
| Solus Heart | `SolusHeartBody`, `SolusHeartBody_Offering`; `SolusHeartBody_Logbook` (ignore) | to verify |
| Solus Wing | `SolusWingBody`; `SolusWingLogbookBody` (ignore) | `SolusWingBody` |
| Lynx Totem | `TotemBody`, `TotemMergedBody` | to verify |
| Corroded Wurms | `GildedWurmLaserBody`, `GildedWurmOrbBody` (two worms, one fight?) | to verify: both dead, or either |
| Twisted Scavenger | `ScavLunar1Body` … `ScavLunar4Body` (one appears per run) | any of the four |
| Void Devastator | `VoidMegaCrabBody`; `VoidMegaCrabAllyBody` (ally, ignore) | `VoidMegaCrabBody` |

Verify the "to verify" rows by reading each boss's log order in a playtest, the same way the
Mithrix order was found.

## 3. `id_registry.json` (append-only)

```json
{
  "items":     { "unlock:Characters.Mage": 1000, "unlock:Skills.Huntress.Snipe": 1101, "env:golemplains": 2413, "filler:LunarCoins": 2900 },
  "locations": { "ach:FreeMage": 10006, "win:Mage": 11202, "kill:Mithrix": 12076, "elite:Fire": 14300 }
}
```

`build_catalog.py` gives new keys the next free ID in their block and **never** changes or reuses
an existing ID. Keys that disappear from the game get marked `"retired": true` and stay reserved.

### ID stability

AP save files and in-progress multiworlds reference IDs, so a game patch that adds challenges
must not shift existing ones. Keying by the game's stable string identifiers (achievement
identifier, unlockable name, scene `cachedName`, body name), plus the append-only registry,
guarantees that.

## 4. `build_catalog.py`

Run it with the Archipelago venv's Python, which has PyYAML for the overrides file:

```bash
../Archipelago/.venv/Scripts/python.exe tools/build_catalog.py          # rebuild
../Archipelago/.venv/Scripts/python.exe tools/build_catalog.py --check  # fail if outputs are stale
```

Inputs: the game dump, the overrides, `data/logic.txt`, and the registry. Outputs:

- `apworld/ror2_challenges/catalog.json`: survivors, environments (scenes, stage tier,
  shufflable), endings, kill bodies, elite types, custom challenges, default skills, music,
  final bosses, interactables, items (`key`, `name`, `id`, `kind`, `payload`, `survivor`,
  `expansions`), locations (`key`, `name`, `id`, `kind`, `category`, `expansions`, `tags`), and
  the compiled logic.
- An updated `data/id_registry.json`, which keeps the M2 IDs.

Derived automatically: each challenge's category (from the reward) and expansions (the reward's,
and its survivor's: from skill/skin rewards, or from a survivor-unlock prerequisite), the
monsters (from the stage spawn pools), and interactables' DLCs (from their pools). The build fails
on unknown scenes, endings, survivors or items in the overrides, on duplicate names, on any
champion body that is neither part of a boss nor explicitly ignored, and on any problem in
`data/logic.txt`.

The apworld reads `catalog.json` with `pkgutil.get_data`, which works inside a zipped
`.apworld`. **The client does not embed the catalog**: it receives the tables it needs in slot
data (see the apworld design).

Current output (2026-12-24, catalog `m14-12`): items are 20 survivors (6 of them only used in
random-starter seeds), 65 skills, 87 default skills, 62 skins, 44 item/equipment unlocks, 20
artifacts, 41 environments, 67 interactables, 9 traps and Lunar Coins; locations are 284
challenges (vanilla, custom and default-skill ones), 88 kill checks, 12 elite kills, 20 survivor
wins, 53 visits, 81 interactable uses and 31 Stage Complete checks.

### Spawn stage counts and fixed tiers (M7)

Spawn places in `data/logic.txt` keep a minimum number of cleared stages ("after N stages")
instead of a precomputed "needs the loop" flag, because with stage-tier shuffle the apworld only
knows an environment's tier at generation. Environments carry `shufflable` (normal-path stages not
in `fixed_tier_stages`).

### Final bosses and visits (M5)

`final_bosses` in the overrides lists the special-boss ids that count for the boss-hunt goal; the
catalog's `final_bosses` table points each at its kill check. Every environment gets a
`visit:env:<scene>` location, and each variant scene a `visit:scene:<scene>` location (the Winnowings
only have the per-scene ones, in every seed: `always_split`). Their
IDs are in their own block. Environments carry `scene_expansions` so a variant from a disabled
DLC isn't required. `complete:env:<scene>` and
`complete:scene:<scene>` (Stage Complete checks) and `newt:…` (Newt Altars) follow the same rules, for
environments with a tier; `environment_checks` in the overrides lists the exceptions.

### Custom challenges (M4)

`custom_challenges` in the overrides defines challenges the game doesn't have, one per survivor
that starts unlocked. Each has a `theme` survivor (its expansion gates the challenge), a name and
description, and a `tracker` (`type` plus parameters); their logic is in `data/logic.txt`. The build gives them
`custom:<id>` keys in their own ID block, and the catalog's `custom_challenges` table goes to the
client in slot data. Tracker types live in the client (`Challenges/CustomChallenges.cs`); adding a
new type needs a mod update, but new challenges with existing types don't.

## 5. Keeping it fresh

After a game update:

1. Run `ap_dump`.
2. Run `build_catalog.py`.
3. Review the report; add overrides and `data/logic.txt` blocks for new content (the build lists
   every location without a block).
4. Bump `CATALOG_VERSION` in `build_catalog.py`.
5. Release the apworld and mod together.

The client refuses seeds whose `catalog_version` prefix it doesn't know (`m10-` today).
