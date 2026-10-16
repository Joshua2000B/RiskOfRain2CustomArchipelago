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
| `bosses` | body name, displayName, isChampion, scenes whose boss spawn pools include it | `BodyCatalog` + `ClassicStageInfo` / `DirectorCardCategorySelection` |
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

## 4. `build_catalog.py` (Python, stdlib only)

Inputs: the game dump, the overrides and the registry. Outputs:

- `catalog.json`: one entry per item and location with `id`, `name` (unique English display
  name), `kind`, `expansion`, `tags`, `rules` (survivor, scenes, items, events), `classification`.
- An updated `id_registry.json`.
- A report of new or retired entries and name collisions.

The apworld loads `catalog.json` with `pkgutil.get_data(__name__, "data/catalog.json")`, which
works inside a zipped `.apworld`. It builds `item_name_to_id` and `location_name_to_id` from
every entry, then filters by options during generation. The client embeds the same file as a
resource.

## 5. Keeping it fresh

After a game update:

1. Run `ap_dump`.
2. Run `build_catalog.py`.
3. Review the report and add overrides for new challenges.
4. Bump `catalog_version`.
5. Release the apworld and mod together.

The client compares `slot_data.catalog_version` to its own and warns on mismatch.
