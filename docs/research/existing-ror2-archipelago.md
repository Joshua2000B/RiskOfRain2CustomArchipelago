# Research: the existing Risk of Rain 2 Archipelago implementation

Two code bases make up the current integration:

| Part | Where | Version studied |
|---|---|---|
| apworld | `worlds/ror2/` in [ArchipelagoMW/Archipelago](https://github.com/ArchipelagoMW/Archipelago/tree/main/worlds/ror2) | `world_version` 1.5.0, `minimum_ap_version` 0.6.4, author Kindasneaki |
| Client mod | [kindasneaki/Archipelago.RiskOfRain2](https://github.com/kindasneaki/Archipelago.RiskOfRain2) | 1.5.5 ("Update for Hallowed Concepts"), last commit 2026-10-09 |

> **License note:** the Archipelago repo is MIT, so the apworld code can be reused with
> attribution. The client mod repo has **no LICENSE file**, which by default means all rights
> reserved. We can learn from it, but we shouldn't copy code from it unless Kindasneaki gives
> permission (worth asking; the AP community is generally friendly about this).

## The apworld (`worlds/ror2`)

### Game modes (`goal` option)

- **Classic** (`goal: classic`): a single region "Petrichor V" with `ItemPickup1..N` locations
  (`total_locations`, 40–250). Every *N*-th item pickup in game (`item_pickup_step`) sends the
  next check in order. Logic is a chain: each pickup requires the previous one, with an event
  every 25 pickups to help the fill algorithm.
- **Explore** (`goal: explore`): each environment is a region holding `"<Env>: Chest k"`,
  `"Shrine k"`, `"Scavenger k"`, `"Radio Scanner k"` and `"Newt Altar k"` locations, with counts
  set by options. **Environments are items**, and you start with one random stage-1 environment.
  Stage progression is gated by `Stage 1..4` items or by `Progressive Stage`.

### Items (IDs start at offset 37000)

| Range | Items |
|---|---|
| 37001–37014 | "Common/Uncommon/Legendary/Boss/Void Item", "Equipment", scrap of each color, "Dio's Best Friend" (progression, skip balancing), "Beads of Fealty" (progression), "Radar Scanner" |
| 37301–37303 | Filler: Money, Lunar Coin, 1000 Exp |
| 37401–37404 (+ Lunar Item 37006) | Traps: Mountain, Time Warp, Combat, Teleport |
| 37501–37505 | Stage 1–4, Progressive Stage |
| 37700 + sceneIndex | **Environments.** The ID is the game's *scene index* plus 37700, e.g. Titanic Plains = 37715 |

"Item" items are generic. The client picks a random in-game item of that tier.

### Locations (start at 38000)

Classic pickups take `38000..38249`. Explore locations take a block per environment:
`38250 + envIndex * allocation + offset`, where the allocation is the maximum count of every
location type added together. That wastes a lot of ID space but keeps IDs stable.

### Regions and rules

Explore regions: `Menu → {stage-1 envs} → OrderedStage_1 → {stage-2 envs} → … → OrderedStage_5 → Commencement / Hidden Realm: A Moment, Fractured → A Moment, Whole`.
DLC branches add Siphoned Forest, Aphelian Sanctuary, Sulfur Pools, Void Locus, The Planetarium,
Shattered Abodes, Reformed Altar, Treeborn Colony, Golden Dieback, Helminth Hatchery, Prime
Meridian, and variants. Entrance rules are `has(<env item>) and has(Stage N | N × Progressive Stage)`.
Scavengers also need the "Stage 5" event, because they only spawn after a loop. Victory is an
event location in a "Victory" region that's reachable from whichever endings the `victory`
option allows (any, Mithrix, Voidling, Limbo, False Son).

### Options (selected)

`goal`, `victory`, `total_locations`, `chests/shrines/scavengers/scanner/altars_per_stage`,
`total_revivals` (percentage), `start_with_revive`, `item_pickup_step`, `shrine_use_step`,
`enable_trap`, `enable_lunar`, `dlc_sotv`, `dlc_sots`, `require_stages`, `progressive_stages`,
`stage_variants`, `show_seer_portals`, `final_stage_death`, `death_link`, item-weight presets,
and per-item weights.

### Slot data

Camel-cased options (`itemPickupStep`, `goal`, `victory`, `chestsPerStage`, …) plus a random
`seed` string and the item `offset`.

**Not supported upstream yet:** Alloyed Collective (DLC3) and Hallowed Concepts (DLC4) stages.

## The client mod (`Archipelago.RiskOfRain2`)

### Structure

```
ArchipelagoPlugin.cs             BepInEx entry point: config, lobby UI, R2API net message registration
ArchipelagoClient.cs             Session connect/login, slot_data parsing, goal detection, release/collect UI
ArchipelagoItemLogicController   Item receipt queues, item granting, classic-mode pickup → check
Handlers/
  LocationHandler                Explore-mode location detection (chests, shrines, scavengers, scanners, newts)
  StageBlockerHandler            Environment gating: hooks stage selection and portals
  DeathLinkHandler, ShrineChanceHandler, SeerPortal
Net/                             R2API INetMessages that relay host state to other players
UI/                              Progress bars, objective-panel entries, connect button (AssetBundle "connectbundle")
Console/                         archipelago / deathlink / reconnect / etc. console commands
```

### How it works

- **Connecting:** `ArchipelagoSessionFactory.CreateSession(url)` then
  `TryConnectAndLogin("Risk of Rain 2", slot, ItemsHandlingFlags.AllItems, new Version(0,6,4), password)`.
  Only the **host** connects. Clients get state through R2API messages
  (`ArchipelagoStartMessage`, `SyncLocationCheckProgress`, …).
- **Receiving items:** `session.Items.ItemReceived` → `EnqueueItem` sorts items into queues by ID
  range (environment, filler, trap, stage, item). An `On.RoR2.RoR2Application.Update` hook drains
  the queues **on the main thread**, and only while in a run for in-run items. Environment items
  are precollected at run start so stage selection sees them.
  `ArchipelagoClient.lastReceivedItemindex` stops replayed items from being granted twice within a
  session.
- **Sending checks:** classic mode hooks `PickupDropletController.CreatePickupDroplet` and
  `ChestBehavior.ItemDrop`, counts pickups, and replaces every *N*-th drop with a check. Explore
  mode's `LocationHandler` hooks interactables per type.
- **Environment gating (`StageBlockerHandler`):** hooks `Run.CanPickStage` (returns false for
  blocked scenes), `Run.PickNextStageScene` (if nothing is allowed, falls back to the stage-1
  group and explains why in chat), `SceneDef.AddDestinationsToWeightedSelection` (forces the
  non-looped destination group), `SceneExitController.Begin`,
  `TeleporterInteraction.AttemptToSpawnAllEligiblePortals`, `PortalSpawner.Start`,
  `SeerStationController.SetTargetScene`, `PortalDialerController.PerformActionServer` (artifact
  portal), `FrogController.Pet` (the frog that opens a portal when petted), `MSObelisk` states, `LunarTeleporter`, and
  `VoidStageMissionController` (Void Locus deep portal). That's a good map of every way the game
  moves you between scenes.
- **Goal:** `On.RoR2.Run.BeginGameOver(GameEndingDef)`. If the ending is in the allowed set for
  `victory`, it sends `StatusUpdate(ClientGoal)`. `finalStageDeath` also counts dying on a final
  stage.
- **Persistence:** none locally. All progress comes from the server on connect
  (`LocationsChecked`/`MissingChecks`), and classic mode resumes counting from the first missing
  check.

## Lessons for our mode

1. **Separate game, separate mod.** Our item and location model (unlockables and challenges)
   doesn't overlap with Classic/Explore, so a new game name and a new plugin GUID keep things
   simple. The two mods hook the same methods (stage selection, game over), so ours should
   declare `[BepInIncompatibility("com.Ijwu.Archipelago")]`.
2. **The environment-gating idea is proven.** We'll reimplement it around `SceneDef.cachedName`
   instead of hard-coded scene indexes. Their mod remaps IDs in places (Planetarium/Void Locus),
   which shows how fragile indexes are.
3. **Main-thread queue for incoming items.** Keep this pattern.
4. **Host-only AP connection with relay to other players.** We'll use the same model, plus a
   relay for *challenge completions* from other players to the host (see
   [client design](../design/client-mod.md#multiplayer)).
5. **The apworld's environment tables and region graph** (MIT) are a good starting point for our
   environment regions. We'll extend them for DLC3 and DLC4 and key them by scene name.
6. **No local persistence.** They don't need it because their checks only happen during a run
   while connected. Ours *can* happen offline (challenges complete while disconnected), and the
   RoR2 profile gives us persistence for free.
