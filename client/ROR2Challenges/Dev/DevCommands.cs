using System.Linq;
using RoR2;
using ROR2Challenges.Challenges;
using ROR2Challenges.Progress;
using ROR2Challenges.Safety;
using ROR2Challenges.Unlocks;
using UnityEngine;

namespace ROR2Challenges.Dev
{
    /// <summary>
    /// Console commands for testing without an Archipelago server. All of them only act on the active
    /// Archipelago profile; on any other profile they just report that the mod is inert.
    /// </summary>
    internal static class DevCommands
    {
        private static bool RequireActive()
        {
            if (ProfileGuard.IsActive) return true;
            Debug.Log($"[AP] Inactive: sign in to a profile named \"{ProfileGuard.RequiredProfileName}\" (backup {(ProfileBackup.Succeeded ? "ok" : "FAILED")}).");
            return false;
        }

        [ConCommand(commandName = "ap_status", flags = ConVarFlags.None, helpText = "Archipelago Challenges: show profile and progress status.")]
        private static void CCStatus(ConCommandArgs args)
        {
            if (!RequireActive()) return;
            var profile = ProfileGuard.ActiveProfile;
            var store = ProgressStore.For(profile);
            var environments = store.GatedScenes.Count == 0
                ? "not shuffled"
                : $"{store.UnlockedScenes.Count} of {store.GatedScenes.Count} scenes unlocked (ap_envs lists them)";
            var wins = string.Join(", ", store.SurvivorWins.Select(w => $"{Tracking.DisplayNames.Survivor(w.Survivor)} ({Tracking.DisplayNames.Ending(w.Ending)})"));
            Debug.Log($"[AP] Active profile {profile.name} ({profile.fileName}). Backup: {ProfileBackup.CurrentBackupDir}\n" +
                      $"  archipelago: {Connection.ApConnection.Describe()}; DeathLink {(Connection.DeathLinkBridge.Enabled ? "on" : "off")}; bound to seed {store.BoundSeed ?? "(none)"}, slot {store.BoundSlot ?? "(none)"}\n" +
                      $"  challenges completed: {store.CompletedChallenges.Count}\n" +
                      $"  managed unlocks held: {UnlockGate.ManagedUnlocksOn(profile).Count}\n" +
                      $"  first kills (bodies): {store.KilledBodies.Count}; elite types: {string.Join(", ", store.KilledElites)}\n" +
                      $"  wins: {wins}\n" +
                      $"  goal: {Connection.ApConnection.DescribeGoal()}\n" +
                      $"  scenes visited: {store.VisitedScenes.Count}; exploration still needs: {string.Join(", ", Connection.ApConnection.UnvisitedTargets())}\n" +
                      $"  environments: {environments}\n" +
                      $"  dev-blocked scenes: {string.Join(", ", store.DevBlockedScenes)}");
        }

        [ConCommand(commandName = "ap_stage", flags = ConVarFlags.None, helpText = "Archipelago Challenges: show the stage, its tier, the stage counter and whether it used the drop pod.")]
        private static void CCStage(ConCommandArgs args)
        {
            if (!RequireActive()) return;
            var run = Run.instance;
            if (!run)
            {
                Debug.Log("[AP] No run.");
                return;
            }
            var scene = SceneCatalog.mostRecentSceneDef;
            Debug.Log($"[AP] Stage {(scene ? scene.cachedName : "?")} (tier {Stages.StageTierGate.TierOf(scene)}): {run.stageClearCount} stage(s) cleared, " +
                      $"{Stages.StageCounter.Held} held back (difficulty counts them), loop {run.loopClearCount}; " +
                      $"difficulty coefficient {run.difficultyCoefficient:0.00}; next stage {(run.nextStageScene ? run.nextStageScene.cachedName : "none")}; " +
                      $"drop pod {(Stage.instance && Stage.instance.usePod ? "yes" : "no")}; " +
                      $"teleporter {(TeleporterInteraction.instance ? $"{TeleporterInteraction.instance.name} ({TeleporterInteraction.instance.activationState})" : "none")}.");
        }

        [ConCommand(commandName = "ap_survivors", flags = ConVarFlags.None, helpText = "Archipelago Challenges: list which survivors are unlocked.")]
        private static void CCSurvivors(ConCommandArgs args)
        {
            if (!RequireActive()) return;
            var profile = ProfileGuard.ActiveProfile;
            var store = ProgressStore.For(profile);
            var lines = SurvivorCatalog.orderedSurvivorDefs.Where(s => s && !s.hidden).Select(s =>
            {
                var state = profile.HasSurvivorUnlocked(s.survivorIndex) ? "unlocked" : "locked";
                var note = store.GatedSurvivors.Contains(s.cachedName) ? " (Archipelago item in this seed)" : "";
                return $"  {Language.GetString(s.displayNameToken)} ({s.cachedName}): {state}{note}";
            });
            Debug.Log("[AP] Survivors:\n" + string.Join("\n", lines));
        }

        [ConCommand(commandName = "ap_skills", flags = ConVarFlags.None, helpText = "Archipelago Challenges: list locked and unlocked default skills (default skill lock/shuffle).")]
        private static void CCSkills(ConCommandArgs args)
        {
            if (!RequireActive()) return;
            var lines = Unlocks.SkillGate.Describe().ToList();
            Debug.Log(lines.Count == 0
                ? "[AP] Default skills are not locked in this seed (or you have not connected yet)."
                : "[AP] Default skills (* = equipped):\n" + string.Join("\n", lines));
        }

        [ConCommand(commandName = "ap_traps", flags = ConVarFlags.None, helpText = "Archipelago Challenges: list traps waiting to spring.")]
        private static void CCTraps(ConCommandArgs args)
        {
            if (!RequireActive()) return;
            var lines = Traps.TrapGate.Describe().ToList();
            Debug.Log(lines.Count == 0 ? "[AP] No traps waiting." : "[AP] Traps waiting:\n" + string.Join("\n", lines));
        }

        [ConCommand(commandName = "ap_dev_exitpod", flags = ConVarFlags.None,
            helpText = "Archipelago Challenges (dev): leave the drop pod without pressing a key (for automated tests).")]
        private static void CCExitPod(ConCommandArgs args)
        {
            if (!RequireActive()) return;
            var body = LocalUserManager.GetFirstLocalUser()?.cachedBody;
            if (!body || !body.currentVehicle)
            {
                Debug.Log("[AP] Not in a drop pod.");
                return;
            }
            body.currentVehicle.EjectPassenger(body.gameObject);
            Debug.Log("[AP] Left the drop pod.");
        }

        [ConCommand(commandName = "ap_dev_trap", flags = ConVarFlags.None,
            helpText = "Archipelago Challenges (dev): queue a trap without a server. ap_dev_trap <mountain|combat|pest_control|artifact|order|time_warp|heresy|hex|invalidation|umbra|evolution|lemurian>")]
        private static void CCDevTrap(ConCommandArgs args)
        {
            if (!RequireActive()) return;
            if (args.Count != 1)
            {
                Debug.Log("[AP] Usage: ap_dev_trap <id>");
                return;
            }
            Traps.TrapGate.DevQueue(args.GetArgString(0));
            Debug.Log($"[AP] Queued trap {args.GetArgString(0)}.");
        }

        [ConCommand(commandName = "ap_dev_gift", flags = ConVarFlags.None,
            helpText = "Archipelago Challenges (dev): a filler gift without a server, now (in a run) and in every run's starting gifts. ap_dev_gift <common_items|uncommon_items|legendary_item|boss_item|lunar_item|equipment|elite_aspect|gold|experience|drone> [count], or ap_dev_gift clear")]
        private static void CCDevGift(ConCommandArgs args)
        {
            if (!RequireActive()) return;
            if (args.Count < 1 || args.Count > 2)
            {
                Debug.Log("[AP] Usage: ap_dev_gift <id> [count], or ap_dev_gift clear");
                return;
            }
            var id = args.GetArgString(0);
            if (id == "clear")
            {
                Gifts.GiftGate.DevClear();
                Debug.Log("[AP] Dev gifts cleared (starting gifts from the seed stay).");
                return;
            }
            var count = args.Count == 2 ? args.GetArgInt(1) : 1;
            for (var i = 0; i < count; i++) Gifts.GiftGate.DevGift(id);
            Debug.Log($"[AP] Gift {id} x{count} added; common drones here: " +
                      (Run.instance ? string.Join(", ", Gifts.GiftGate.CommonDrones().Select(d => $"{d.name} ({(d.droneBrokenSpawnCard ? d.droneBrokenSpawnCard.name : "no card")})")) +
                       "; buyable: " + string.Join(", ", Gifts.GiftGate.BuyableDrones().Select(d => d.name)) : "(no run)") +
                      "; elite aspects here: " +
                      (Run.instance ? Gifts.GiftGate.EliteAspects().Count.ToString() : "(no run)"));
        }

        [ConCommand(commandName = "ap_dev_chat", flags = ConVarFlags.None,
            helpText = "Archipelago Challenges (dev): send a line as if typed in the chat box. ap_dev_chat \"<text>\" (\"!hint ...\" for a command)")]
        private static void CCDevChat(ConCommandArgs args)
        {
            if (!RequireActive()) return;
            var text = string.Join(" ", Enumerable.Range(0, args.Count).Select(args.GetArgString));
            if (!Connection.ChatLink.Handle(text) && Run.instance == null && !PreGameController.instance)
                Debug.Log("[AP] (not in a lobby or run: the game's chat would not show it)");
            else if (!text.StartsWith("!")) RoR2.Console.instance.SubmitCmd(NetworkUser.readOnlyLocalPlayersList.FirstOrDefault(), $"say \"{text}\"");
        }

        [ConCommand(commandName = "ap_dev_deathlink", flags = ConVarFlags.None,
            helpText = "Archipelago Challenges (dev): receive a DeathLink without a server. ap_dev_deathlink [source]")]
        private static void CCDevDeathLink(ConCommandArgs args)
        {
            if (!RequireActive()) return;
            Connection.DeathLinkBridge.Receive(args.Count > 0 ? args.GetArgString(0) : "Tester", "a test death");
        }

        [ConCommand(commandName = "ap_log", flags = ConVarFlags.None, helpText = "Archipelago Challenges: open or close the Archipelago log (also F6).")]
        private static void CCLog(ConCommandArgs args)
        {
            if (!RequireActive()) return;
            UI.ApLog.Toggle();
        }

        [ConCommand(commandName = "ap_dev_popup", flags = ConVarFlags.None,
            helpText = "Archipelago Challenges (dev): show an item popup without a server. ap_dev_popup <payload> [name] (e.g. unlock:Characters.Mage, env:goolake, survivor:Huntress)")]
        private static void CCDevPopup(ConCommandArgs args)
        {
            if (!RequireActive()) return;
            if (args.Count < 1)
            {
                Debug.Log("[AP] Usage: ap_dev_popup <payload> [name]");
                return;
            }
            var payload = args.GetArgString(0);
            UI.ApPopups.ItemReceived(args.Count > 1 ? args.GetArgString(1) : payload, payload, "from Tester <color=#a0a0a0>(Dev Location)</color>", true);
        }

        [ConCommand(commandName = "ap_dev_log", flags = ConVarFlags.None,
            helpText = "Archipelago Challenges (dev): add numbered test lines to the Archipelago log. ap_dev_log [count]")]
        private static void CCDevLog(ConCommandArgs args)
        {
            if (!RequireActive()) return;
            var count = args.Count > 0 ? args.GetArgInt(0) : 1;
            for (var i = 1; i <= count; i++)
                Notify.Chat($"Test line {i}: <color=#ee00ee>Bob</color> sent <color=#af99ef>Hookshot</color> to <color=#ee00ee>Tester</color> (<color=#00ff7f>Lake Hylia</color>)");
        }

        [ConCommand(commandName = "ap_tracker", flags = ConVarFlags.None,
            helpText = "Archipelago Challenges: list what you can check right now (the TAB tracker). ap_tracker pin [on|off] keeps the panel open (dev).")]
        private static void CCTracker(ConCommandArgs args)
        {
            if (!RequireActive()) return;
            if (args.Count > 0 && args.GetArgString(0) == "pin")
            {
                UI.TrackerPanel.Pinned = args.Count > 1 ? args.GetArgString(1) == "on" : !UI.TrackerPanel.Pinned;
                Debug.Log($"[AP] Tracker pinned: {UI.TrackerPanel.Pinned}.");
                return;
            }
            Debug.Log("[AP] Tracker:\n" + string.Join("\n", UI.TrackerPanel.Describe()));
        }

        [ConCommand(commandName = "ap_dev_glitch", flags = ConVarFlags.None,
            helpText = "Archipelago Challenges (dev): glitch the goal objectives as in the Solus Wing's last phase, or stop. ap_dev_glitch [on|off]")]
        private static void CCDevGlitch(ConCommandArgs args)
        {
            UI.GoalObjectives.ForceGlitch = args.Count > 0 ? args.GetArgString(0) == "on" : !UI.GoalObjectives.ForceGlitch;
            Debug.Log($"[AP] Goal objectives glitched: {UI.GoalObjectives.ForceGlitch}.");
        }

        [ConCommand(commandName = "ap_dev_teleporter", flags = ConVarFlags.None,
            helpText = "Archipelago Challenges (dev): start the teleporter event as if you had activated it (for automated tests).")]
        private static void CCDevTeleporter(ConCommandArgs args)
        {
            if (!RequireActive()) return;
            var teleporter = TeleporterInteraction.instance;
            var interactor = LocalUserManager.GetFirstLocalUser()?.cachedBody?.GetComponent<Interactor>();
            if (!teleporter || !interactor)
            {
                Debug.Log("[AP] No teleporter or no body.");
                return;
            }
            teleporter.OnInteractionBegin(interactor);
            Debug.Log("[AP] Teleporter activated.");
        }

        [ConCommand(commandName = "ap_dev_interactable", flags = ConVarFlags.None,
            helpText = "Archipelago Challenges (dev): unlock an interactable kind without a server (interactable shuffle). ap_dev_interactable <kind>")]
        private static void CCDevInteractable(ConCommandArgs args)
        {
            if (!RequireActive()) return;
            if (args.Count != 1)
            {
                Debug.Log("[AP] Usage: ap_dev_interactable <kind>");
                return;
            }
            Debug.Log(Interactables.InteractableGate.Unlock(args.GetArgString(0))
                ? $"[AP] Unlocked interactable {args.GetArgString(0)}."
                : $"[AP] {args.GetArgString(0)} was already unlocked (or there is no seed).");
        }

        [ConCommand(commandName = "ap_checks", flags = ConVarFlags.None,
            helpText = "Archipelago Challenges: check counts per survivor (as on the character select screen) and per Lunar Seer in this stage. ap_checks <survivor> lists that survivor's.")]
        private static void CCChecks(ConCommandArgs args)
        {
            if (!RequireActive()) return;
            if (UI.TrackerPanel.Logic == null)
            {
                Debug.Log("[AP] No tracker logic: connect first (seeds from before the tracker have none).");
                return;
            }
            if (args.Count > 0)
            {
                var name = string.Join(" ", Enumerable.Range(0, args.Count).Select(args.GetArgString));
                var survivor = SurvivorCatalog.orderedSurvivorDefs.FirstOrDefault(s => s && (s.cachedName == name
                    || string.Equals(Language.GetString(s.displayNameToken), name, System.StringComparison.OrdinalIgnoreCase)));
                Debug.Log(survivor
                    ? "[AP] " + System.Text.RegularExpressions.Regex.Replace(UI.SurvivorChecksTab.Render(survivor), "<[^>]+>", "")
                    : "[AP] No survivor named " + name);
                return;
            }
            Debug.Log("[AP] Checks per survivor (this run, with the items you have):\n" + string.Join("\n", UI.SurvivorChecksTab.DescribeSurvivors()));
            var seers = UI.SeerLabels.Describe().Where(s => s.scene).ToList();
            if (seers.Count > 0)
                Debug.Log("[AP] Lunar Seers:\n" + string.Join("\n", seers.Select(s =>
                    $"  {Language.GetString(s.scene.nameToken)} ({s.scene.cachedName}, {Stages.StageCounter.ClearsOnArrival(s.scene)} cleared on arrival): " +
                    $"{s.keys?.Count ?? 0}: {string.Join(", ", (s.keys ?? new System.Collections.Generic.List<string>()).Select(UI.TrackerPanel.Name))}\n" +
                    $"    {UI.SeerLabels.DescribeLabel(s.seer)}")));
        }

        [ConCommand(commandName = "ap_dev_seerview", flags = ConVarFlags.None,
            helpText = "Archipelago Challenges (dev): move your survivor in front of a Lunar Seer, so the camera sees its label (screenshots in unattended tests). ap_dev_seerview [n]")]
        private static void CCDevSeerView(ConCommandArgs args)
        {
            if (!RequireActive()) return;
            var body = Challenges.CustomChallenges.LocalMaster ? Challenges.CustomChallenges.LocalMaster.GetBody() : null;
            var rig = CameraRigController.readOnlyInstancesList.FirstOrDefault(r => r && r.sceneCam);
            var seers = Object.FindObjectsOfType<SeerStationController>().Where(s => s && s.isActiveAndEnabled).ToList();
            var n = args.Count > 0 ? args.GetArgInt(0) : 0;
            if (!body || !rig || n >= seers.Count)
            {
                Debug.Log($"[AP] ap_dev_seerview: body {(bool)body}, camera {(bool)rig}, {seers.Count} seer(s).");
                return;
            }
            // A spot 11 m out with a clear view of the seer's top, then the camera turned to it.
            var seer = seers[n].transform.position;
            var look = seer + Vector3.up * 5f;
            var target = seer + Vector3.up * 1f;
            for (var i = 0; i < 16; i++)
            {
                var direction = Quaternion.Euler(0f, i * 22.5f, 0f) * Vector3.forward;
                var candidate = seer + direction * 11f + Vector3.up * 1.5f;
                if (Physics.Linecast(look, candidate + Vector3.up * 1.5f, LayerIndex.world.mask)) continue;
                if (!Physics.Raycast(candidate, Vector3.down, 4f, LayerIndex.world.mask)) continue; // needs ground
                target = candidate;
                break;
            }
            TeleportHelper.TeleportBody(body, target, false);
            var contextField = typeof(CameraRigController).GetField("cameraModeContext",
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            if (contextField != null && rig.cameraMode != null)
            {
                var context = (RoR2.CameraModes.CameraModeBase.CameraModeContext)contextField.GetValue(rig);
                var state = rig.currentCameraState;
                state.rotation = Quaternion.LookRotation(look - (target + Vector3.up * 1.5f));
                rig.cameraMode.MatchState(in context, in state);
            }
            Debug.Log($"[AP] Moved to {target} in front of seer {n} of {seers.Count}.");
        }

        [ConCommand(commandName = "ap_dev_ui", flags = ConVarFlags.None,
            helpText = "Archipelago Challenges (dev): write the character select hierarchy to BepInEx/config/ROR2Challenges/screenshots/ui.txt; ap_dev_ui tab opens the Archipelago tab; pick <survivor> selects a survivor; colors lists the survivor-colored parts; settings opens the settings menu (title screen) and locks lists its locked settings.")]
        private static void CCDevUi(ConCommandArgs args)
        {
            if (args.Count > 0 && args.GetArgString(0) == "tab")
            {
                Debug.Log($"[AP] Archipelago tab opened: {UI.SurvivorChecksTab.DevShowTab()}");
                return;
            }
            switch (args.Count > 0 ? args.GetArgString(0) : "")
            {
                case "pick":
                    Debug.Log($"[AP] {UI.SurvivorChecksTab.DevPick(args.GetArgString(1))}");
                    return;
                case "colors":
                    Debug.Log($"[AP] {UI.SurvivorChecksTab.DescribeColors()}");
                    return;
                case "settings":
                    var menu = RoR2.UI.MainMenu.MainMenuController.instance;
                    if (menu) menu.SetDesiredMenuScreen(menu.settingsMenuScreen);
                    if (menu && args.Count > 1)
                        menu.settingsMenuScreen.GetComponentInChildren<RoR2.UI.HGHeaderNavigationController>(true)?.ChooseHeader(args.GetArgString(1));
                    Debug.Log($"[AP] Settings menu: {(menu ? string.Join(", ", menu.settingsMenuScreen.GetComponentsInChildren<RoR2.UI.HGHeaderNavigationController>(true).SelectMany(n => n.headers).Select(h => h.headerName)) : "not on the title screen")}");
                    return;
                case "locks":
                    Debug.Log("[AP] Settings that ask for an unlock:\n" + string.Join("\n", UI.SurvivorSettings.Describe()));
                    return;
            }
            var dir = System.IO.Path.Combine(BepInEx.Paths.ConfigPath, "ROR2Challenges", "screenshots");
            System.IO.Directory.CreateDirectory(dir);
            var path = System.IO.Path.Combine(dir, "ui.txt");
            var lines = UI.SurvivorChecksTab.DumpHierarchy(args.Count > 0 ? args.GetArgInt(0) : 12).ToList();
            System.IO.File.WriteAllLines(path, lines);
            Debug.Log($"[AP] {lines.Count} lines written to {path}");
        }

        [ConCommand(commandName = "ap_dev_screenshot", flags = ConVarFlags.None,
            helpText = "Archipelago Challenges (dev): save a screenshot to BepInEx/config/ROR2Challenges/screenshots (for automated tests).")]
        private static void CCDevScreenshot(ConCommandArgs args)
        {
            var dir = System.IO.Path.Combine(BepInEx.Paths.ConfigPath, "ROR2Challenges", "screenshots");
            System.IO.Directory.CreateDirectory(dir);
            var path = System.IO.Path.Combine(dir, $"shot-{System.DateTime.Now:HHmmss}.png");
            ScreenCapture.CaptureScreenshot(path);
            Debug.Log($"[AP] Screenshot: {path}");
        }

        [ConCommand(commandName = "ap_music", flags = ConVarFlags.None, helpText = "Archipelago Challenges: list the randomized music (music randomization).")]
        private static void CCMusic(ConCommandArgs args)
        {
            if (!RequireActive()) return;
            var lines = Music.MusicShuffle.Describe().ToList();
            Debug.Log(lines.Count == 0
                ? "[AP] Music isn't randomized in this seed (or you have not connected yet)."
                : "[AP] Music (slot: original -> song):\n" + string.Join("\n", lines));
        }

        [ConCommand(commandName = "ap_interactables", flags = ConVarFlags.None, helpText = "Archipelago Challenges: list unlocked, locked and used interactables (interactable shuffle).")]
        private static void CCInteractables(ConCommandArgs args)
        {
            if (!RequireActive()) return;
            var (unlocked, locked, used) = Interactables.InteractableGate.Describe();
            if (unlocked.Count + locked.Count == 0)
            {
                Debug.Log("[AP] Interactables are not shuffled in this seed (or you have not connected yet).");
                return;
            }
            Debug.Log($"[AP] Interactables unlocked ({unlocked.Count}): {string.Join(", ", unlocked)}\n" +
                      $"  locked ({locked.Count}): {string.Join(", ", locked)}\n" +
                      $"  used ({used.Count}): {string.Join(", ", used)}\n" +
                      $"  seen but not shuffled: {string.Join(", ", Interactables.InteractableGate.SeenUnknownTokens)}\n" +
                      $"  in this stage: {string.Join(", ", Interactables.InteractableGate.SceneCensus())}");
        }

        [ConCommand(commandName = "ap_envs", flags = ConVarFlags.None, helpText = "Archipelago Challenges: list unlocked and locked environments.")]
        private static void CCEnvs(ConCommandArgs args)
        {
            if (!RequireActive()) return;
            var store = ProgressStore.For(ProfileGuard.ActiveProfile);
            if (store.GatedScenes.Count == 0)
            {
                Debug.Log("[AP] Environments are not shuffled in this seed (or you have not connected yet).");
                return;
            }
            string Describe(string scene)
            {
                var def = SceneCatalog.FindSceneDef(scene);
                return def ? $"{Language.GetString(def.nameToken)} ({scene}, stage {def.stageOrder})" : scene;
            }
            var unlocked = store.GatedScenes.Where(store.UnlockedScenes.Contains).OrderBy(s => s).Select(Describe);
            var locked = store.GatedScenes.Where(s => !store.UnlockedScenes.Contains(s)).OrderBy(s => s).Select(Describe);
            Debug.Log("[AP] Unlocked environments:\n  " + string.Join("\n  ", unlocked) +
                      "\n[AP] Locked:\n  " + string.Join("\n  ", locked));
        }

        [ConCommand(commandName = "ap_challenges", flags = ConVarFlags.None, helpText = "Archipelago Challenges: list completed challenges.")]
        private static void CCChallenges(ConCommandArgs args)
        {
            if (!RequireActive()) return;
            var lines = ProgressStore.For(ProfileGuard.ActiveProfile).CompletedChallenges
                .OrderBy(id => id)
                .Select(id => $"  {id}: {Language.GetString(AchievementManager.GetAchievementDef(id)?.nameToken ?? id)}");
            Debug.Log("[AP] Completed challenges:\n" + string.Join("\n", lines));
            var custom = Challenges.CustomChallenges.Describe().Select(line => "  " + line).ToList();
            if (custom.Count > 0) Debug.Log("[AP] Custom challenges:\n" + string.Join("\n", custom));
        }

        [ConCommand(commandName = "ap_unlocks", flags = ConVarFlags.None, helpText = "Archipelago Challenges: list Archipelago-managed unlocks on the profile.")]
        private static void CCUnlocks(ConCommandArgs args)
        {
            if (!RequireActive()) return;
            var lines = UnlockGate.ManagedUnlocksOn(ProfileGuard.ActiveProfile)
                .Select(d => $"  {d.cachedName}: {Language.GetString(d.nameToken)}");
            Debug.Log("[AP] Managed unlocks held:\n" + string.Join("\n", lines));
        }

        [ConCommand(commandName = "ap_grant", flags = ConVarFlags.None,
            helpText = "Archipelago Challenges (dev): simulate receiving unlock items, e.g. ap_grant Characters.Mage Skills.Huntress.Snipe")]
        private static void CCGrant(ConCommandArgs args)
        {
            if (!RequireActive()) return;
            for (var i = 0; i < args.Count; i++)
            {
                var name = args.GetArgString(i);
                if (!UnlockableCatalog.GetUnlockableDef(name))
                    Debug.Log($"[AP] Unknown unlockable \"{name}\" (names are case-sensitive; see data/dump/game_dump.json).");
                else if (!UnlockGate.IsManaged(UnlockableCatalog.GetUnlockableDef(name)))
                    Debug.Log($"[AP] \"{name}\" is not a challenge reward, so it is not an Archipelago item; not granted.");
                else
                    UnlockGate.Grant(name);
            }
        }

        [ConCommand(commandName = "ap_dev_reset", flags = ConVarFlags.None,
            helpText = "Archipelago Challenges (dev): wipe this profile's AP progress and revoke all Archipelago-managed unlocks. Requires: ap_dev_reset confirm")]
        private static void CCReset(ConCommandArgs args)
        {
            if (!RequireActive()) return;
            if (args.Count != 1 || args.GetArgString(0) != "confirm")
            {
                Debug.Log("[AP] This wipes Archipelago progress on the active Archipelago profile. Run: ap_dev_reset confirm");
                return;
            }
            var profile = ProfileGuard.ActiveProfile;
            var revoked = UnlockGate.ManagedUnlocksOn(profile);
            foreach (var def in revoked) profile.RevokeUnlockable(def);
            Connection.ApConnection.Disconnect("profile reset");
            ProgressStore.For(profile).Clear();
            var networkUser = LocalUserManager.GetFirstLocalUser()?.currentNetworkUser;
            if (networkUser) networkUser.SendServerUnlockables();
            Debug.Log($"[AP] Reset: revoked {revoked.Count} unlock(s) and cleared progress. Restart the game so challenge trackers are rebuilt.");
        }

        [ConCommand(commandName = "ap_dev_complete", flags = ConVarFlags.None,
            helpText = "Archipelago Challenges (dev): mark challenges complete as if they were earned, e.g. ap_dev_complete KillEliteMonster custom:CommandoStandardIssue")]
        private static void CCComplete(ConCommandArgs args)
        {
            if (!RequireActive()) return;
            for (var i = 0; i < args.Count; i++)
            {
                var id = args.GetArgString(i);
                if (id.StartsWith("custom:"))
                {
                    if (!Challenges.CustomChallenges.DevComplete(id))
                        Debug.Log($"[AP] Unknown or already completed custom challenge \"{id}\" (ap_challenges lists them).");
                }
                else if (AchievementManager.GetAchievementDef(id) == null)
                    Debug.Log($"[AP] Unknown challenge \"{id}\" (use the identifier, e.g. KillEliteMonster).");
                else
                    ProfileGuard.ActiveProfile.AddAchievement(id, false);
            }
        }

        [ConCommand(commandName = "ap_dev_win", flags = ConVarFlags.None,
            helpText = "Archipelago Challenges (dev): record a win without playing, e.g. ap_dev_win Commando Huntress:ObliterationEnding (default ending MainEnding)")]
        private static void CCWin(ConCommandArgs args)
        {
            if (!RequireActive()) return;
            for (var i = 0; i < args.Count; i++)
            {
                var parts = args.GetArgString(i).Split(':');
                Tracking.RunOutcomeTracker.RecordWin(parts[0], parts.Length > 1 ? parts[1] : "MainEnding");
            }
        }

        [ConCommand(commandName = "ap_dev_kill", flags = ConVarFlags.None,
            helpText = "Archipelago Challenges (dev): record first kills by body name without playing, e.g. ap_dev_kill BrotherHurtBody")]
        private static void CCKill(ConCommandArgs args)
        {
            if (!RequireActive()) return;
            for (var i = 0; i < args.Count; i++)
                Tracking.KillTracker.Record(args.GetArgString(i));
        }

        [ConCommand(commandName = "ap_dev_elite", flags = ConVarFlags.None,
            helpText = "Archipelago Challenges (dev): record first elite kills by the seed's elite id without playing, e.g. ap_dev_elite Fire Lunar")]
        private static void CCElite(ConCommandArgs args)
        {
            if (!RequireActive()) return;
            for (var i = 0; i < args.Count; i++)
                Tracking.KillTracker.RecordElite(args.GetArgString(i));
        }

        [ConCommand(commandName = "ap_dev_visit", flags = ConVarFlags.None,
            helpText = "Archipelago Challenges (dev): record scene visits without playing, e.g. ap_dev_visit golemplains moon2")]
        private static void CCVisit(ConCommandArgs args)
        {
            if (!RequireActive()) return;
            for (var i = 0; i < args.Count; i++)
                Tracking.VisitTracker.Record(args.GetArgString(i));
        }

        [ConCommand(commandName = "ap_dev_newt", flags = ConVarFlags.None,
            helpText = "Archipelago Challenges (dev): list this stage's Newt Altars with their price, or use the first one. ap_dev_newt [use]")]
        private static void CCDevNewt(ConCommandArgs args)
        {
            if (!RequireActive()) return;
            foreach (var statue in Object.FindObjectsOfType<PortalStatueBehavior>())
            {
                var purchase = statue.GetComponent<PurchaseInteraction>();
                Debug.Log($"{statue.name} ({statue.portalType}): {purchase.costType} {purchase.cost}, available {purchase.available}, at {statue.transform.position}");
                if (args.Count == 0 || args.GetArgString(0) != "use" || statue.portalType != PortalStatueBehavior.PortalType.Shop) continue;
                var body = LocalUserManager.GetFirstLocalUser()?.cachedBody;
                if (!body) return;
                Debug.Log($"Interactability: {purchase.GetInteractability(body.GetComponent<Interactor>())}, text \"{purchase.GetContextString(body.GetComponent<Interactor>())}\"");
                body.GetComponent<Interactor>().AttemptInteraction(statue.gameObject);
                return;
            }
        }

        [ConCommand(commandName = "ap_dev_code", flags = ConVarFlags.None,
            helpText = "Archipelago Challenges (dev): the seed's artifact codes and this stage's tablets; ap_dev_code see <key> notes a code, ap_dev_code enter <key> enters it (at this stage's generator, if there is one).")]
        private static void CCDevCode(ConCommandArgs args)
        {
            if (!RequireActive()) return;
            if (args.Count == 2 && args.GetArgString(0) == "see")
            {
                ArtifactCodes.DevSee(args.GetArgString(1));
            }
            else if (args.Count == 2 && args.GetArgString(0) == "enter"
                     && ProgressStore.For(ProfileGuard.ActiveProfile).ArtifactCodes.TryGetValue(args.GetArgString(1), out var spec))
            {
                var dialer = Object.FindObjectOfType<PortalDialerController>();
                Debug.Log(dialer
                    ? $"[AP] The generator answers {dialer.PerformActionServer(ArtifactCodes.Sequence(spec.Code))} (false: no portal)."
                    : $"[AP] No generator here; recorded: {ArtifactCodes.Enter(args.GetArgString(1))}.");
            }
            Debug.Log("[AP] Artifact codes:\n" + string.Join("\n", ArtifactCodes.Describe()));
        }

        [ConCommand(commandName = "ap_dev_shop", flags = ConVarFlags.None,
            helpText = "Archipelago Challenges (dev): the Newt Shop's stands, what they sell and which are on this stage; ap_dev_shop buy <n> buys from the nth stand here (you pay its price). "
                + "To suggest places for stands: ap_dev_shop mark marks where you stand, facing where you look; unmark [n] removes the last or nth spot here; marks shows this stage's spots again and lists all of them.")]
        private static void CCDevShop(ConCommandArgs args)
        {
            if (!RequireActive()) return;
            switch (args.Count > 0 ? args.GetArgString(0) : "")
            {
                case "":
                    break;
                case "buy" when args.Count == 2:
                    Debug.Log($"[AP] Buying: {Interactables.NewtShop.DevBuy(args.GetArgInt(1))}.");
                    break;
                case "mark":
                    Tell(Interactables.ShopSpots.Mark());
                    return;
                case "unmark":
                    Tell(Interactables.ShopSpots.Unmark(args.Count > 1 ? args.GetArgInt(1) : (int?)null));
                    return;
                case "marks":
                    Debug.Log($"[AP] Shop spots, in {Interactables.ShopSpots.FilePath}:\n" + string.Join("\n", Interactables.ShopSpots.ShowHere()));
                    return;
                default:
                    Debug.Log("[AP] Use ap_dev_shop with nothing, buy <n>, mark, unmark [n] or marks.");
                    return;
            }
            Debug.Log("[AP] Newt Shop:\n" + string.Join("\n", Interactables.NewtShop.Status()));
        }

        private static void Tell(string message)
        {
            Debug.Log($"[AP] {message}");
            Notify.Chat(message);
        }

        [ConCommand(commandName = "ap_dev_monsters", flags = ConVarFlags.None,
            helpText = "Archipelago Challenges (dev): the bosses and monsters that can spawn on this stage, and whose they are with the monster shuffle.")]
        private static void CCDevMonsters(ConCommandArgs args)
        {
            if (!RequireActive()) return;
            Debug.Log("[AP] Monsters:\n" + string.Join("\n", Stages.MonsterShuffle.Describe()));
        }

        [ConCommand(commandName = "ap_dev_stage_complete", flags = ConVarFlags.None,
            helpText = "Archipelago Challenges (dev): record completed teleporter events by scene without playing, e.g. ap_dev_stage_complete golemplains")]
        private static void CCStageComplete(ConCommandArgs args)
        {
            if (!RequireActive()) return;
            for (var i = 0; i < args.Count; i++)
                Tracking.StageCompleteTracker.Record(args.GetArgString(i));
        }

        [ConCommand(commandName = "ap_dev_seers", flags = ConVarFlags.None,
            helpText = "Archipelago Challenges (dev): spawn the teleporter seers now (next_stage_choice: teleporter_seers).")]
        private static void CCSeers(ConCommandArgs args)
        {
            if (!RequireActive()) return;
            Stages.NextStageChoice.DevSpawnTeleporterSeers();
        }

        [ConCommand(commandName = "ap_dev_block", flags = ConVarFlags.None,
            helpText = "Archipelago Challenges (dev): block environments by scene name, e.g. ap_dev_block golemplains blackbeach")]
        private static void CCBlock(ConCommandArgs args) => EditBlocklist(args, block: true);

        [ConCommand(commandName = "ap_dev_unblock", flags = ConVarFlags.None,
            helpText = "Archipelago Challenges (dev): unblock environments by scene name, or 'all'.")]
        private static void CCUnblock(ConCommandArgs args) => EditBlocklist(args, block: false);

        private static void EditBlocklist(ConCommandArgs args, bool block)
        {
            if (!RequireActive()) return;
            var store = ProgressStore.For(ProfileGuard.ActiveProfile);
            for (var i = 0; i < args.Count; i++)
            {
                var name = args.GetArgString(i);
                if (!block && name == "all")
                {
                    store.DevBlockedScenes.Clear();
                    continue;
                }
                if (!SceneCatalog.FindSceneDef(name))
                {
                    Debug.Log($"[AP] Unknown scene \"{name}\".");
                    continue;
                }
                if (block) store.DevBlockedScenes.Add(name);
                else store.DevBlockedScenes.Remove(name);
            }
            store.Save();
            Debug.Log($"[AP] Dev-blocked scenes: {string.Join(", ", store.DevBlockedScenes)}");
        }
    }
}
