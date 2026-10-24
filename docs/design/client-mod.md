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
 ├─ ProfileGuard         name gate ("Archipelago" only), startup profile backups, Steam achievement guard
 └─ UI                   connect panel, status chat lines, challenge reward labels, environment list
```

## Profile strategy

**Problem:** the game decides what's unlocked, and which achievement trackers exist, from the
active `UserProfile`. A real, well-played profile already has most achievements, so their
trackers never get created (`UserAchievementManager.OnInstall` skips owned ones). It also has
lifetime stats that would instantly complete the milestone challenges.

**Solution:** play on a dedicated fresh profile named `Archipelago`.

### Profile safety (hard rules)

These are non-negotiable and come before any feature:

1. **Name gate.** Every component is inert unless the logged-in profile's name is exactly
   `Archipelago`. That means no hooks doing work, no connection UI, no reads or writes. There's a
   single `ProfileGuard.IsArchipelagoProfile(UserProfile)` check, and every hook calls it first.
   If the active profile changes away from `Archipelago`, the session disconnects and every
   hook is removed.
2. **Startup backup.** In `Awake`, before anything else and whatever profile is active, the mod
   copies **every** profile file (`UserProfiles/*.xml`) into
   `BepInEx/config/ror2challenges/profile_backups/<yyyy-MM-dd_HH-mm-ss>/`. It keeps the newest 30
   backups and deletes older ones; only its own backup folders are ever deleted. On this
   machine, profiles live at `Steam/userdata/<steamid>/632360/remote/UserProfiles/` (Steam
   Cloud). The mod should locate them through the game's own save file system and fall back to
   scanning `Steam/userdata`. If the backup fails, the mod logs an error and **stays disabled**
   for that session.
3. **Never touch Steam achievements.** The game pushes achievements to Steam in two places:
   `UserProfile.AddAchievement(…, isExternal: true)` and **`UserProfile.OnLogin()`, which
   re-pushes every entry in the profile's `achievementsList` each time it logs in**. So:
   - Archipelago completions are **never** written to the vanilla `achievementsList`. They live
     in a sidecar store (below). The `Archipelago` profile's own list stays empty, so even
     logging into it *without* the mod pushes nothing.
   - As a second safeguard, while the active profile is `Archipelago`, a hook on
     `AchievementSystem.AddAchievement` drops the call and logs a warning. Other profiles aren't
     affected.
4. **No other profile is ever written**, and the Archipelago profile is only changed through
   the specific hooks listed in this doc.

### How the Archipelago profile is used

1. **Binding.** The first time you connect on a blank `Archipelago` profile (no completions,
   zero stages completed), the mod binds it to that seed and slot. The binding is stored in
   `BepInEx/config/ror2challenges/bindings.json` as
   `profileFileName → { seedName, slotName, server }`, with the seed name from `RoomInfo`.
   Connecting to a different seed on a bound profile is refused with an explanation (delete
   or rename the profile and create a new `Archipelago` one). Supporting several seeds at once,
   for example via `Archipelago <suffix>` names, is a possible later relaxation.
2. **Completion store.** Completed challenges are stored in
   `BepInEx/config/ror2challenges/progress/<profileFileName>.json`. The AP server's
   checked-location list is the authority and gets merged back on connect, so a lost sidecar
   file is recovered automatically.
3. **Achievement reads.** For the Archipelago profile, `UserProfile.HasAchievement(id)` reads
   from the completion store. That stops trackers being recreated for completed challenges and
   makes the challenge menu show them as done.
4. **Everything else stays on the profile.** Lifetime stats count only this seed's play.
   Unlockables are exactly the Archipelago items received, plus vanilla non-AP unlockables
   (logs, newt statues) that accumulate normally.

Profiles sync through Steam Cloud, and that's fine. The sidecar files are local, but the server
restores them.

## Challenges → checks (`ChallengeInterceptor`)

The vanilla flow (see [research](../research/ror2-modding.md#runtime-flow-tracking-and-granting)):
`BaseAchievement.Grant()` → `UserAchievementManager.Update()` → `UserProfile.AddAchievement(id, isExternal:true)`
→ `BaseAchievement.OnGranted()` (unlock token, report, lunar coins).

Hooks, active only on the bound `Archipelago` profile:

| Hook | Behavior |
|---|---|
| `On.RoR2.UserProfile.AddAchievement` | **Don't call `orig`** (so nothing goes to `achievementsList` or Steam; see the profile safety rules). Add the id to the completion store, enqueue `LocationChecks([catalog.LocationFor(id)])`, and raise our own "challenge complete" notification. |
| `On.RoR2.UserProfile.HasAchievement` / `CanSeeAchievement` | Read from the completion store (see below for prerequisite visibility). |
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

`GlobalEventManager.onCharacterDeathServer` (host side). Rules:

- **A boss location is one encounter, not one body.** Several fights are built from separate
  bodies per phase. The 2026-10-16 playtest logged three "first kills" for one Mithrix fight:
  `BrotherBody`, then `BrotherThroneBody`, then `BrotherHurtBody`. Slot data will carry a
  `boss_bodies` table (`{"BrotherHurtBody": "Mithrix", ...}`) that lists **only the body whose
  death ends the encounter**. Every other phase body is ignored, and the location key becomes
  `boss:<BossId>`. The M2 client still records any champion body; this is replaced in M3.
- Count the kill if any player participated (the run as a whole), not only on the killing blow.
- Umbra and Doppelganger variants and "elite" versions count as the base boss.
- Never count logbook display bodies, ally versions, or bodies that only exist in the Simulacrum.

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
| Completed challenges | Completion store (sidecar JSON) | Send `LocationChecks` for every completed achievement that has a location. Duplicates are harmless. |
| Boss kills, survivor wins | Server (checked locations). If offline, an `pending_checks.json` outbox next to the binding | Flush the outbox |
| Received unlocks and environments | Profile unlockables (derived) | Replay all received items (idempotent) |
| Non-idempotent filler (coins) | AP data storage index | Apply only items past the stored index |
| Goal | Server | Re-evaluate from checked locations |

**Lost sidecar or a fresh machine:** if the server says a challenge location is checked but the
completion store doesn't have it, add it to the store so its tracker isn't installed. This
keeps the store consistent with the server.

## Playing offline

You can play without a connection. Challenges go to the completion store and boss kills and
wins go to the outbox, so everything is sent on the next connect. Unlocks from other players
obviously need the connection.

## Multiplayer

**Not planned. Best-effort only.** If it's ever attempted, these notes apply. Only the host
would connect to Archipelago (same model as the existing mod). Remember that profile rule 1
means non-host players would also need to be on profiles named `Archipelago`.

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

- **Lobby:** connect panel (server, port, slot, password), shown only on the `Archipelago`
  profile. On any other profile, the main menu shows one line: "Archipelago mod inactive:
  switch to a profile named Archipelago".
- **Challenge menu:** label each challenge with its AP item via `LocationScouts`
  ("→ *Hookshot* for *Link*"). Show excluded challenges as "not in this seed".
- **In run:** a chat line for each sent and received item. An objective-panel line such as
  "Survivor wins: 1 / 3".
- **Console commands:** `ap_connect`, `ap_disconnect`, `ap_status`, `ap_envs` (unlocked
  environments), `ap_skills` (locked and unlocked default skills), `ap_music` (randomized songs), `ap_traps` (traps waiting to spring), `ap_dev_trap <id>` (dev), `ap_dev_exitpod` (dev: leave the drop pod), `ap_resync`, and the dev-only `ap_dump` (see [data pipeline](data-pipeline.md)).

## Open technical checks (first spike)

1. Does `GrantUnlockable` followed by `SendServerUnlockables` in the lobby immediately unlock a
   survivor on the character select screen?
2. Can item unlocks be applied mid-run safely (`RefreshUnlockAvailability` and `BuildDropTable`)?
3. Does the `AddAchievement` + `OnGranted` interception pass every server-tracked achievement
   through the same path (`HandleServerAchievementCompleted` → `Grant` → `Update`)?
4. **Profile safety:** partly answered (2026-10-15). Plugins load (and back up profiles) well
   before the game loads profiles (`SaveSystem.LoadUserProfiles`) and long before it signs one
   in, so the backup and the Steam guard are in place in time. Profiles live in
   `Steam/userdata/<id>/632360/remote/UserProfiles`. The second-phase check against the game's
   own loaded profiles found nothing missed. **Still open:** confirm that a hooked
   `HasAchievement` is enough to stop trackers from being recreated.
5. ~~Which endings, boss bodies and scenes exist for DLC3/DLC4, and which N'kuhana ending
   wins~~. Answered by the first dump (`data/dump/game_dump.json`): `CRSacrificeEndingGood` is
   the win.
