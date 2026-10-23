# Design: data pipeline

**Goal:** never hand-copy 200+ challenges, ~40 environments and ~25 bosses. Generate the tables
from the game, layer a small hand-curated logic file on top, and produce one catalog that both
the apworld and the client mod consume.

```
RoR2 (with mod, dev build)                 repo
──────────────────────────                 ────
ap_dump console command  ─────────────▶  data/dump/game_dump.json         (generated, committed)
                                         data/logic_overrides.yaml         (hand-curated)
                                         data/id_registry.json             (append-only, committed)
                                                      │
                                         tools/build_catalog.py
                                                      │
                                ┌─────────────────────┴──────────────────────┐
                                ▼                                            ▼
              apworld/ror2_challenges/data/catalog.json     client/Resources/catalog.json (embedded)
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
reading the decompiled attributes directly. It already shows each tracker's body and scene
references, which is a head start on logic.

## 2. `logic_overrides.yaml` (hand-curated)

Only what can't be derived automatically:

```yaml
achievements:
  HuntressCollectCrowbars:      # Huntress: One Shot, One Kill
    requires_items: ["Items.Crowbar"]
  ToolbotKillImpBossWithBfg:    # MUL-T: Gotcha!
    requires_items: ["Items.BFG"]
    requires_bosses: ["ImpBossBody"]
  FindTimedChest:               # [REDACTED]
    requires_scenes: ["frozenwall"]
  CompletePrismaticTrial:
    tags: [online]
  KillTotalEnemies:
    tags: [grind]
  Complete20Stages:
    tags: [long_run]
    requires_events: ["Can Loop"]
  CompleteMainEndingHard:
    tags: [monsoon]
    requires_events: ["Ending: MainEnding"]
bosses:
  SuperRoboBallBossBody: { name: "Alloy Worship Unit", requires_scenes: ["shipgraveyard"] }
  ElectricWormBody:      { requires_events: ["Can Loop"] }
scenes:
  arena:   { region_parent: "Hidden Realm: Bazaar Between Time" }   # Void Fields via the Bazaar
```

Derived automatically (overrides can still change them):

- `requires_survivor`: from the tracker's `FindBodyIndex("XBody")` or `LookUpRequiredBodyIndex`,
  or from the reward prefix (`Skills.Huntress.*` → Huntress).
- `requires_scenes`: scene names referenced in tracker code (the snapshot already catches
  `goolake`, `artifactworld*`, `mysteryspace`, `Solutionalhaunt`).
- `category`: from the reward prefix.
- `expansion`: from the reward unlockable's expansion and the survivor's expansion.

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
  "items":     { "unlock:Characters.Mage": 1000, "unlock:Skills.Huntress.Snipe": 1100, "env:golemplains": 2400, "filler:LunarCoins5": 2900 },
  "locations": { "ach:FreeMage": 10000, "boss:BrotherHurtBody": 11000, "win:MageBody": 11200 }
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

Inputs: the game dump, `data/achievements_snapshot.csv` (tracker base classes and referenced
scenes), the overrides, and the registry. Outputs:

- `apworld/ror2_challenges/catalog.json`: survivors, environments (scenes, stage tier, way in),
  endings, the boss body table, items (`key`, `name`, `id`, `kind`, `payload`, `survivor`,
  `expansions`) and locations (`key`, `name`, `id`, `kind`, `category`, `expansions`, `rules`,
  `tags`).
- An updated `data/id_registry.json`, which keeps the M2 IDs.

Derived automatically: survivor requirements (from skill/skin rewards, or from a
survivor-unlock prerequisite), category (from the reward), expansions (reward, survivor,
scenes), and rules from tracker base classes and identifier suffixes. The build fails on unknown
scenes, endings, survivors or items in the overrides, on duplicate names, and on any champion
body that is neither part of a boss nor explicitly ignored.

The apworld reads `catalog.json` with `pkgutil.get_data`, which works inside a zipped
`.apworld`. **The client does not embed the catalog**: it receives the tables it needs in slot
data (see the apworld design).

Current output (2026-10-17, M4): items are 20 survivors (6 of them only used in random-starter
seeds), 65 skills, 62 skins, 44 item/equipment unlocks, 20 artifacts, 40 environments and Lunar
Coins (41 environments since the Winnowings became one); locations are 205 challenges, 6 custom
challenges, 86 kill checks and 20 survivor wins.

### Spawn stage counts and fixed tiers (M7)

Spawn records (`spawns` rules of kill checks and interactable uses) keep the card's raw
`min_stage` (minimum stages cleared) instead of a precomputed "needs the loop" flag, because
with stage-tier shuffle the apworld only knows an environment's tier at generation. Environments
carry `shufflable` (normal-path stages not in `fixed_tier_stages`).

### Final bosses and visits (M5)

`final_bosses` in the overrides lists the special-boss ids that count for the boss-hunt goal; the
catalog's `final_bosses` table points each at its kill check. Every environment gets a
`visit:env:<scene>` location, and each variant scene a `visit:scene:<scene>` location (also the
base scene of an environment whose item name doesn't describe it, i.e. the Winnowings). Their
IDs are in their own block. Environments carry `scene_expansions` so a variant from a disabled
DLC isn't required.

### Custom challenges (M4)

`custom_challenges` in the overrides defines challenges the game doesn't have, one per survivor
that starts unlocked. Each has a `theme` survivor (its expansion gates the challenge), a name and
description, a `tracker` (`type` plus parameters) and the usual rule keys. The build gives them
`custom:<id>` keys in their own ID block, and the catalog's `custom_challenges` table goes to the
client in slot data. Tracker types live in the client (`Challenges/CustomChallenges.cs`); adding a
new type needs a mod update, but new challenges with existing types don't.

## 5. Keeping it fresh

After a game update:

1. Run `ap_dump`.
2. Run `build_catalog.py`.
3. Review the report and add overrides for new challenges.
4. Bump `catalog_version`.
5. Release the apworld and mod together.

The client compares `slot_data.catalog_version` to its own and warns on mismatch.
