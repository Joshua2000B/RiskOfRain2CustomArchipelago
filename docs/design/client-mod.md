# Design: client mod (BepInEx plugin)

## Basics

- **Plugin:** `[BepInPlugin("com.ror2challenges.archipelago", "Archipelago Challenges", ver)]` and
  `[BepInIncompatibility("com.Ijwu.Archipelago")]`, because both mods hook the same
  stage-selection and game-over methods. No R2API dependency.
- **Target:** `netstandard2.1`. Packages: `BepInEx.Core`, `RiskOfRain2.GameLibs`, `MMHOOK.RoR2`,
  `UnityEngine.Modules`, `Newtonsoft.Json`, `Archipelago.MultiClient.Net` (see
  [development](../development.md) for the build).
- **Threading:** Archipelago callbacks queue their work on `MainThread`, which runs it from the
  game's update loop. No Unity calls happen on socket threads.
- **Lifecycle:** every component installs its hooks once at startup, and every hook first checks
  `ProfileGuard.IsActive` (the signed-in profile is the safety-checked `Archipelago` one), so the
  mod is inert everywhere else.

## Components

Under `client/ROR2Challenges/` (2026-10-27):

```
Plugin.cs                      startup: profile backup, then every component's Install()
Safety/       ProfileGuard     name gate ("Archipelago" only), activation and deactivation events
              ProfileBackup    timestamped backup of every profile at startup
              ProfileRestore   ap_restore_profile: writes a backup back through the game's own storage
              SteamAchievementGuard  drops Steam/EOS achievement calls on the Archipelago profile
Connection/   ApConnection     session, (re)connect, slot data, items received, checks sent, goal
              ConnectionCommands     ap_connect / ap_reconnect / ap_disconnect / ap_status
              ExpansionCheck   warns at run start when the run's DLCs differ from the seed's
Progress/     ProgressStore    the per-profile progress file (binding, completions, kills, visits, ...)
Challenges/   ChallengeInterceptor   achievement grants → checks, vanilla rewards suppressed
              CustomChallenges / SkillTrackers   the custom challenges' trackers
              ArtifactTrials, ChallengeObjects   artifact trials; challenge props (N'kuhana's altar, ...)
Unlocks/      UnlockGate, SurvivorGate, SkillGate  received unlocks, survivors and default skills
Tracking/     KillTracker, VisitTracker, RunOutcomeTracker   first kills (bodies and elite types), visits, wins
Stages/       EnvironmentGate, StageTierGate, NextStageChoice, DifficultyGate
Interactables/InteractableGate interactable shuffle
Traps/        TrapGate         traps
Gifts/        GiftGate         filler gifts (items, gold, experience, a drone), queued until you're in a stage
Music/        MusicShuffle     music randomization
Dev/          DevCommands, GameDataDump   ap_* dev commands; ap_dump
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
   `Archipelago`. That means no hooks doing work, no connection, no reads or writes. There's a
   single `ProfileGuard.IsActive` check, and every hook calls it first.
   If the active profile changes away from `Archipelago`, the session disconnects and every
   hook is removed.
2. **Startup backup.** In `Awake`, before anything else and whatever profile is active, the mod
   copies **every** profile file (`UserProfiles/*.xml`) into
   `BepInEx/config/ROR2Challenges/profile_backups/<yyyy-MM-dd_HH-mm-ss>/`. It keeps the newest 30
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
   - As a second safeguard, while the active profile is `Archipelago`, hooks on
     `AchievementSystemSteam.AddAchievement` and `AchievementSystemEOS.AddAchievement` drop the
     call and log a warning. Other profiles aren't affected.
4. **No other profile is ever written**, and the Archipelago profile is only changed through
   the specific hooks listed in this doc.

### How the Archipelago profile is used

1. **Binding.** The first time you connect on a blank `Archipelago` profile, the mod binds it to
   that seed and slot (`BoundSeed`, `BoundSlot` in its progress file). Connecting to a different
   seed on a bound profile is refused with an explanation (create a new `Archipelago` profile, or
   `ap_dev_reset confirm` while developing).
2. **Progress file.** `BepInEx/config/ROR2Challenges/progress/<profileFileName>.json` holds the
   binding and everything done on the profile: completed challenges (vanilla and custom), first
   kills (bodies and elite types), visited scenes, used interactables, wins, received unlocks,
   and how many received items were applied. The server's checked-location list is merged back
   on connect, so a lost file recovers its challenge completions.
3. **Achievement reads.** For the Archipelago profile, `UserProfile.HasAchievement(id)` reads
   from the progress file. That stops trackers being recreated for completed challenges and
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
| `On.RoR2.UserProfile.AddAchievement` | **Don't call `orig`** (so nothing goes to `achievementsList` or Steam; see the profile safety rules). Add the id to the progress file, send its location (`ach:<id>`), add a log line, and show the game's challenge popup itself (`ApPopups.ChallengeCompleted`), since the game won't. |
| `On.RoR2.UserProfile.HasAchievement` / `CanSeeAchievement` | Read from the progress file (see below for prerequisite visibility). |
| `On.RoR2.Achievements.BaseAchievement.OnGranted` | **Skip `orig`.** Don't call `AddUnlockToken` or `CmdReportUnlock`, since the reward is now an AP item. If `challenge_lunar_coins` is on, still award `lunarCoinReward` through `CallCmdAwardLunarCoins`. Keep the child-activity handling. One subclass overrides `OnGranted` (`DroneTechDefeatVultureBossWhileAirborneAchievement`) and must be reviewed. |
| Chat | "Challenge complete: X". The item it sent shows in the Archipelago log, from the server's own message. |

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

## AP items → unlocks (`UnlockGate`, `SurvivorGate`, `SkillGate`)

- **Received items** arrive through MultiClient.Net's `ItemReceived`, then the main-thread queue.
  Each item's payload comes from slot data `items` (`unlock:`, `survivor:`, `defskill:`,
  `env:`, `interactable:`, `trap:`, `coins:`).
- **Unlockables:** `UserProfile.GrantUnlockable`, idempotent, so replaying the whole received list
  on every connect is safe. New survivors and skills show up in the lobby; item unlocks mid-run
  join the drop tables (checked in M1).
- **Default survivors and default skills** have no unlockable, so their gates answer the game's
  "is this unlocked?" questions from the progress file (see [skill challenges](skill-challenges.md)).
- **Empty skill slots** (default skill lock; user, 2026-12-27): the first skill for a slot equips itself, a default
  skill or a challenge reward, in the profile's loadout and, mid-run, on your body and in the run's loadout. A slot
  that already has a skill is left alone.
- **Environments, interactables:** recorded in the progress file and read by their gates.
- **Lunar Coin bundles and traps** are not idempotent, so only items past the progress file's
  `ItemsApplied` count are applied.
- **Revoking:** never. AP items are permanent.

## Kill checks (`KillTracker`)

`GlobalEventManager.onCharacterDeathServer` (host side). Rules:

- **A kill location is one encounter, not one body.** Several fights are built from separate
  bodies per phase (one Mithrix fight is `BrotherBody`, `BrotherThroneBody`, `BrotherHurtBody`).
  Slot data `kill_bodies` maps each body to its location, and only the body whose death ends the
  encounter is listed for a multi-phase boss.
- **Kill credit** (decided 2026-10-24): the killing blow comes from you or your minions (drones,
  turrets, ...). Monster infighting and deaths with no killer (falls, hazards) don't count.
- **Elite kills:** a kill of a monster with one of an elite type's buffs (slot data `elites`,
  the game's EliteDefs including the Honor variants) is that type's first kill.
- Every first kill is recorded, in or out of the seed; only the seed's ones are sent.

## Survivor wins and goal (`RunOutcomeTracker`)

`On.RoR2.Run.BeginGameOver(gameEndingDef)` (host): a win is recorded in the progress file with
the local player's survivor and the ending; if the ending is in `accepted_endings`, `"Win as
<Survivor>"` is sent. Then **evaluate the goal**: every enabled part must be done (survivor wins
from the checked `win:` locations, final bosses from the first kills, exploration from the
visits). Then send `StatusUpdate(ClientGoal)`. The goal is also re-evaluated on every connect,
and `ap_status` shows its progress.

## DeathLink (`DeathLinkBridge`)

With `death_link` on, the connection enables MultiClient.Net's DeathLink service.
`Run.onClientGameOverGlobal`: an ending that isn't a win and isn't `CRSacrificeEndingBad`
(offering yourself to N'kuhana too early) is a Defeat screen, so a death is sent. Its cause is the
game's own death quote as other players read it: the run report's `finalMessageToken` (the quote
your Defeat screen shows as its `_2P` text) in English with the slot name, so "Choose a new
character?" goes out as "Tester should select a different character." Without one (or for the
moon's escape timer) it falls back to the killer and stage. The game only ends a run once nobody can revive, so a
revive sends nothing. A received death (handled on the main thread) waits for a living body in a
run, then `HealthComponent.Suicide()`; outside a run it is ignored. That death's quote is
replaced (`GlobalEventManager.OnPlayerCharacterDeath`): a token `ROR2CHALLENGES_DEATHLINK` (and
`_2P`) is set to a random variation naming the source, used for the chat line and the game-over
screen's final message. The variations are the `Quotes` list at the top of `DeathLinkBridge.cs`
(`{0}` the victim, `{1}` the player who died first). A run lost to a received death sends nothing back; a revive clears that.

## Environment gating (`EnvironmentGate`)

Reimplemented from the ideas in the existing mod's `StageBlockerHandler` (not copied; see the
license note in [research](../research/existing-ror2-archipelago.md)), keyed by
`SceneDef.cachedName`:

| Hook | Purpose |
|---|---|
| `Run.CanPickStage` | Return false for locked scenes |
| `Run.PickNextStageScene` | If nothing is allowed, fall back to an unlocked environment of the same tier that some teleporter leads to (in a stage's destination list, as the game's own pick needs; this leaves out the green-portal stages Reformed Altar, Treeborn Colony and Golden Dieback), then to stage 1 (counted as a loop), and say why in the log. Loop-only variants (Viscous Falls, Disturbed Impact, Iron Auroras, Golden Dieback) are left out until 4 stages are cleared, as the game's own looped destination lists do (stage-tier shuffle picks too) |
| `Run.Start` / first stage | Pick the starting stage only from unlocked stage-1 environments |
| `TeleporterInteraction.AttemptToSpawnAllEligiblePortals`, `PortalSpawner.Start` | Don't spawn portals to locked realms (Bazaar, Gilded Coast, Void Fields, A Moment, Fractured, Void Locus, DLC paths) |
| `SeerStationController.SetTargetScene` | Bazaar seers only offer unlocked environments |
| `PortalDialerController.PerformActionServer` | Bulwark's Ambry needs its environment item |
| `SceneExitController.Begin` | Final safety net: redirect if the destination is locked |
| `CursedBookSacrificeZone.CanPickStage` | Reincarnation's sacrifice zones only lead to unlocked environments: the 30-second reroll (any scene of the same `stageOrder`, which skips `Run.CanPickStage`) picks among unlocked ones, and a zone whose destination is locked isn't valid, so the ritual neither kills nor moves anyone (refusing the exit later would leave the players it killed) |
| `ExplicitPickupDropTable.GenerateWeightedSelection` (`Stages/ReincarnationGate.cs`) | Reincarnation only from the Winnowings' cauldron (logic: `Winnowings AND Cauldron`): out of explicit tables that offer other pages too (the cauldron's `dtPageDie` offers only it). The page lists and groups are the item pool gate's (next rows): Reincarnation is always in its blocked set |
| `Run.BuildDropTable` (`Unlocks/ItemPoolGate.cs`) | Item randomization ([design](item-randomization.md)), and Reincarnation. Before the build: items unlocked since the lobby (received Archipelago items, unlockables granted mid-run) join the run's availability mask. After the build: locked items and Reincarnation leave every drop list; the per-tier lists the game appends to on every build are deduplicated. Locked items stay in the mask, so sources that name an item can still give it |
| `PickupPickerController.GetOptionsFromPickupState`, `PickupTransmutationManager.GetAvailableGroupFromPickupIndex`, `EnigmaArtifactManager.OnRunStartGlobal` | Command cubes grey out locked items and the Recycler leaves them out (except the pickup being changed: a Command cube for Reincarnation still offers it); Enigma only rolls unlocked equipment |
| (mid-run unlock) | `Run.BuildDropTable`, then the private `PickupTransmutationManager.RebuildAvailablePickupGroups` and `PickupDropTable.RegenerateAll` by reflection: the new item drops from the next roll on (chests that already rolled keep theirs). Void suppressor removals are kept |
| `Run.AdvanceStage` + `Run.modifyAdvanceStage` (`Stages/StageCounter.cs`) | The stage counter only goes up along the normal path: a clear counts only if the stage you land on (the one after a hidden realm) allows it (loop start + its tier − 1). So an early loop-back holds the counter, which never goes down: it stops at the highest tier reached − 1 until a tier-5 stage is left (a real loop). Hidden realms keep the game's rule (entering counts, leaving doesn't) |
| `Run.RecalculateDifficultyCoefficentInternal` | The held-back stages still count for difficulty (server side) |
| `Run.spawnWithPod` getter (MonoMod `Hook`; MMHOOK has no property hooks) | The drop pod only on the run's first stage: the game uses it while no stage is cleared, which a held counter would repeat on every loop-back to a stage 1 |

`environment_shuffle: false` turns the whole component off.

## Persistence and resync

| Data | Stored in | Resync on connect |
|---|---|---|
| Completed challenges, first kills, visits, uses, wins | Progress file | Every one that is a location of the seed is sent again. Duplicates are harmless. |
| Challenge checks the server has but the file lacks | Server | Added to the progress file, so their trackers stay off |
| Received unlocks, environments, interactables, skills | Profile unlockables and the progress file | All received items are replayed (idempotent) |
| Non-idempotent items (coins, traps) | Progress file `ItemsApplied` | Only items past it are applied |
| Goal | Server | Re-evaluated from checked locations and the progress file |

## Playing offline

You can play without a connection. Everything goes to the progress file and is sent on the next
connect. Unlocks from other players obviously need the connection.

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

- **Connecting:** the connect panel (`UI/ConnectPanel`, M12) at the bottom right of the title
  screen, only with an Archipelago profile signed in: Server (host:port), Slot and an optional
  Password, starting from the profile's last server and slot; Connect (or Enter in a field), Reconnect
  (the profile's own slot on its last server, like `ap_reconnect`) and Disconnect. A status line
  says whether you're connected; the last attempt's result (`ApConnection.ConnectFinished`: refused,
  wrong seed for this profile, profile not blank, old apworld, ...) shows under the buttons. Logging
  in runs on a background thread, so a server that doesn't answer doesn't freeze the game. RoR2 runs
  several `MPEventSystem`s and swaps `EventSystem.current` between them, which leaves a plain
  `TMP_InputField` without focus (keys go to menu navigation); the panel handles clicks itself and,
  like the game's console, keeps the focused field selected in player 1's event system every frame.
  The console commands (`ap_connect <server> <slot> [password]`, `ap_reconnect`, `ap_disconnect`)
  still work.
- **Archipelago log** (`UI/ApLog`, M12): a panel of its own at the right edge, in the menus and
  in runs (a `ScreenSpaceOverlay` canvas built in code, with the game's font). Closed, it shows
  each new line for 10 seconds, like the chat; opened with F6 (config `UI.LogKey`; works while moving) or `ap_log`,
  it shows the last 300 lines and scrolls with the mouse wheel or Page Up/Down, keeping your place
  as lines arrive. It holds the mod's own messages (goal progress, traps, warnings, DeathLink,
  completed challenges; `UI.AlsoInChat` copies them to the game's chat too) and the server's
  messages (`Connection/ServerMessages`, from MultiClient.Net's message log, in the server's
  colors): by default (`UI.ServerMessages = Relevant`) items you send or receive, hints about
  them, chat, server notices, goals and releases; `All` adds everyone's items and joins. Checks
  have no line of their own any more: the server's "found"/"sent" line names the location.
  Server messages also go to the BepInEx log as `Server: ...`.
- **Chat link** (`Connection/ChatLink`, M12): a hook on `ChatBox.SubmitChat` also sends what you
  type to the server as your slot's chat (`Say`; config `Chat.SendToArchipelago`, on by default),
  on the Archipelago profile while connected. A line starting with `!` is an Archipelago command:
  it goes to the server only (the field is emptied before the game's own handling, which then
  just closes the box). The server repeats every chat line to everyone, commands included; the
  repeat of a plain line you sent is left out of the log, since the game's chat shows it.
  `ap_dev_chat` sends a line through the same path.
- **Tracker** (`UI/TrackerPanel`, `Tracker/`, M12): while the scoreboard is open (TAB), a panel
  at the left edge lists the unchecked locations you can do **at this moment**, not everything in
  logic: "This stage" (kills, interactables and challenges tied to the environment you're on) and
  "This run" (the rest, for the survivor you're playing). `TrackerLogic` evaluates slot data
  `tracker` (the seed's logic, simplified by the apworld) in two modes. A location's own terms are
  about now: the survivor is the one you play, an environment or spawn place is the stage you're on
  (with its stages cleared, counted for real). Stage N, Loop, endings, `run` groups (Can Win) and
  counts (things gathered over a run, e.g. three portals) are about what logic reaches with the
  items received so far. So Defeat Mithrix shows on Commencement only, Death Do Us Part on
  Abandoned Aqueduct as Engineer, REX or Captain, Win as Commando all run as Commando. Skills count
  when unlocked (not only when equipped). Each row has the challenge's description (the game's, or
  the custom challenge's) and, where something counts up, its progress
  (`Tracker/ChallengeProgress`): game challenges the game reports progress for (stat milestones
  such as I Love Dying!, Logbook entries, ...; the game's fraction times its `statRequirement` or
  `requirement`, found by reflection) and the mod's own counters. Other game challenges keep their
  progress in private tracker state and show none. Visits are left out (arriving is the check).
  Refreshed every second while open; the mouse wheel scrolls, and the panel keeps its place between
  openings. `ap_tracker` prints the list, and
  `ap_tracker pin` keeps the panel open (unattended tests). Seeds from before the tracker say so.
- **Survivor control settings** (`UI/SurvivorSettings`, 2026-12-22): the settings menu hides a
  survivor's control settings until it is unlocked (`HideIfUnlockableNotOwned`). On the Archipelago
  profile they are open from the start; the DLC check stays, and nothing is granted.
- **Check counts for choosing what to play** (`Tracker/CheckCounts`, 2026-12-21), the tracker's
  logic asked about a survivor or a stage instead of the moment:
  - **Character select** (`UI/SurvivorChecksTab`): an "Archipelago" tab after Overview, Skills and
    Loadout (a copy of the Overview tab's button and page; its text is ours) lists the checks you
    can do this run **as that survivor**, with descriptions and progress. Those are the ones that
    hold as that survivor but not as no survivor in particular (wins, survivor challenges, ...),
    with environments and spawn places counted wherever logic can reach them (`Moment.AnyEnvironment`).
    It ends with how many checks any survivor could do. The copy's colored parts join the game's
    `primaryColorImages` / `primaryColorTexts`, so the tab changes color with the survivor. Each playable survivor's icon gets a badge
    with its count.
  - **Lunar Seers** (`UI/SeerLabels`): above every seer's portal (the Bazaar's and the teleporter
    seers), the number of checks on the stage it points to and that stage's name: the tracker's
    "This stage" list there, as the survivor you're playing, with the stages cleared you'd arrive
    with (`StageCounter.ClearsOnArrival`: leaving a normal stage counts unless the counter would
    hold it; leaving the Bazaar never does), plus the stage's visit check if it's still open. The
    label is a copy of the game's price hologram (`Prefabs/CostHologramContent`, the gold over a
    chest), so it has its font and outline, a little bigger, and always shown.

  Both refresh every second and recompute only when items arrive or checks are done. `ap_checks`
  prints the per-survivor counts and each seer's list; `ap_checks <survivor>` prints the tab.
- **Goal objectives** (`UI/GoalObjectives`, M12): each enabled goal part is a line in the HUD's
  objective panel (`ObjectivePanelController.collectObjectiveSources`, one source object per part,
  progress from `ApConnection.GoalProgress` every half second), kept below the game's own
  objectives and checked off when done. During the Solus Wing's last phase (the panel's own test:
  `SolutionalHauntReferences` has Solus Wing members left and its `desperationManager` is in
  desperation, which is when the panel shows the glitched "YOU WILL NOT LEAVE ALIVE"), or while a
  `GenericObjectiveProvider` is glitched, ours are glitched the same way: 15% of the characters swapped
  for symbols, redone every 0.06-0.3 s. Only while connected.
- **Item popups** (`UI/ApPopups`, M12): each newly received item gets the game's own challenge
  popup (`Prefabs/UI/AchievementNotificationPanel`) with "Received <item>", who it came from and
  where, and the item's icon (its challenge's icon for unlocks; portraits, stage previews, skill
  icons, drone and turret pictures (the drone whose broken spawn card is the kind's) and the lunar coin otherwise). They take turns with real challenge popups, one at a time;
  at most four wait, the rest become one "And N more" popup. A progression item plays the
  challenge sound, others the pickup sound. Traps stay silent. Not on the game-over screen.
  A check that finds another player's item gets "Sent <item>" / "to <player> (<location>)" with
  the Archipelago logo (from the server's message). Completed challenges get a popup like the
  game's (name and description), since the game never sees them complete; it shows the game logo
  rather than the challenge's own icon, which pictures a reward the challenge doesn't give here.
  The logos are PNGs in the plugin's `icons` folder, from `client/ROR2Challenges/Assets` (deployed
  by the build): `archipelago.png` (Archipelago's `data/icon.png`) and `ror2.png`, the fallback
  for anything without an icon of its own (the Archipelago logo stands in while it's missing).
- **Console commands:** `ap_status`, `ap_log`, `ap_survivors`, `ap_skills`, `ap_envs`, `ap_interactables`,
  `ap_challenges`, `ap_unlocks`, `ap_music`, `ap_traps`, `ap_restore_profile`; dev-only:
  `ap_grant`, `ap_dev_reset`, `ap_dev_complete`, `ap_dev_win`, `ap_dev_kill`, `ap_dev_elite`, `ap_dev_deathlink`,
  `ap_dev_visit`, `ap_dev_seers`, `ap_dev_block` / `ap_dev_unblock`, `ap_dev_trap`,
  `ap_dev_exitpod`, `ap_dev_popup`, `ap_dev_log`, `ap_dev_glitch`, `ap_dev_teleporter`, `ap_dev_interactable`, `ap_dev_screenshot`, `ap_dump` (see [development](../development.md) for what each does).
- **Decided against (2026-12-22):** challenge-menu labels with each challenge's item, and a hint
  display beyond `!hint` in chat and the Archipelago log.

## Open technical checks (first spike, M1; kept for history)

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
