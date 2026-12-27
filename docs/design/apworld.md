# Design: apworld (`ror2_challenges`)

The Python side: what exists, how it's gated, and how the goal works. All tables come from
generated data (see [data pipeline](data-pipeline.md)), so the code below is mostly a filter
over that data.

## Items

| Group | Source | Count (all DLC) | Classification |
|---|---|---|---|
| **Survivors** | `Characters.*` challenge rewards, plus the default survivors with `random_single` | 20 | progression |
| **Environments** | Stage and hidden-realm `SceneDef`s (variants share one item) | 41 | progression |
| **Item / equipment unlocks** | `Items.*` / `Equipment.*` rewards | 44 | useful, or **progression** if `data/logic.txt` references it |
| **Item pool** | with `item_randomization`, every other randomized item and equipment (see [item randomization](item-randomization.md)) | +145 | useful, or progression if referenced; the 14 hexes are filler, except Mimicry and Haunting (progression) |
| **Skills** | `Skills.*` rewards | 65 | useful, or progression if referenced |
| **Default skills** | the free skills, with `default_skill_lock` / `default_skill_shuffle` | 87 | useful, or progression if referenced |
| **Interactables** | with `interactable_shuffle` | 67 | progression |
| **Artifacts** | `Artifacts.*` rewards | 20 | useful |
| **Skins** | `Skins.*` rewards | 62 | filler (see pool balancing) |
| **Traps** | custom (see [traps](traps.md)) | 9 | trap |
| **Lunar Coins** (bundle) and **gifts** | custom | as needed | filler |

Filler (M12, 2026-10-31; reworked 2026-12-20) is picked by the `filler_weights` option among Lunar
Coins (5 coins) and the gifts (`gift:<id>`, defined in `data/logic_overrides.yaml` `gifts`):

- **Common Item**, **Uncommon Item**, **Legendary Item**, **Boss Item**, **Lunar Item** and
  **Equipment**: one each, dropped at your feet from the run's drop lists, so only unlocked items of
  enabled DLCs. No boss items in the run gives an uncommon; Equipment has no lunar equipment.
- **Elite Aspect**: one random aspect of the run's elite types (the 12 of the elite kills).
- **Gold**: 3 small chests at the current price. **Experience**: two levels from your current one.
- **Drone Buddy**: a random tier-1 drone joins you, as if bought; no turrets. Only drones you could
  buy yourself: its Interactable item received (with interactable shuffle) and a stage it appears on
  in reach (slot data `tracker.drones`, by broken drone spawn card). None: the gift does nothing.

**Gifts are given again at the start of every run.** Runs are long, so gifts are a lasting reward,
as in the original randomizer: the client counts every gift received from the seed so far
(`GiftTotals`, rebuilt from the server's item list) and hands them all out early in each run's first
stage. A gift received during a run also arrives at once. Outside a run it waits for the next run's
starting gifts. Lunar Coins (a profile unlock) and traps are given once.

**Drops wait until you're ready**, clear of drop pods and spawn animations: 2 seconds after you first
move a metre, or 5 seconds after you're out of the drop pod, whichever comes first. The starting
gifts' items drop in one fan of droplets. Filler items count as normal pickups for challenges.

**One of every kind** (2026-12-22): each filler kind with a weight above 0 comes at least once; the
weights pick the rest. To make room, skins (`skins: fill`) and, with item randomization, some items
start unlocked instead (`filler_reserve`), and one of each kind comes before traps unless
`trap_percentage` is 100. Without item randomization nothing else moves, so a seed that is still too
small takes the likeliest kinds.

Default weights: Lunar Coins and Common Item 20, Uncommon Item and Gold 15, Experience 12, Drone
Buddy 8, Boss Item 6, Equipment 6, Legendary Item and Lunar Item 4, Elite Aspect 2 (112 in all).
Equipment and Elite Aspect are kept low because you have one equipment slot. In a default all-DLC
seed (55 filler) that is about 3 Equipment and 1 Elite Aspect; see
[pool counts](pool-counts.md) for the filler in other setups.

Naming: `"Survivor: Artificer"`, `"Skill: Huntress - Ballista"`, `"Unlock: 57 Leaf Clover"`,
`"Artifact: Sacrifice"`, `"Skin: Commando - Hornet"`, `"Environment: Sky Meadow"`,
`"Interactable: Shrine of Chance"`. These are English display names produced by the dump and must
be unique. Item name groups: `Survivors`, `Skills`, `Default Skills`, `Skins`, `Unlocks`,
`Artifacts`, `Environments`, `Interactables`, `Traps`. These help with hints and `start_inventory`.

An item is progression when some location, environment or ending of the seed can need it (its
block in `data/logic.txt`). Examples:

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
   handled by the `skins` option.
2. If the core pool is **bigger** than the location count, move the lowest-priority items into
   start inventory until it fits, in this order: artifacts, then skills not referenced by logic,
   then unlocks not referenced by logic. If that is still not enough, progression skills go to the
   start inventory too (default skills first); other progression items are never moved.
3. If it's **smaller**, fill with skins (when `skins: fill`) and then Lunar Coin bundles.
   Skins that don't fit are precollected so they aren't lost.

## Locations

| Group | Source | Count (all DLC) | Detection (client) |
|---|---|---|---|
| **Challenges** | Every `AchievementDef` in enabled DLCs and categories, plus custom challenges | 284 | Achievement grant hook; custom trackers |
| **First kills** | Every monster and boss: generated from the stage spawn pools, plus curated special monsters and bosses | 88 | `onCharacterDeathServer` + the seed's `kill_bodies` table |
| **Elite kills** | One per elite type | 12 | `onCharacterDeathServer` + the seed's `elites` table |
| **Win as Survivor** | One per survivor available in this seed | 20 | `Run.BeginGameOver` with an accepted ending |
| **Endings** | One per accepted ending | 7 | `Run.BeginGameOver` with an accepted ending |
| **Visits** | with `visit_checks` (one per environment, or per variant) | 52 | stage start |
| **Stages completed** | with `stage_complete_checks` (one per environment with a teleporter, or per variant; also the Void Fields, the Void Locus and each Winnowing) | 36 | teleporter fully charged and its boss defeated |
| **Newt Altars** | with `newt_altar_checks: per_environment` (one per environment with altars, or per variant) | 30 | `PortalStatueBehavior.GrantPortalEntry` |
| **Artifact codes** | with `artifact_code_checks` (one per environment with a code tablet) | 15 | `PortalDialerController.PerformActionServer` |
| **Newt Shop** | with `newt_shop` (one per stand) | 9 | `PurchaseInteraction.onDetailedPurchaseServer` |
| **Interactable uses** | with `interactable_shuffle` | 80 | first use of each kind |

Names: challenges use their in-game English name, prefixed with the survivor for survivor
challenges (`"Pause."`, `"Huntress: Finishing Touch"`, `"Commando: Mastery"`).
Kills: `"Defeat Beetle Queen"`, `"Defeat Mithrix"`, `"Defeat a Blazing Elite"`. Wins:
`"Win as Commando"`. Location groups: `Challenges`, `Default Skill Challenges`, `Kills`,
`Monster Kills`, `Boss Kills`, `Elite Kills`, `Survivor Wins`, `Visits`,
`Stages Completed`, `Endings`, `Newt Altars`, `Artifact Codes`, `Interactable Uses`.

A default base-game seed has 162 checks; with all four DLCs, 259 (2026-10-27).

### Challenge filtering

| Option | Effect |
|---|---|
| DLC toggles | Leave out challenges whose tracker or reward belongs to a disabled expansion. The client warns at run start if the run's expansions differ from the seed's or you don't own one, because `BaseAchievement.Grant()` silently does nothing without the DLC entitlement. |
| `challenge_categories` (OptionSet: `general`, `survivor_unlocks`, `skills`, `skins`, `artifacts`) | Which challenge kinds become locations. Default: everything except `skins`, since skin challenges are mostly per-survivor Monsoon wins and very long. |
| `excluded_challenge_tags` (OptionSet) | Leave out challenges with these tags (from `data/logic.txt`): `online` (Prismatic Trials need the weekly online mode), `monsoon`, `long_run` (20 stages in one run, and similar), `luck`, `dying` (dying over and over: 5, 20 or 3 burning deaths over many runs). Default: `{online, dying}`. |
| `grind_challenges` (Choice: `normal`, `no_progression`, `remove`) | Challenges tagged `grind` (lifetime totals: 3000 kills, 500 elites, 30 drones, 30 stages career, $30,480 gold, 20 deaths). `no_progression` marks them `EXCLUDED` (filler only) instead of removing them. Default: `no_progression`. |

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

This was the draft. As built (see [Logic as built](#logic-as-built)), every requirement is a block
in `data/logic.txt`, written in a plain AND/OR notation and compiled by the catalog build:

- **Environments:** each one's way in (`=== Environment: X ===`), plus its Environment item with
  `environment_shuffle`. When that option is off, the items don't exist.
- **Events** (generation-only): `Reached: <environment>`, `Reached Stage N` for N = 1..5,
  `Can Loop` (Stage 5 and back to Stage 1), `Ending: <id>` for each ending, and the goal's
  `Victory as <Survivor>` and `Final boss: <boss>`.
- **Challenges, kills, visits, uses:** each location's block: survivors, items, environments,
  stages, the loop, endings, other locations (`Use Shrine of Chance`), monsters (`Kill: X`), and
  spawn lists for monsters and interactables.
- **Can Win** (a group): what a run needs before logic expects a win or a final boss kill.
- **Logic difficulty:** a block's `requires (hard):` line replaces its `requires:` line at
  `logic_difficulty: hard`.

### Monster shuffle

`monster_shuffle` (user, 2026-12-24) deals whole monster lists out again, one to one, over the seed's environments
with a stage tier: `bosses` the "Champions" of each list, `all` also, separately, everything else. So every monster
can still be found.

- `monster_lists` in the catalog holds each environment's pool in the game, the one of its loop-only variant, and
  which kills are its bosses and monsters. `Logic.move_monsters` rewrites the spawns of the kill locations with
  it; a spawn keeps its conditions (DLCs, stages cleared).
- What isn't an environment's own spawn stays: hidden realms, final stages, `(fixed)` lines, and minions, which name
  their parent (`Kill: Gup`). The catalog build refuses a kill location that lists an environment the game's pool
  doesn't have it on, because the shuffle couldn't move it.
- `monster_challenges` in `data/logic_overrides.yaml`: "REX: Dunked" needs a Clay Dunestrider on the Abandoned
  Aqueduct, "The Demons And The Crabs" Hermit Crabs on a map with a drop. With their monster shuffled, they are only
  in the seed when it ends up on such an environment.
- Slot data `monster_shuffle`: `bosses` and `monsters` (environment → whose it has) and `pools`. The client
  (`Stages/MonsterShuffle.cs`) gives the stage the other list and lets the game draw from it as always. An
  environment's loop list is used from 5 stages cleared, wherever it ends up.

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
(2)", "Visit Bulwark's Ambry (2)"…). The Winnowings are one item, but always a check each, also without
`split_variants` ("Visit Winnowing of Mortality"…; user, 2026-12-24). Slot data `visit_locations` maps scene
→ location key.

**Stage Complete checks** (`stage_complete_checks`, default on; user idea, 2026-12-22): "Stage
Complete: <environment>", for charging the teleporter and defeating its boss the first time on each
environment that has one (every environment with a stage tier). They add no items, so they make room
for filler, or with item randomization alone, for more locked items. Variants and names work as for
the visits; logic only asks for the environment, as with the boss kills. Slot data
`complete_locations` maps scene → location key. Five more have no teleporter (user, 2026-12-24): the Void
Fields (all nine Cell Vents), the Void Locus (all four Deep Void Signals) and the three Winnowings (a finished
trial).

**Newt Altars** (`newt_altar_checks`; user, 2026-12-24): `per_environment` replaces "Use Newt Altar" with
"Newt Altar: <environment>" for every environment with altars (all with a stage tier but Conduit Canyon), also
without interactable shuffle; the altars cost nothing then. Slot data `newt_altar_locations`, empty when off.

**Artifact codes** (`artifact_code_checks`; user, 2026-12-24): "Artifact Code: <environment>". The tablets that show
the artifacts' codes show codes of the seed instead; entering one at the Compound Generator is the check, opens no
portal and gives the tablet its original code back.

- 15 tablets (`artifact_codes` in `data/logic_overrides.yaml`): 13 in the base game, Iron Alluvium (AC) and Helminth
  Hatchery (SotS). Siren's Call and the Void Fields each hold a piece of the same tablet, so they are one check.
  Scorched Acres (made of objects), the menu, the logbook and the Scavenger's tablet stay as they are.
- A code is nine of `C`, `T`, `D`, `S` (Circle, Triangle, Diamond, Square), row by row, never one of the game's 19
  (`artifact_original_codes`, read from the game files), and different for each check. Slot data `artifact_codes`
  (location → code, scenes, `halves`) and `code_generators`.
- Logic: one block per code in `data/logic.txt`, with `Compound Generator` = Sky Meadow or Helminth Hatchery. The user
  went to every tablet as Commando with nothing (2026-12-27): Rallypoint Delta and Bulwark's Ambry need the group
  `Can Fly` (Eccentric Vase, Milky Chrysalis or Ion Surge), Iron Alluvium and Abyssal Depths `Extra Height` (also a Hopoo
  Feather or Mercenary's second jump), Abandoned Aqueduct what Death Do Us Part needs.
- The client remembers the codes you've seen and lists them in the TAB tracker. A tablet counts as seen when all of
  its symbols are on screen, big enough to read and with nothing in the way; broken tablets count per piece. The
  glass-like wall in the Bazaar isn't in the way, and Titanic Plains' huge, far tablet counts from along the cliff.

**Newt Shop** (`newt_shop`; user, 2026-12-24): stands that sell a check each, one time ever.

| Where | Stands | Price | Logic |
|---|---:|---|---|
| Bazaar Between Time | 3 | 5 Lunar Coins | the Bazaar |
| Computational Exchange (AC) | 3 | one key item: Rusted Key, Encrusted Key, Sentry Key, Prison Matrix, Orphaned Core or Empathy Cores | the Exchange; a key is found on the way, as for the Neural Sanctum |
| the final platform of each Winnowing (HC) | 1 | 2 Hexes | the Winnowings and `Can Get Hexes` |

- Stands, prices and key items are `newt_shop` and `key_items` in `data/logic_overrides.yaml`; slot data has them under
  the same names. The positions are in the client (`Interactables/NewtShop.cs`); the user marked them in game
  (2026-12-27) with `ap_dev_shop mark` (`Interactables/ShopSpots.cs`).
- The stand is the game's own unfinished one (`BlueprintStation`). The client asks the server what the stands sell
  (`ScoutLocationsAsync`, without making hints) and shows it above each one, with the item's icon if it's yours.
- The key price is a cost type of the mod's own; it takes the first of the six you have, in the order above.

**Endings** (user, 2026-12-24): "Ending: Escape", "Ending: Obliteration"…, one per ending in `accepted_endings`.
Their logic is the ending's own block in `data/logic.txt`.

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
  Each `Victory as X` event location uses the survivor's `Win as X` block from `data/logic.txt`.
- **In game:** the goal is done when *N* distinct "Win as X" locations are checked. The client
  can work that out from the server's checked-location list after every win and on connect,
  so no extra stored state is needed. Then it sends `StatusUpdate(ClientGoal)`.

## Options (implemented in M3)

| Option | Type | Default |
|---|---|---|
| `dlc_survivors_of_the_void` / `dlc_seekers_of_the_storm` | Toggle | off |
| `dlc_alloyed_collective` / `dlc_hallowed_concepts` | Toggle (paths from game code, reviewed in M11) | off |
| `goal_survivor_wins` | Range 0–21, capped at the survivors available (0 = off) | 3 |
| `goal_final_bosses` | Range 0–6, capped at the final bosses available (0 = off) | 0 |
| `goal_exploration` | Toggle | off |
| `visit_checks` | Toggle | off |
| `stage_complete_checks` | Toggle | on |
| `newt_altar_checks` | Choice `single` / `per_environment` | `single` |
| `artifact_code_checks` | Toggle | off |
| `newt_shop` | Toggle | off |
| `split_variants` | Toggle (exploration goal, visit, Stage Complete and Newt Altar checks count variants separately) | off |
| `starting_survivors` | Choice `vanilla` / `random_single` | `vanilla` |
| `interactable_shuffle` | Toggle (see the [interactables design](interactables.md)) | off |
| `monster_shuffle` | Choice `off` / `bosses` / `all`: normal-path environments swap their lists of teleporter bosses / also of other monsters | `off` |
| `next_stage_choice` | Choice `default` / `teleporter_seers` / `bazaar_seers` | `default` |
| `stage_tier_shuffle` | Toggle: normal-path environments get new tiers (counts kept; Colossus path and Conduit Canyon fixed) | off |
| `default_skill_lock` | Toggle: start with only the default primary; free skills are items (see [skill challenges](skill-challenges.md)) | off |
| `default_skill_shuffle` | Toggle: each slot starts with a random skill; the others are items | off |
| `default_difficulty` | Choice `drizzle` / `rainstorm` / `monsoon`: the lobby's starting difficulty (see [difficulty](difficulty.md)) | `rainstorm` |
| `eclipse_difficulties` | Toggle: the lobby also offers Eclipse 1–8 | off |
| `forced_difficulty` | Choice `off` / `drizzle` / `rainstorm` / `monsoon` / `eclipse_1`–`eclipse_8`; below Monsoon removes the `monsoon` challenges | `off` |
| `logic_difficulty` | Choice `normal` / `hard`: which `requires (hard):` lines of `data/logic.txt` apply. Hard: wins and completed stages with starting skills, no wait for slow challenges, and `Can Win` with normal chests only | `normal` |
| `music_randomization` | Choice `off` / `per_seed` / `every_stage` (cosmetic; see [music](music-randomizer.md)) | `off` |
| `accepted_endings` | OptionSet of the 7 win types | all (within enabled DLCs) |
| `environment_shuffle` | DefaultOnToggle | on |
| `challenge_categories` | OptionSet `general`, `survivor_unlocks`, `skills`, `skins`, `artifacts` | all except `skins` |
| `excluded_challenge_tags` | OptionSet `online`, `monsoon`, `long_run`, `luck`, `dying` | `{online, dying}` |
| `grind_challenges` | Choice `normal` / `no_progression` / `remove` | `no_progression` |
| `kill_checks` | OptionSet `normal_monsters`, `normal_bosses`, `special_monsters`, `special_bosses`, `elites` | all |
| `skins` | Choice `fill` / `start_with_all` | `start_with_all` (since M10b, to leave room for traps) |
| `item_randomization` | Toggle: items and equipment are locked until received; each run starts with a small pool (see [item randomization](item-randomization.md)) | off |
| `starting_item_pool` | Counter: with `item_randomization`, the fewest of each kind to start with (`common`, `uncommon`, `legendary`, `lunar`, `hallowed`, `hex`, `page`, `equipment`, `lunar_equipment`); grows when the seed has too few locations; at least 1 each | 12, 8, 3, 3, 2, 1, 1, 2, 1 |
| `filler_weights` | Counter: weight per filler item (0 = off; all 0 gives Lunar Coins) | Lunar Coins, Common Item 20; Uncommon Item, Gold 15; Experience 12; Drone Buddy 8; Boss Item, Equipment 6; Legendary Item, Lunar Item 4; Elite Aspect 2 |
| `trap_percentage` | Range 0–100: share of the filler that is traps (see [traps](traps.md)) | 25 |
| `trap_weights` | Counter: weight per trap (0 = off); DLC traps only with their DLC | Combat, Time Warp, Pest Control 15; Heresy 12; Mountain, Artifact 10; Hex, Invalidation, Lemurian 8; Umbra 6; Evolution 4; Order 3 |
| `challenge_lunar_coins` | DefaultOnToggle | on |
| Standard: `start_inventory`, `exclude_locations`, `priority_locations`, `local_items`, … | | |

Presets: **Quick** (goal 1, no grind challenges), **Standard**, **Long** (goal 8,
grind challenges hold progression). The web presets can't contain OptionSet values.

Changed from the draft:
- Stage variants (Titanic Plains 2, Viscous Falls, …) share their base environment's item, so
  there's no `stage_variants` option.
- `starting_survivors` arrived in M4, together with the custom survivor challenges.
- `logic_difficulty` arrived in M11 and `death_link` in M12 (both 2026-10-27).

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
  kill includes it. Normal (the user's intent, 2026-10-27): you can get a red item before a final
  boss fight, so it needs a Large Chest (or both item multishops), a Legendary Chest and an
  equipment source to be usable *somewhere you can reach* (their "Open ..." / "Use ..." checks).
  Legendary Chests reliably spawn only on a few stage-4 environments, so wins can come late in
  logic; that is on purpose. A later version may also accept the stage-4 combat puzzles as a red
  item source. (Until 2026-10-27 this was the `interactables_to_win` list in
  `logic_overrides.yaml`.) Hard: nothing beyond normal chests.
- **The first stage** (user, 2026-12-27, catalog `m15-8`): with the default skill lock and normal logic, a stage is
  only completed with a secondary skill. `Complete a Stage` (any survivor you have, with one of their secondaries)
  is written in the blocks that need it: teleporter bosses, Stage Complete, teleporter challenges. It is implied for
  every environment off tier 1. A block with `Survivor: X` needs X's own secondary, unless it can be done on a tier-1
  environment without completing it: `Logic.location_rule` tries the block in a first-stage form (`first=True`) and
  otherwise asks for the survivor's secondary. One secondary of a starting survivor is placed early (`early_items`):
  on a check that can be reached from the start, in anyone's world (user, 2026-12-27).
- **Slow challenges** (user, 2026-12-27): `Strong Build` (Stage 4 and `Complete a Stage`) for Macho, Keyed Up, Clean
  Shot, Multikill!, Fleet Commander and the like; `Long Game` (a loop) for lifetime totals, Bookworm and Railgunner:
  Annihilator. Funded! only needs stage 2, since its gold adds up over all runs. All are free at the hard level. Mechanic also needs 3 kinds of drones or turrets to repair.
- **Logic difficulty:** the build compiles `data/logic.txt` once per level; `catalog["logic"]` is
  the normal level and `catalog["logic_difficulty"][level]` holds only the entries that differ.
- **Pool:** survivors, environments, unlocks, skills and artifacts first. The least important are
  moved to the starting inventory when there isn't room, so they never crowd out progression or
  the filler that excluded locations need. Skins and filler (by `filler_weights`) fill the rest. One random
  stage-1 environment is precollected.
- **"Reached Stage N"** means you can stand on a stage-N environment (the event sits in the hub
  *after* stage N). Before M3.1 it sat one hub earlier, which made "stage 3" content look
  reachable with only stage-2 environments.
- **Kill rules:** a monster's `spawns:` list in `data/logic.txt` (first generated from the spawn
  pools, then edited by hand). The client only advances the stage counter along the normal path
  (it holds on an early loop-back and never goes down), so a spawn that needs *N* stages cleared
  is free on a tier-(*N*+1)-or-later environment (the first visit gives *t*−1) and otherwise needs
  `Reached Stage N+1`: once a tier-(*N*+1) environment is reached, every environment you come back
  to keeps that count. *N* = 5 (`after looping`) needs `Can Loop`; so does 4 below tier 5. Spawns
  that only come from a loop-only variant (Iron Auroras, Viscous Falls, Disturbed Impact, Golden
  Dieback) are `after looping`. `with DLC` / `without DLC` marks spawns of a variant stage. Challenges depend on a monster with `Kill: X` (MUL-T: Gotcha! needs
  an Imp Overlord).

## Slot data

The keys today (2026-10-27): `catalog_version`, the goal (`goal_survivor_wins`,
`goal_final_bosses`, `final_boss_bodies`, `goal_exploration`, `accepted_endings`), the content
(`enabled_expansions`, `starting_survivors`, `gated_survivors`, `environment_shuffle`,
`gated_scenes`), the mapping tables (`locations`, `items`, `kill_bodies`, `elites`,
`visit_locations`, `custom_challenges`), and one entry per feature (`interactable_shuffle` /
`interactables`, `stage_tiers`, `next_stage_choice` / `environment_scenes` / `floating_stages`,
`default_skills` / `default_skill_starts`, `difficulty`, `music`, `challenge_lunar_coins`). The
sections below say when each arrived.

**Implemented in M2 (decision change):** slot data also carries the mapping tables, so the client
never needs its own copy of the catalog:

```json
"locations": { "ach:KillEliteMonster": 10000, "win:Commando": 11200, "kill:ImpBossBody": 12010 },
"items":     { "1000": "unlock:Characters.Mage", "2900": "coins:5" }
```

That's a few KB even with the full catalog. It keeps the mod and apworld loosely coupled: a new
apworld can add challenges without a mod update, as long as the payload kinds (`unlock:`,
`coins:`, …) are known. `catalog_version` (`m10-*` today) lets the client refuse seeds it can't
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

M11 adds `elites` (elite type → the game's EliteDefs that count, for the elite kill checks).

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

**Universal Tracker** (2026-10-28): slot data `ut` holds what regenerating the world needs:
`options` (every option that shapes generation; not DeathLink or music), `tiers` (base scene →
tier after stage-tier shuffle), `starting_environment`, `starting_survivor` (random_single) and
`skill_starts` (skill family → starting variant). The world sets `ut_can_gen_without_yaml` and
an `interpret_slot_data` that returns the slot data, so Universal Tracker regenerates it without
a YAML; `generate_early` then takes the options and those choices from
`multiworld.re_gen_passthrough` instead of rolling them. Skins, traps and music stay random
there, since logic never looks at them. `test_universal_tracker.py` checks that a regeneration
matches the original: tiers, starting items, locations, and what is in logic at several points
of collection.

**Spoiler log**: "Item totals" counts the seed's items for this player as placed: unlocks, filler and
traps, with how many of each filler item and trap (`World.write_item_totals`). Skins and hexes count as unlocks.

**In-game tracker** (M12, 2026-10-29): slot data `tracker` (`Logic.tracker_data`) holds the
seed's logic for every location but visits, simplified for the seed: items it doesn't randomize are
true, what can't happen is false, DLC conditions on spawn places are resolved, `prev_tier` is the
tier's `stage`, item terms are AP item ids. Node shapes are listed in the method; `locations` holds
each location's whole block (requires and one of its spawns), `refs` the locations they refer to,
`endings` and `environments` (with the Environment item) the rest, plus `tiers` and `floating`. A
group tagged `run` in `data/logic.txt` (Can Win, Halcyon Seed) compiles to a `run` node: logic
treats it as its contents, the client's tracker looks for it over the whole run rather than on
the stage you're on. `test_tracker.py` evaluates the data as the client does (every location
shows somewhere; kills, survivor challenges, interactables, final bosses and wins at the right
moments). About 20 KB in a default seed.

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
| Locations: challenges / (retired boss block) / survivor wins / first kills / custom challenges / visits / interactable uses / default skill challenges / elite kills / stages completed / endings / Newt Altars / artifact codes / Newt Shop | 10000 / 11000 / 11200 / 12000 / 12500 / 13000 / 13500 / 14000 / 14300 / 14400 / 14500 / 14600 / 14700 / 14800 |

## Tests

`apworld/ror2_challenges/test/test_logic.py` (202 tests, 2026-10-27): generation with defaults, all
DLCs, every option's extremes and combinations; access checks for survivors, environments, DLC
paths, kills, elites, skills, interactables, endings, the goal parts and both logic difficulties;
pool balancing. On top of that, a 30-seed fuzz with random options runs after bigger changes (see
[development](../development.md)).

Note: `assertAccessDependency` collects the `Reached:` events along with the items, so it can't
test environment requirements; those tests collect items step by step instead.
