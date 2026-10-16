# Design: client mod (BepInEx plugin)

## Basics

- **Plugin:** `[BepInPlugin("<author>.ror2challenges.archipelago", "Archipelago Challenges", ver)]`,
  `[BepInDependency(R2API networking + command helper)]`, and
  `[BepInIncompatibility("com.Ijwu.Archipelago")]` because both mods hook the same stage-selection
  and game-over methods.
- **Target:** `netstandard2.1`. Packages: `RiskOfRain2.GameLibs`, `MMHOOK.RoR2`,
  `UnityEngine.Modules`, `BepInEx.Core`, `R2API.*`, `Archipelago.MultiClient.Net`. Same layout as
  the existing mod (see [research](../research/ror2-modding.md#toolchain)).
- **Threading:** AP callbacks enqueue work onto a `MainThreadQueue`, which is drained from
  `RoR2Application.Update`. No Unity calls happen on socket threads.
- **Lifecycle:** each component has `Hook()` and `Unhook()`. Hooks are active only while an AP
  session is bound to the active profile.

## Components

```
Plugin
 ├─ ApConnection         session, (re)connect, slot_data, item receipt, location send, data storage
 ├─ Catalog              embedded catalog.json: achievement id ↔ location id, unlockable ↔ item id, scenes, bosses
 ├─ ProfileManager       binds the AP slot to a dedicated UserProfile, validates it, switches to it
 ├─ ChallengeInterceptor turns achievement grants into location checks (and suppresses the vanilla reward)
 ├─ UnlockGranter        turns AP items into unlockables on the profile, then refreshes lobby and run state
 ├─ BossKillTracker      first kill per boss body → location
 ├─ RunOutcomeTracker    accepted ending + survivor → "Win as X" location → goal evaluation
 ├─ EnvironmentGate      blocks travel to environments not yet received
 ├─ Relay                R2API net messages for co-op (phase 2)
 └─ UI                   connect panel, status chat lines, challenge reward labels, environment list
```

## Profile strategy

**Problem:** the game decides what's unlocked, and which achievement trackers exist, from the
active `UserProfile`. A real, well-played profile already has most achievements, so their
trackers never get created (`UserAchievementManager.OnInstall` skips owned ones). It also has
lifetime stats that would instantly complete the milestone challenges.

**Solution:** each AP slot gets its own fresh profile.

1. **Binding.** The mod keeps `BepInEx/config/ror2challenges/bindings.json`, which maps
   `profileFileName → { seedName, slotName, server }`. The seed name comes from `RoomInfo`.
2. **MVP flow (manual).** The player makes a new profile through the game's own profile screen
   and connects while it's active. If the profile is unbound and **blank** (no achievements,
   zero stages completed), the mod binds it. If it's bound to a *different* seed, or isn't
   blank, the mod refuses and explains why.
3. **Later flow (automatic).** A "Create AP profile" button calls
   `PlatformSystems.saveSystem.CreateProfile(fileSystem, "AP – <slot>")` and logs the user into
   it.
4. **While bound,** the profile *is* the AP save:
   - Completed challenges are in `achievementsList`. Lifetime stats count only this multiworld's
     play.
   - Unlockables are exactly the Archipelago items received (plus vanilla non-AP unlockables like
     logs and newt statues, which accumulate normally).
5. **Real profile safety:** we never write to any profile that isn't bound.

Side effect: profiles can sync through Steam Cloud. That's fine, and it means the save follows
the player between machines.

## Challenges → checks (`ChallengeInterceptor`)

The vanilla flow (see [research](../research/ror2-modding.md#runtime-flow-tracking-and-granting)):
`BaseAchievement.Grant()` → `UserAchievementManager.Update()` → `UserProfile.AddAchievement(id, isExternal:true)`
→ `BaseAchievement.OnGranted()` (unlock token, report, lunar coins).

Hooks, active only on the bound profile:

| Hook | Behavior |
|---|---|
| `On.RoR2.UserProfile.AddAchievement` | Call `orig(id, isExternal: false)` so the achievement is recorded in the AP profile and its tracker isn't recreated, while **no Steam achievement** is pushed (decision D9). Then enqueue `LocationChecks([catalog.LocationFor(id)])`. |
| `On.RoR2.Achievements.BaseAchievement.OnGranted` | **Skip `orig`.** Don't call `AddUnlockToken` or `CmdReportUnlock`, since the reward is now an AP item. If `challenge_lunar_coins` is on, still award `lunarCoinReward` through `CallCmdAwardLunarCoins`. Keep the child-activity handling. One subclass overrides `OnGranted` (`DroneTechDefeatVultureBossWhileAirborneAchievement`) and must be reviewed. |
| Achievement notification / chat | Show "Challenge complete: X → sent *Item* to *Player*" using a cached `LocationScouts` result. |

**Challenges outside this seed** (DLC off, category or tag excluded): there's no location for
them. Two possible behaviors:

- (a) Let them complete with no effect.
- (b) Grant the vanilla reward, but only if that reward isn't an AP item in this seed.

**(a)** is simpler and safer, so that's the choice. The achievement still gets recorded, so its
tracker stops running.

**Prerequisite visibility:** survivor challenges are hidden in the challenge menu until their
prerequisite survivor-unlock *achievement* is owned (`CanSeeAchievement`). In AP, receiving the
survivor no longer means owning that achievement. Hook `UserProfile.CanSeeAchievement` to also
return true when the prerequisite's *reward* is unlocked.

## AP items → unlocks (`UnlockGranter`)

- **Received items** go through MultiClient.Net's `ItemReceived`, then the main-thread queue, then
  `Apply(itemId)`.
- **Unlockable items:** `profile.GrantUnlockable(UnlockableCatalog.GetUnlockableDef(name))`. This
  is idempotent, so replaying the whole received list on every connect is safe and needs no
  received-index bookkeeping for unlocks. Then:
  - In the lobby: `NetworkUser.SendServerUnlockables()` refreshes `PreGameController` choices
    and the character select screen.
  - During a run: `SendServerUnlockables()` on the client, and on the host
    `Run.RefreshUnlockAvailability()` followed by a drop-table rebuild. **To verify:** whether
    `BuildDropTable()` can safely run mid-run, or whether mid-run item unlocks should only apply
    from the next stage or run. New survivors and skills only matter in the next lobby anyway.
- **Environment items:** add the scene's `cachedName` to `EnvironmentGate.unlocked`.
- **Lunar Coin bundle:** `NetworkUser.CallCmdAwardLunarCoins(n)` when in a run, or
  `profile.coins += n` in menus. These are *not* idempotent, so they're tracked against a
  persisted received-index stored in AP data storage
  (`ror2c_{team}_{slot}_coin_index`).
- **Revoking:** never. AP items are permanent.

## Boss first kills (`BossKillTracker`)

`GlobalEventManager.onCharacterDeathGlobal` (host side): if `catalog.bossLocationFor(victimBody.name)`
exists and the location is still missing, send it. Rules:

- Count the kill if any player participated (the run as a whole), not only on the killing blow.
- Mithrix: the boss location fires on `BrotherHurtBody`'s death. Other multi-phase final bosses
  need checking against their actual body names in the dump.
- Umbra and Doppelganger variants and "elite" versions count as the base boss.

## Survivor wins and goal (`RunOutcomeTracker`)

`On.RoR2.Run.BeginGameOver(gameEndingDef)` (host): if the ending is in `accepted_endings`, then
for each participating player's survivor, send `"Win as <Survivor>"`. In single player that's
just you. Then **evaluate the goal**: count the checked locations in the "Survivor Wins" group
(from `session.Locations.AllLocationsChecked`). If the count is at least `goal_survivor_wins`,
send `StatusUpdate(ClientGoal)`. The goal is also re-evaluated on every connect.

## Environment gating (`EnvironmentGate`)

Reimplemented from the ideas in the existing mod's `StageBlockerHandler` (not copied; see the
license note in [research](../research/existing-ror2-archipelago.md)), keyed by
`SceneDef.cachedName`:

| Hook | Purpose |
|---|---|
| `Run.CanPickStage` | Return false for locked scenes |
| `Run.PickNextStageScene` | If nothing is allowed, fall back to an unlocked environment of the same tier, then to stage 1 (counted as a loop), and say why in chat |
| `Run.Start` / first stage | Pick the starting stage only from unlocked stage-1 environments |
| `TeleporterInteraction.AttemptToSpawnAllEligiblePortals`, `PortalSpawner.Start` | Don't spawn portals to locked realms (Bazaar, Gilded Coast, Void Fields, A Moment, Fractured, Void Locus, DLC paths) |
| `SeerStationController.SetTargetScene` | Bazaar seers only offer unlocked environments |
| `PortalDialerController.PerformActionServer` | Bulwark's Ambry needs its environment item |
| `SceneExitController.Begin` | Final safety net: redirect if the destination is locked |

`environment_shuffle: false` turns the whole component off.

## Persistence and resync

| Data | Stored in | Resync on connect |
|---|---|---|
| Completed challenges | AP profile (`achievementsList`) | Send `LocationChecks` for every owned achievement that has a location. Duplicates are harmless. |
| Boss kills, survivor wins | Server (checked locations). If offline, an `pending_checks.json` outbox next to the binding | Flush the outbox |
| Received unlocks and environments | Profile unlockables (derived) | Replay all received items (idempotent) |
| Non-idempotent filler (coins) | AP data storage index | Apply only items past the stored index |
| Goal | Server | Re-evaluate from checked locations |

**Same-slot co-op or a lost profile:** if the server says a challenge location is checked but the
profile doesn't have it, call `AddAchievement(id, isExternal:false)` so its tracker isn't
installed. This keeps profile and server consistent.

## Playing offline

You can play without a connection. Challenges are recorded in the profile and boss kills and
wins go to the outbox, so everything is sent on the next connect. Unlocks from other players
obviously need the connection.

## Multiplayer

**Phase 2.** Only the host connects to Archipelago (same model as the existing mod).

- **Unlock state for non-host players:** their profiles hold their *own* unlocks, which would
  leak into `unlockablesUnlockedByAnyUser` and the lobby rules. Fix this on the **host**: hook
  `Run.BuildUnlockAvailability` and `PreGameController.AnyUserHasUnlockable` so that
  AP-managed unlockables count only if the AP slot has them. Non-AP unlockables pass through
  unchanged.
- **Survivor and skill selection on clients** reads each client's own profile. Relay the slot's
  unlock list to clients (`ApUnlockStateMessage`). Clients with the mod override
  `HasSurvivorUnlocked`/`HasUnlockable` for AP-managed unlockables *only while in an AP lobby*,
  so their real profiles aren't touched.
- **Challenges completed by clients:** their trackers run on their own profiles, but a client's
  profile isn't the AP profile. Simplest rule: only the host's challenges count by default, with
  an option to also count clients' completions (relayed as `ChallengeCompletedMessage(id)` →
  host sends the check). Client profiles would have to be in a "challenge-tracking" state for
  this to work, which needs more design.

## UI

- **Lobby:** connect panel (server, port, slot, password), shown only when the active profile is
  bound or blank.
- **Challenge menu:** label each challenge with its AP item via `LocationScouts`
  ("→ *Hookshot* for *Link*"). Show excluded challenges as "not in this seed".
- **In run:** a chat line for each sent and received item. An objective-panel line such as
  "Survivor wins: 1 / 3".
- **Console commands:** `ap_connect`, `ap_disconnect`, `ap_status`, `ap_envs` (unlocked
  environments), `ap_resync`, and the dev-only `ap_dump` (see [data pipeline](data-pipeline.md)).

## Open technical checks (first spike)

1. Does `GrantUnlockable` followed by `SendServerUnlockables` in the lobby immediately unlock a
   survivor on the character select screen?
2. Can item unlocks be applied mid-run safely (`RefreshUnlockAvailability` and `BuildDropTable`)?
3. Does the `AddAchievement` + `OnGranted` interception pass every server-tracked achievement
   through the same path (`HandleServerAchievementCompleted` → `Grant` → `Update`)?
4. Profile creation and switching in code, and whether Steam Cloud handles extra profiles well.
5. Which endings, boss bodies and scenes exist for DLC3/DLC4 (from `ap_dump`).
