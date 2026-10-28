# Design: apworld (`ror2_challenges`)

The Python side: what exists, how it's gated, and how the goal works. All tables come from
generated data (see [data pipeline](data-pipeline.md)), so the code below is mostly a filter
over that data.

## Items

| Group | Source | Count (all DLC) | Classification |
|---|---|---|---|
| **Survivors** | `Characters.*` challenge rewards | 14 | progression |
| **Environments** | Stage and hidden-realm `SceneDef`s | ~40 (TBD by dump) | progression, except dead-end realms which are useful |
| **Item / equipment unlocks** | `Items.*` rewards | 44 | useful, or **progression** if a logic rule references it |
| **Skills** | `Skills.*` rewards | 65 | useful, or progression if referenced |
| **Artifacts** | `Artifacts.*` rewards | 20 | useful |
| **Skins** | `Skins.*` rewards | 62 | filler (see pool balancing) |
| **Lunar Coins** (bundle) | custom | as needed | filler |

Naming: `"Survivor: Artificer"`, `"Skill: Huntress - Ballista"`, `"Unlock: 57 Leaf Clover"`,
`"Artifact: Sacrifice"`, `"Skin: Commando - Hornet"`, `"Environment: Sky Meadow"`. These are
English display names produced by the dump and must be unique. Item name groups: `Survivors`,
`Skills`, `Skills: <Survivor>`, `Skins`, `Unlocks`, `Equipment`, `Artifacts`, `Environments`,
`Stage <N> Environments`, `Hidden Realms`. These help with hints and `start_inventory`.

Progression examples from the challenge data (curated in `logic_overrides`, see the data
pipeline doc):

- `Unlock: Crowbar` is needed for *Huntress: One Shot, One Kill* (carry 12 Crowbars).
- `Unlock: Preon Accumulator` is needed for *MUL-T: Gotcha!*.
- Every survivor is needed for that survivor's skill and skin challenges and for "Win as X".

### Starting state

- **Survivors**, controlled by the `starting_survivors` option:
  - `vanilla` (default): survivors without an unlock challenge start unlocked. That's Commando
    and Huntress, plus the DLC defaults Railgunner (SotV), Seeker (SotS), Operator (AC) and
    Enforcer (HC).
  - `random_single` (M4): **every** survivor becomes an item, and one random survivor (from all
    of them, not only the defaults) is precollected as the starter. The six default survivors get
    items `Survivor: X` with payload `survivor:<SurvivorDef name>`. The client hooks
    `UserProfile.HasSurvivorUnlocked` because these survivors have no `UnlockableDef`, and
    `GetSurvivorPreference` so a locked Commando isn't preselected.
  - With `random_single`, each default survivor has a **custom challenge** (category
    `survivor_unlocks`, tag `custom`) that any survivor can do, so the pool stays balanced. (They
    stand in for the unlock challenges those survivors lack, so they don't exist in `vanilla`
    mode; until 2026-10-18 they did.) They are defined in `data/logic_overrides.yaml`
    (`custom_challenges`) with a tracker type and parameters, and the client tracks them from
    slot data:

    | Challenge | For | Task |
    |---|---|---|
    | Standard Issue | Commando | Defeat 100 enemies in a single run |
    | Marked Prey | Huntress | Defeat 10 elite enemies in a single run |
    | Clean Shot | Railgunner | Defeat a teleporter boss within 10 seconds of it appearing |
    | Pilgrimage | Seeker | Use 5 different kinds of shrines in a single run |
    | Fleet Commander | Operator | Have 10 drones or turrets fighting for you at once |
    | Riot Shield | Enforcer | Prevent 2,000 damage in a single run: blocked hits, armor and other reduction all count (replaced Crowd Control, too close to "Multikill!", on 2026-10-24) |
- **Environments:** one random stage-1 environment is precollected, as in Explore mode.
- **Items:** every item without an unlock challenge (most of the game's items) can drop from the
  start. Only the 44 unlock-gated items and equipment are Archipelago items.

### Pool balancing

Locations and items are roughly balanced already: ~190–250 locations against ~200–250 items,
depending on options. To make them match exactly:

1. Build the "core" pool: survivors, environments, unlocks, skills, artifacts. Skins are
   handled by `skins_in_pool`.
2. If the core pool is **bigger** than the location count, move the lowest-priority items into
   start inventory until it fits, in this order: artifacts, then skills not referenced by logic,
   then unlocks not referenced by logic. If that is still not enough, progression skills go to the
   start inventory too (default skills first); other progression items are never moved.
3. If it's **smaller**, fill with skins (when `skins_in_pool: fill`) and then Lunar Coin bundles.
   Skins that don't fit are precollected so they aren't lost.

## Locations

| Group | Source | Count (all DLC) | Detection (client) |
|---|---|---|---|
| **Challenges** | Every `AchievementDef` in enabled DLCs and categories | up to 205 | Achievement grant hook |
| **First kills** | Every monster and boss: generated from the stage spawn pools, plus curated special monsters and bosses | 86 | `onCharacterDeathServer` + the seed's `kill_bodies` table |
| **Win as Survivor** | One per survivor available in this seed | up to 20 | `Run.BeginGameOver` with an accepted ending |

Names: challenges use their in-game English name, prefixed with the survivor for survivor
challenges (`"Pause."`, `"Huntress: Finishing Touch"`, `"Commando: Mastery"`).
Bosses: `"Defeat Beetle Queen"`, `"Defeat Mithrix"`. Wins: `"Win as Commando"`.
Location groups: `Challenges`, `Challenges: <Survivor>`, `Survivor Unlock Challenges`,
`Artifact Trials`, `Bosses`, `Survivor Wins`.

### Challenge filtering

| Option | Effect |
|---|---|
| DLC toggles | Leave out challenges whose tracker or reward belongs to a disabled expansion. The client also refuses to connect if you don't own an enabled DLC, because `BaseAchievement.Grant()` silently does nothing without the DLC entitlement. |
| `challenge_categories` (OptionSet: `general`, `survivor_unlocks`, `skills`, `skins`, `artifacts`) | Which challenge kinds become locations. Default: everything except `skins`, since skin challenges are mostly per-survivor Monsoon wins and very long. |
| `excluded_challenge_tags` (OptionSet) | Leave out challenges with these curated tags: `online` (Prismatic Trials need the weekly online mode), `monsoon`, `grind` (lifetime totals: 3000 kills, 500 elites, 30 drones, 30 stages career, $30,480 gold, 20 deaths), `long_run` (20 stages in one run, and similar), `luck`. Default: `{online}`. |
| `grind_challenge_handling` (Choice: `normal`, `no_progression`, `remove`) | `no_progression` marks grind challenges `EXCLUDED` (filler only) instead of removing them. Default: `no_progression`. |

The fresh AP profile starts all lifetime stats at zero (see [client design](client-mod.md)),
so grind challenges really mean "accumulated over this multiworld". That's fun, but slow.

## Regions and logic

Logic must be monotonic and describe *what a future run can reach* with the unlocks you have.

```
Menu
 └─ Run Start ──(any Stage-1 env)──▶ Stage 1 envs ──▶ Stage 2 envs ──▶ … ──▶ Stage 5 envs
                                                                         │
     Hidden realms (Bazaar, Gilded Coast, Bulwark's Ambry, Void Fields, …)  ├─▶ Commencement ─▶ [Ending: Mithrix]
                                                                         ├─▶ A Moment, Fractured ─▶ A Moment, Whole ─▶ [Ending: Twisted Scavenger]
     DLC branches (Void Locus/Planetarium, Prime Meridian path,           ├─▶ … ─▶ [Ending: Voidling]
     Alloyed Collective hidden path, Hallowed Concepts content)           └─▶ … ─▶ [Ending: False Son] …
```

- **Environment regions:** each environment is a region with entrance rule
  `has("Environment: X")`. Its stage tier requires reaching any environment in the previous
  tier. We'll start from the Explore-mode graph (MIT) and extend it for DLC3/DLC4. When
  `environment_shuffle` is off, every environment is open and these items don't exist.
- **Events** (generation-only):
  - `Reached Stage N` for N = 1..5
  - `Can Loop` (Stage 5 and back to Stage 1). Several challenges need a loop, e.g. *Deja Vu?*,
    scavengers, *MUL-T: Seventh Day*.
  - `Ending: <name>` for each accepted ending, requiring the route to it. For example, Twisted Scavenger
    needs the Celestial Portal route (late stages) plus Beads of Fealty. Beads is an ordinary
    lunar item here, not an Archipelago item, so this may deserve soft logic such as `Can Loop`.
  - `Victory as <Survivor>` events feed the goal.
- **Challenge rules** are built from data:
  - `requires_survivor` (from the tracker's body requirement or the reward's survivor prefix)
  - `requires_environment` (scene names the tracker references, plus curated entries; e.g.
    *Death Do Us Part* needs Abandoned Aqueduct, *Guidance Offline* needs Siren's Call,
    *Cleanup Duty* needs Sky Meadow, *[REDACTED]* needs Rallypoint Delta, artifact trials need
    the Bulwark's Ambry route)
  - `requires_items` (curated progression unlocks)
  - `requires_event` (`Can Loop`, `Reached Stage 3`, `Any Ending`, a specific ending, …)
  - optional **soft logic** for hard challenges: e.g. Monsoon wins need `Can Win` plus *k* skill
    unlocks for that survivor. This is configurable through a `logic_difficulty` Choice.
- **Boss rules:** teleporter bosses need a reachable stage tier where they're in the boss pool
  (curated table). Unique guardians need their environment (Alloy Worship Unit → Siren's Call,
  Aurelionite → Gilded Coast, Artifact Reliquary → Bulwark's Ambry, Mithrix → Commencement, and
  so on).

### Goal

Since M5 the goal has three parts. Each is switched on by its own option, and the goal is
complete when **every enabled part** is (at least one must be on):

| Part | Option | Done when |
|---|---|---|
| Survivor wins | `goal_survivor_wins` (Range 0–21, default 3; 0 = off) | *N* different survivors have won a run with an accepted ending |
| Final bosses | `goal_final_bosses` (Range 0–6, default 0) | *X* different final bosses are dead: Mithrix, Twisted Scavenger, Voidling (SotV), False Son (SotS), Solus Heart (AC), Echo of Providence (HC). Capped at the ones the seed's DLCs have. |
| Exploration | `goal_exploration` (Toggle, default off) | every environment in the seed has been visited, across any number of runs. With `split_variants`, every variant scene counts separately (Golden Dieback, the four Bulwark's Ambries, the three Winnowings, …). |

Logic: `Victory as X` events (survivor wins), `Final boss: X` events (each with its kill check's
rules), and reachability of every environment region (exploration). Slot data carries
`goal_final_bosses`, `final_boss_bodies` (body → boss) and `goal_exploration` (a list of targets,
each a list of scenes any of which counts). The client counts bosses from its first-kill record
and visits from its own visit record, reports progress in chat, and shows it in `ap_status`.

**Visit checks** (`visit_checks`, default off): "Visit <environment>" for each environment, or,
with `split_variants`, one per variant scene (duplicate names are numbered: "Visit Titanic Plains
(2)", "Visit Bulwark's Ambry (2)"…; the Winnowings use each trial's own name). Slot data
`visit_locations` maps scene → location key.

Survivor wins in detail:

- `goal_survivor_wins` is capped against the number of survivors available in this seed.
- Option `accepted_endings` (OptionSet) controls which win types count. The client gets this
  through slot data. Each win type is only offered when its DLC is enabled:

  | Option value | Win type | `GameEndingDef` (from the decompile) | DLC |
  |---|---|---|---|
  | `mithrix` | Kill Mithrix and escape the moon | `RoR2Content.GameEndings.MainEnding` | base |
  | `obliteration` | Obliterate yourself at the Obelisk | `RoR2Content.GameEndings.ObliterationEnding` | base |
  | `twisted_scavenger` | Kill the Twisted Scavenger (A Moment, Whole) | `RoR2Content.GameEndings.LimboEnding` | base |
  | `voidling` | Kill the Voidling and go through the Deep Void portal | `DLC1Content.GameEndings.VoidEnding` | SotV |
  | `false_son` | Kill the False Son and rebirth | `DLC2Content.GameEndings.RebirthEndingDef` | SotS |
  | `solus_heart` | Accept the Solus Heart's offer | `DLC3Content.GameEndings.DecompileEnding` | AC |
  | `nkuhana_sacrifice` | Sacrifice yourself to N'kuhana after killing the Anima Harvester | `DLC4Content.GameEndings.CRSacrificeEndingGood` (the dump confirms it is the winning variant; `CRSacrificeEndingBad` is a loss) | HC |

  Default: all of them (within enabled DLCs). Each one becomes an `Ending: <name>` event with
  its own route logic.
- `completion_condition`: the number of collected `Victory as X` event items must be at least N.
  Each `Victory as X` event location requires the survivor and `Any Accepted Ending`.
- **In game:** the goal is done when *N* distinct "Win as X" locations are checked. The client
  can work that out from the server's checked-location list after every win and on connect,
  so no extra stored state is needed. Then it sends `StatusUpdate(ClientGoal)`.

## Options (implemented in M3)

| Option | Type | Default |
|---|---|---|
| `dlc_survivors_of_the_void` / `dlc_seekers_of_the_storm` | Toggle | off |
| `dlc_alloyed_collective` / `dlc_hallowed_concepts` | Toggle (paths from game code; full logic check in M11) | off |
| `goal_survivor_wins` | Range 0–21, capped at the survivors available (0 = off) | 3 |
| `goal_final_bosses` | Range 0–6, capped at the final bosses available (0 = off) | 0 |
| `goal_exploration` | Toggle | off |
| `visit_checks` | Toggle | off |
| `split_variants` | Toggle (exploration goal and visit checks count variants separately) | off |
| `starting_survivors` | Choice `vanilla` / `random_single` | `vanilla` |
| `interactable_shuffle` | Toggle (see the [interactables design](interactables.md)) | off |
| `next_stage_choice` | Choice `default` / `teleporter_seers` / `bazaar_seers` | `default` |
| `stage_tier_shuffle` | Toggle: normal-path environments get new tiers (counts kept; Colossus path and Conduit Canyon fixed) | off |
| `default_skill_lock` | Toggle: start with only the default primary; free skills are items (see [skill challenges](skill-challenges.md)) | off |
| `default_skill_shuffle` | Toggle: each slot starts with a random skill; the others are items | off |
| `default_difficulty` | Choice `drizzle` / `rainstorm` / `monsoon`: the lobby's starting difficulty (see [difficulty](difficulty.md)) | `rainstorm` |
| `eclipse_difficulties` | Toggle: the lobby also offers Eclipse 1–8 | off |
| `forced_difficulty` | Choice `off` / `drizzle` / `rainstorm` / `monsoon` / `eclipse_1`–`eclipse_8`; below Monsoon removes the `monsoon` challenges | `off` |
| `logic_difficulty` | Choice `normal` / `hard`: which `requires (hard):` lines of `data/logic.txt` apply. Hard: wins with starting skills, and `Can Win` with normal chests only | `normal` |
| `music_randomization` | Choice `off` / `per_seed` / `every_stage` (cosmetic; see [music](music-randomizer.md)) | `off` |
| `accepted_endings` | OptionSet of the 7 win types | all (within enabled DLCs) |
| `environment_shuffle` | DefaultOnToggle | on |
| `challenge_categories` | OptionSet `general`, `survivor_unlocks`, `skills`, `skins`, `artifacts` | all except `skins` |
| `excluded_challenge_tags` | OptionSet `online`, `monsoon`, `long_run`, `luck` | `{online}` |
| `grind_challenges` | Choice `normal` / `no_progression` / `remove` | `no_progression` |
| `kill_checks` | OptionSet `normal_monsters`, `normal_bosses`, `special_monsters`, `special_bosses`, `elites` | all |
| `skins` | Choice `fill` / `start_with_all` | `start_with_all` (since M10b, to leave room for traps) |
| `trap_percentage` | Range 0–100: share of the filler that is traps (see [traps](traps.md)) | 25 |
| `trap_weights` | Counter: weight per trap (0 = off); DLC traps only with their DLC | Combat, Time Warp, Pest Control 15; Heresy 12; Mountain, Artifact 10; Hex, Invalidation 8; Order 3 |
| `challenge_lunar_coins` | DefaultOnToggle | on |
| Standard: `start_inventory`, `exclude_locations`, `priority_locations`, `local_items`, … | | |

Presets: **Quick** (goal 1, no grind challenges), **Standard**, **Long** (goal 8,
grind challenges hold progression). The web presets can't contain OptionSet values.

Changed from the draft:
- Stage variants (Titanic Plains 2, Viscous Falls, …) share their base environment's item, so
  there's no `stage_variants` option.
- `starting_survivors` arrived in M4, together with the custom survivor challenges.
- `death_link` is deferred. `logic_difficulty` arrived in M11 (2026-10-27).

### Logic as built

Since M11 all requirements come from `data/logic.txt` (compiled into `catalog.json` by the build,
evaluated by `logic.py`). Each requirement is used twice: whether it can be met at all in this
seed (decides which environments, endings, final bosses and locations exist) and as an access
rule. Items the seed doesn't randomize are free; items of disabled DLCs make a term impossible.

- **Regions:** hubs `Stage 1`…`Stage 5` and `After Stage 5`, plus one region per environment,
  entered from `Menu` by its logic (and its Environment item with environment shuffle). Being
  there is its `Reached: <environment>` event. An ordered environment of stage *t* leads to hub
  *t+1*; in a shufflable environment's own entry, its vanilla previous stage means the previous
  tier of the seed.
- **Events:** `Reached: <environment>`, `Reached Stage 1..5`, `Can Loop`, and `Ending: <id>` for
  every ending whose logic can be met.
- **Locations** all sit in `Menu`; a rule is the block's `requires` AND one of its `spawns`.
- **Elite kills** (`Defeat a Blazing Elite`, ...): the first kill of any monster of that elite type,
  with the same kill credit as monster kills. The elite types and their EliteDefs are in
  `data/logic_overrides.yaml` (`elites`); slot data `elites` passes the seed's ones to the client.
- **Goal wins** (`Victory as X`) use the survivor's `Win as X` block, which needs one skill of every
  family besides primary and passive (2026-10-27). Without the default skill lock the defaults are
  free, so the alternatives in such a choice aren't counted as progression. With
  `logic_difficulty: hard` a win needs only the survivor and an accepted ending.
- **Can Win** (a group in `data/logic.txt`): what a winnable run needs; every ending and final boss
  kill includes it. Normal: with interactable shuffle, the big chests, multishops and equipment
  barrels (until 2026-10-27 the `interactables_to_win` list). Hard: nothing beyond normal chests.
- **Logic difficulty:** the build compiles `data/logic.txt` once per level; `catalog["logic"]` is
  the normal level and `catalog["logic_difficulty"][level]` holds only the entries that differ.
- **Pool:** survivors, environments, unlocks, skills and artifacts first. The least important are
  moved to the starting inventory when there isn't room, so they never crowd out progression or
  the filler that excluded locations need. Skins and Lunar Coins fill the rest. One random
  stage-1 environment is precollected.
- A default base-game seed has 159 checks (M3.1, with kill checks for base-game monsters).
- **"Reached Stage N"** means you can stand on a stage-N environment (the event sits in the hub
  *after* stage N). Before M3.1 it sat one hub earlier, which made "stage 3" content look
  reachable with only stage-2 environments.
- **Kill rules:** a monster's `spawns:` list in `data/logic.txt` (first generated from the spawn
  pools, then edited by hand). A spawn that needs more cleared stages than that environment's first
  visit gives (stage *t* has *t*−1 cleared) needs the loop too; `with DLC` / `without DLC` marks
  spawns of a variant stage. Challenges depend on a monster with `Kill: X` (MUL-T: Gotcha! needs
  an Imp Overlord).

## Slot data

```json
{
  "catalog_version": "2026.10.15-1",
  "goal_survivor_wins": 3,
  "accepted_endings": ["mithrix", "obliteration", "twisted_scavenger", "voidling", "false_son"],
  "environment_shuffle": true,
  "dlcs": ["DLC1", "DLC2"],
  "boss_checks": true,
  "challenge_lunar_coins": true,
  "death_link": false
}
```

**Implemented in M2 (decision change):** slot data also carries the mapping tables, so the client
never needs its own copy of the catalog:

```json
"locations": { "ach:KillEliteMonster": 10000, "win:Commando": 11200, "kill:ImpBossBody": 12010 },
"items":     { "1000": "unlock:Characters.Mage", "2900": "coins:5" }
```

That's a few KB even with the full catalog. It keeps the mod and apworld loosely coupled: a new
apworld can add challenges without a mod update, as long as the payload kinds (`unlock:`,
`coins:`, …) are known. `catalog_version` (`m4-*` today) lets the client refuse seeds it can't
understand.

Added in M4:

```json
"enabled_expansions": ["DLC1", "DLC2"],
"starting_survivors": "random_single",
"gated_survivors": ["Commando", "DroneTech", "Enforcer2", "Huntress", "Railgunner", "Seeker"],
"custom_challenges": { "custom:CommandoStandardIssue": { "name": "Standard Issue", "type": "run_kills", "count": 100, ... } }
```

`gated_survivors` is empty in `vanilla` mode. The client warns at run start when the run's
expansions differ from `enabled_expansions`, or when you don't own one.

M10c adds `difficulty` (`default`, `eclipse`, `forced`; difficulty names as in the game).

M10 adds `music` (mode, each music slot with its original and assigned song, and the stage and
boss pools; empty when off).

M9 adds `default_skills` (default-skill item key → the `[skill family, variant index]` pairs
it unlocks; empty when both skill options are off). Item payloads `defskill:<survivor>:<skill>`,
location keys `skillch:<survivor>:<skill>`; their trackers are in `custom_challenges` with a
`survivor` field.

M8 adds `next_stage_choice` and `environment_scenes` (scene → its environment's base scene, so
seers offer one variant per environment).

M7 adds `stage_tiers` (scene → assigned tier, variants included; empty when off).

M6 adds `interactable_shuffle` and `interactables` (kind → display tokens, prefab names and spawn
cards, so the client can recognize each kind); item payloads `interactable:<kind>`, location
keys `use:<kind>`.

**Solo seeds** must have at least 3 checks doable with the starting items, or generation stops
with an option error (for example with only skin challenges enabled, or only artifact trials and
special bosses). In a multiworld, other games can provide those early locations.

## IDs

Item and location IDs come from an **append-only registry** (`data/id_registry.json`), so a game
patch that adds or reorders achievements never changes existing IDs. Readability blocks (an ID
that overflows its block simply continues in a new block):

| Kind | Block |
|---|---|
| Items: survivors / skills / skins / unlocks / artifacts / environments / filler / interactables / default skills / traps | 1000 / 1100 / 1500 / 2000 / 2300 / 2400 / 2900 / 3000 / 3200 / 3400 |
| Items: interactables | 3000 |
| Locations: challenges / (retired boss block) / survivor wins / first kills / custom challenges / visits / interactable uses | 10000 / 11000 / 11200 / 12000 / 12500 / 13000 / 13500 |

## Tests

- Generation succeeds with defaults, with all options at minimum and maximum, and with every DLC
  combination.
- `assertAccessDependency` checks: survivor challenges need their survivor, environment-specific
  challenges need their environment, the goal needs N survivors.
- The goal can't be reached with fewer than N survivor items. Items equal locations after
  balancing for every preset.
