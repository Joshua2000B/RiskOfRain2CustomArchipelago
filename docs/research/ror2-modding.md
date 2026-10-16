# Research: Risk of Rain 2 modding

Sources: the [R2Wiki](https://risk-of-thunder.github.io/R2Wiki/) (Getting Started, Hooking,
Networking pages), the build setup of the existing Archipelago mod, and a local decompile of the
installed game's `RoR2.dll` and `Assembly-CSharp.dll` (made 2026-10-15 with `ilspycmd` 11.1). All
class and method names below come from that decompile. Re-check them after game updates.

## Toolchain

| Piece | What it is | Notes |
|---|---|---|
| **BepInEx 5** (`bbepis-BepInExPack`) | Mod loader | Plugins are `BaseUnityPlugin` subclasses with `[BepInPlugin(guid, name, version)]` |
| **RoR2BepInExPack** | Community fixes for the game, plus a dependency of most mods | |
| **HookGenPatcher / MMHOOK** | Generates `MMHOOK_RoR2.dll` with `On.*` and `IL.*` hook events for every game method | Also available as the NuGet `MMHOOK.RoR2` package for compiling |
| **R2API** (split assemblies) | Community API. We need `R2API.Networking` (custom net messages) and `R2API.CommandHelper` (console commands), maybe `R2API.Language` | The existing AP mod depends on these |
| **RiskOfRain2.GameLibs** (NuGet) | Stripped and publicized game assemblies to compile against | No game install needed to build |
| **UnityEngine.Modules** (NuGet) | Unity reference assemblies | The game currently uses Unity 2021.3.x |
| **Archipelago.MultiClient.Net** (NuGet) | AP protocol library | 6.7.1 in the existing mod |
| **r2modman** | Mod manager. Profiles keep test setups separate. | You already have an `Archipelago` profile |
| **ilspycmd / dnSpy / ILSpy** | Decompiler for reading game code | `ilspycmd` worked fine for this research |

**Project shape** (copied from the existing mod's `.csproj`): `netstandard2.1`,
`LangVersion preview`, `AllowUnsafeBlocks`, package sources `nuget.bepinex.dev` plus nuget.org,
and a post-build step that copies the DLL and PDB into the r2modman profile's
`BepInEx/plugins/<Author>-<Mod>/` folder and zips a Thunderstore package.

**Thunderstore package:** `manifest.json` (name, version_number, website_url, description,
dependencies such as `bbepis-BepInExPack-5.4.2101`, `RiskofThunder-HookGenPatcher-1.2.3`,
`tristanmcpherson-R2API-…`), `icon.png` (256×256), `README.md`, `CHANGELOG.md`, and the DLLs.

**Dev tips from the R2Wiki:** build Debug and copy the `.pdb` so stack traces show line numbers.
Keep a clean r2modman profile for development. Use the BepInEx console with filtering.

## Hooking

- **On hooks** (`On.RoR2.Run.PickNextStageScene += (orig, self, choices) => { ...; orig(self, choices); }`)
  wrap a method. You can run code before or after it, change its arguments, or skip `orig`. They
  are simple and robust across minor updates.
- **IL hooks** (`IL.RoR2.X.Method += il => { var c = new ILCursor(il); ... }`) patch individual
  instructions. They're more precise but break more easily when the game changes.
- Hooks are **global**. Install them only while an AP session is active and remove them on
  disconnect. The existing mod follows this Hook/UnHook-per-handler pattern.
- Everything Unity-related must run on the **main thread**. AP callbacks from
  MultiClient.Net arrive on socket threads. The existing mod got crashes from this (its DeathLink
  fix). Queue incoming work and drain the queue in an update hook.

## Networking (multiplayer)

RoR2 uses UNet. One player hosts as the server, and every player (host included) is a client.
`NetworkServer.active` means "I'm the host". Custom messages go through
`R2API.Networking.NetworkingAPI.RegisterMessageType<T>()` with `INetMessage` types sent to
`NetworkDestination.Clients` or `Server`. The existing AP mod connects **only the host** to
Archipelago and relays state to other players this way.

## Achievements and unlocks: the core of this project

### Data model

- **`AchievementDef`**: `identifier`, `unlockableRewardIdentifier`,
  `prerequisiteAchievementIdentifier`, `nameToken`, `descriptionToken`, `lunarCoinReward`, `type`
  (client tracker class), `serverTrackerType` (optional server-side tracker class), `serverIndex`,
  and `childAchievementIdentifiers`.
- Achievements are declared with **`[RegisterAchievement(identifier, unlockableRewardIdentifier, prerequisiteAchievementIdentifier, lunarCoinReward, serverTrackerType)]`**
  on a `BaseAchievement` subclass. `AchievementManager` collects them by reflection at startup.
  Every achievement in the current game is in `RoR2.dll`; `Assembly-CSharp.dll` has none. The
  current game has **205**. See [`data/achievements_snapshot.csv`](../../data/achievements_snapshot.csv).
- **`UnlockableDef`** lives in `UnlockableCatalog`, keyed by name: `Characters.Mage`,
  `Skills.Huntress.Snipe`, `Skins.Commando.Alt1`, `Items.Clover`, `Artifacts.Sacrifice`, and so
  on. Equipment unlocks also use the `Items.` prefix (for example `Items.BFG` is the Preon
  Accumulator). `UnlockableCatalog.GetExpansionDefForUnlockable` links an unlockable to a DLC.
- **`prerequisiteAchievementIdentifier` only affects visibility**
  (`UserProfile.CanSeeAchievement`). For example, survivor challenges stay hidden until that
  survivor is unlocked. It does **not** stop a tracker from running.

### Reward breakdown (current game)

| Reward category | Count | Examples |
|---|---|---|
| Characters | 14 | Bandit, Acrid, Captain, Engineer, Mercenary, Void Fiend, Loader, MUL-T, REX, Artificer, CHEF, False Son, Drifter, Acolyte |
| Skills | 65 | Alternate abilities per survivor |
| Skins | 62 | Mastery (Monsoon win), Meridian, Purge, Decompile, Hexes, Ultima, ChampRush variants |
| Items | 44 | Item *and* equipment unlocks (Clover, Crowbar, Preon Accumulator, …) |
| Artifacts | 20 | One per artifact trial |

Survivors with no unlock challenge are always available: Commando, Huntress, Railgunner, Seeker,
Operator (`DroneTech`), and Enforcer (`Enforcer2`). Railgunner and the others still need their DLC.
The four expansions show up in code as `DLC1Content` (Survivors of the Void), `DLC2Content`
(Seekers of the Storm), `DLC3Content` (Alloyed Collective) and `DLC4Content` (Hallowed Concepts:
Acolyte, Enforcer, the "ChampRush" and "Ultima" challenges).

### Runtime flow: tracking and granting

`UserAchievementManager` exists once per `LocalUser` and works like this:

1. **`OnInstall(localUser)`**: for every achievement, if `userProfile.HasAchievement(id)` is
   false it creates the tracker (`Activator.CreateInstance(def.type)`) and calls
   `tracker.OnInstall()`. **Achievements the profile already has get no tracker.** If the profile
   has the achievement but is missing its unlockable, the unlockable gets re-added.
2. Trackers subscribe to game events. Server-side trackers ask the host to run a
   `BaseServerAchievement` (`SetServerTracked`), which calls `CallRpcGrantAchievement` back to the
   owning client when it completes.
3. **`BaseAchievement.Grant()`** checks DLC entitlement for the reward (and **does nothing if the
   player doesn't own that DLC**), checks `isParticipating`, then sets `shouldGrant` and
   increments `dirtyGrantsCount`.
4. **`UserAchievementManager.Update()`** handles each pending grant:
   `userProfile.AddAchievement(id, isExternal: true)` (which also pushes the **platform/Steam
   achievement**), then `OnGranted()`, `OnUninstall()`, and `CmdReportAchievement` (the chat
   announcement).
   **Also, `UserProfile.OnLogin()` pushes every entry in `achievementsList` to the platform
   achievement system each time a profile logs in.** Those two calls are the only places that
   call `PlatformSystems.achievementSystem.AddAchievement`.
5. **`BaseAchievement.OnGranted()`** calls `CmdReportUnlock` to the server, then
   `userProfile.AddUnlockToken(rewardId)` (**this is the actual unlock**), then
   `CmdAwardLunarCoins`. Only one subclass overrides `OnGranted`
   (`DroneTechDefeatVultureBossWhileAirborneAchievement`). Check it before hooking.

### Lifetime-stat challenges read the profile

`BaseStatMilestoneAchievement` reads `userProfile.statSheet` lifetime stats, for example
`totalStagesCompleted >= 30` for Engineer and `totalKills >= 3000` for Slaughter. Others also
read profile-wide state: `FindUniqueNewtStatues` counts `NewtStatue.*` unlockables, `LogCollector`
counts logs, and `Discover10UniqueTier1` and `Discover5Equipment` use discovered pickups.

On a well-used profile these are already satisfied, so they'd complete the moment their tracker
is installed. **This is the main reason the client design uses a dedicated fresh profile.**

### How unlocks gate gameplay

All unlock checks eventually read the profile's stat sheet:

- `UserProfile.HasUnlockable(def)` → `statSheet.HasUnlockable(def)`.
  `UserProfile.GrantUnlockable(def)` and `RevokeUnlockable(def)` write it and fire
  `UserProfile.onUnlockableGranted`.
- **Character select and loadouts** (client side): `UserProfile.HasSurvivorUnlocked`,
  `CharacterSelectController`, `LoadoutPanelController`, and `Loadout` enforcement all check the
  local profile.
- **Multiplayer:** each client sends its unlock list to the server
  (`NetworkUser.SendServerUnlockables` → `CmdSendNewUnlockables` → `NetworkUser.unlockables`).
- **Lobby rule choices** (`PreGameController`): an item, equipment or artifact choice is allowed
  if **any** user has its unlockable (`AnyUserHasUnlockable`).
- **During a run** (`Run`): `BuildUnlockAvailability()` builds `unlockablesUnlockedByAnyUser` and
  `unlockablesUnlockedByAllUsers` from `NetworkUser.unlockables`, and `IsUnlockableUnlocked` reads
  them. `BuildDropTable()` uses these to decide which items can drop. `RefreshUnlockAvailability()`
  and `ForceUnlockImmediate(def)` exist for unlocking mid-run.
- Other consumers: `DirectorCard` (spawn cards that need unlockables), `PurchaseInteraction`,
  `HideObjectsIfUnlockable`, `GameObjectUnlockableFilter`, the logbook, `BazaarUpgradeInteraction`.

**Takeaway:** if the player's *profile* holds exactly the unlockables that Archipelago has
granted, the whole game respects that state with no further hooks. That's true for single
player, and for multiplayer too as long as every participant's unlock set is controlled (see the
client design).

### Endings, bosses, scenes

- `Run.BeginGameOver(GameEndingDef)` is the hook the existing mod uses to detect wins. The
  ending defs are `RoR2Content.GameEndings.MainEnding` (Mithrix),
  `.LimboEnding` (A Moment, Whole), `.ObliterationEnding`, `DLC1Content.GameEndings.VoidEnding`
  (Voidling) and `DLC2Content.GameEndings.RebirthEndingDef` (False Son). DLC3 and DLC4 endings
  still need checking.
- **Boss kills:** `GlobalEventManager.onCharacterDeathGlobal` (`DamageReport`, with `victimBody`,
  `victimBodyIndex`, `victimIsChampion`) catches every death. Match on `BodyCatalog` names (for
  example `BrotherHurtBody` for Mithrix and `SuperRoboBallBossBody` for the Alloy Worship Unit).
- **Scenes:** `SceneDef` has `cachedName` (stable string, for example `golemplains`),
  `stageOrder`, `sceneType`, `requiredExpansion`, `validForRandomSelection`, and destination
  groups. **Scene *indexes* change between game versions.** The existing mod hard-codes them,
  which is fragile. We'll key everything by `cachedName`.

## Useful references

- R2Wiki: [First mod](https://risk-of-thunder.github.io/R2Wiki/Mod-Creation/Getting-Started/First-Mod/),
  [Hooking](https://risk-of-thunder.github.io/R2Wiki/Mod-Creation/C%23-Programming/Hooking/),
  [On hooks](https://risk-of-thunder.github.io/R2Wiki/Mod-Creation/C%23-Programming/Hooking/On-Hook/),
  [IL hooks](https://risk-of-thunder.github.io/R2Wiki/Mod-Creation/C%23-Programming/Hooking/IL-Hook/),
  [R2API NetworkingAPI](https://risk-of-thunder.github.io/R2Wiki/Mod-Creation/C%23-Programming/Networking/R2API.NetworkingAPI/),
  [Server- vs client-side mods](https://risk-of-thunder.github.io/R2Wiki/Mod-Creation/C%23-Programming/Networking/Server-side-and-client-side-mods/)
- Challenge list with in-game names: [riskofrain2.wiki.gg/wiki/Challenges](https://riskofrain2.wiki.gg/wiki/Challenges)
- [R2API.Unlockable](https://thunderstore.io/package/RiskofThunder/R2API_Unlockable/) is for
  adding *new* achievements and unlockables, which we probably won't need.
