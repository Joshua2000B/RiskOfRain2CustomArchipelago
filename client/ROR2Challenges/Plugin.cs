using System;
using System.Collections;
using System.IO;
using Path = System.IO.Path;
using BepInEx;
using BepInEx.Configuration;
using RoR2;
using ROR2Challenges.Challenges;
using ROR2Challenges.Connection;
using ROR2Challenges.Dev;
using ROR2Challenges.Progress;
using ROR2Challenges.Safety;
using ROR2Challenges.Stages;
using ROR2Challenges.Tracking;
using ROR2Challenges.Unlocks;
using UnityEngine;

// Lets the game's console find our [ConCommand] methods.
[assembly: HG.Reflection.SearchableAttribute.OptIn]

namespace ROR2Challenges
{
    [BepInPlugin(PluginGUID, PluginName, PluginVersion)]
    // Kindasneaki's Archipelago mod hooks the same stage-selection and game-over code.
    [BepInIncompatibility("com.Ijwu.Archipelago")]
    public class ROR2ChallengesPlugin : BaseUnityPlugin
    {
        public const string PluginGUID = "com.ror2challenges.archipelago";
        public const string PluginName = "Archipelago Challenges";
        public const string PluginVersion = "0.1.0";

        internal static ROR2ChallengesPlugin Instance { get; private set; }

        private ConfigEntry<bool> _dumpOnStartup;
        private ConfigEntry<bool> _quitAfterDump;
        private ConfigEntry<string> _dumpPath;
        private static ConfigEntry<string> _commandsOnSignIn;
        private ConfigEntry<bool> _allowNonBlankProfile;

        private static ROR2ChallengesPlugin _instance;

        private void Awake()
        {
            _instance = this;
            Instance = this;
            Log.Init(Logger);

            // Safety first: back up every profile before the game has loaded any of them.
            ProfileBackup.BackupFromDisk();
            SteamAchievementGuard.Install();
            ProfileGuard.Init();
            On.RoR2.SaveSystem.LoadUserProfiles += SaveSystem_LoadUserProfiles;

            // Gameplay hooks. Each one checks ProfileGuard itself and passes through on other profiles.
            ChallengeInterceptor.Install();
            ArtifactTrials.Install();
            ChallengeObjects.Install();
            UnlockGate.Install();
            SurvivorGate.Install();
            SkillGate.Install();
            Music.MusicShuffle.Install();
            Traps.TrapGate.Install();
            Gifts.GiftGate.Install();
            DifficultyGate.Install();
            CustomChallenges.Install();
            SkillTrackers.Install();
            Interactables.InteractableGate.Install();
            Interactables.NewtAltars.Install();
            Interactables.NewtShop.Install();
            Challenges.ArtifactCodes.Install();
            LocalSurvivor.Install();
            KillTracker.Install();
            VisitTracker.Install();
            StageCompleteTracker.Install();
            RunOutcomeTracker.Install();
            EnvironmentGate.Install();
            ReincarnationGate.Install();
            ItemPoolGate.Install();
            StageTierGate.Install();
            MonsterShuffle.Install();
            StageCounter.Install();
            NextStageChoice.Install();
            ExpansionCheck.Install();
            ApConnection.Install();
            ChatLink.Install();
            UI.ApLog.Install();
            UI.ApPopups.Install();
            UI.GoalObjectives.Install();
            UI.TrackerPanel.Install();
            UI.SurvivorChecksTab.Install();
            UI.SeerLabels.Install();
            UI.SurvivorSettings.Install();
            UI.ConnectPanel.Install();
            DeathLinkBridge.Install();
            ApConnection.AllowNonBlankProfile = () => _allowNonBlankProfile.Value;
            ProfileGuard.Activated += OnArchipelagoProfileActivated;

            BindConfig();
            RoR2Application.onLoadFinished += OnLoadFinished;

            Log.Info($"{PluginName} {PluginVersion} loaded. Profile backup {(ProfileBackup.Succeeded ? "succeeded" : "FAILED")}.");
        }

        private static void OnArchipelagoProfileActivated(UserProfile profile)
        {
            var store = ProgressStore.For(profile);
            var managed = UnlockGate.ManagedUnlocksOn(profile);
            Log.Message($"Progress: {store.CompletedChallenges.Count} challenge(s) completed, {store.KilledBodies.Count} enemy type(s) killed, " +
                        $"{store.SurvivorWins.Count} win(s). Archipelago-managed unlocks on profile: {managed.Count}" +
                        (managed.Count > 0 ? $" ({string.Join(", ", managed.ConvertAll(d => d.cachedName))})" : ""));

            if (!string.IsNullOrWhiteSpace(_commandsOnSignIn.Value) && RoR2.Console.instance)
                _instance.StartCoroutine(RunSignInCommands(_commandsOnSignIn.Value));
        }

        /// <summary>Dev: runs the CommandsOnSignIn list; "wait N" pauses N seconds (e.g. after "host 0").</summary>
        private static IEnumerator RunSignInCommands(string commands)
        {
            foreach (var raw in commands.Split(';'))
            {
                var command = raw.Trim();
                if (command.Length == 0) continue;
                Log.Info($"CommandsOnSignIn: {command}");
                if (command.StartsWith("wait ") && float.TryParse(command.Substring(5), System.Globalization.NumberStyles.Float,
                        System.Globalization.CultureInfo.InvariantCulture, out var seconds))
                {
                    yield return new WaitForSecondsRealtime(seconds);
                    continue;
                }
                if (RoR2.Console.instance) RoR2.Console.instance.SubmitCmd((NetworkUser)null, command);
            }
        }

        private void Update() => MainThread.Drain();

        private void BindConfig()
        {
            _dumpOnStartup = Config.Bind("Dev", "DumpOnStartup", false,
                "Write the game data dump (see the ap_dump console command) once the game has finished loading.");
            _quitAfterDump = Config.Bind("Dev", "QuitAfterDump", false,
                "Quit the game after DumpOnStartup has written the dump.");
            _allowNonBlankProfile = Config.Bind("Dev", "AllowNonBlankProfile", false,
                "Allow binding an Archipelago seed to a profile that already has gameplay stats. For testing only.");
            _commandsOnSignIn = Config.Bind("Dev", "CommandsOnSignIn", "",
                "Console commands (separated by ';') to run once the Archipelago profile is active. For automated testing.");
            _dumpPath = Config.Bind("Dev", "DumpPath", "",
                "Where the dump is written. Empty means BepInEx/config/ROR2Challenges/dump/game_dump.json.");
            UI.ApLog.BindConfig(Config);
            Notify.BindConfig(Config);
            ServerMessages.BindConfig(Config);
            ChatLink.BindConfig(Config);
        }

        private static void SaveSystem_LoadUserProfiles(On.RoR2.SaveSystem.orig_LoadUserProfiles orig, SaveSystem self)
        {
            orig(self);
            ProfileBackup.VerifyLoadedProfiles(self);
        }

        private void OnLoadFinished()
        {
            if (_dumpOnStartup.Value)
                StartCoroutine(DevDumpOnStartup());
        }

        /// <summary>
        /// Dev automation: wait until the game's catalogs are populated (they finish after onLoadFinished),
        /// write the dump, and optionally quit once a profile has signed in.
        /// </summary>
        private IEnumerator DevDumpOnStartup()
        {
            const float timeout = 120f;
            var waited = 0f;
            while (!GameDataDump.CatalogsReady() && waited < timeout)
            {
                waited += Time.unscaledDeltaTime;
                yield return null;
            }
            if (!GameDataDump.CatalogsReady())
                Log.Warning("Game catalogs still look empty; dumping anyway.");

            try
            {
                var (path, problems) = WriteDump();
                Log.Message($"Game data dump written to {path} ({problems} problem(s)).");
            }
            catch (Exception e)
            {
                Log.Error($"Game data dump failed: {e}");
            }

            if (!_quitAfterDump.Value) yield break;

            // Quitting too early makes the game save an incomplete settings file (config.cfg): it writes
            // only the settings that are registered at that moment. Wait for the main menu and for the
            // audio/video settings to exist, then give it extra time.
            waited = 0f;
            while (!SafeToQuit() && waited < timeout)
            {
                waited += Time.unscaledDeltaTime;
                yield return null;
            }
            if (!SafeToQuit())
            {
                Log.Warning("QuitAfterDump: the game never reached a state where quitting is safe for its settings file; not quitting.");
                yield break;
            }
            Log.Message("QuitAfterDump: main menu is up and settings are loaded; quitting in 15 seconds.");
            yield return new WaitForSecondsRealtime(15f);
            Application.Quit();
        }

        private static bool SafeToQuit() =>
            RoR2.UI.MainMenu.MainMenuController.instance
            && LocalUserManager.readOnlyLocalUsersList.Count > 0
            && RoR2.Console.instance
            && RoR2.Console.instance.FindConVar("volume_master") != null
            && RoR2.Console.instance.FindConVar("resolution") != null;

        internal (string path, int problems) WriteDump()
        {
            var path = string.IsNullOrWhiteSpace(_dumpPath.Value)
                ? Path.Combine(Paths.ConfigPath, "ROR2Challenges", "dump", "game_dump.json")
                : _dumpPath.Value;
            return (path, GameDataDump.Write(path));
        }

        [ConCommand(commandName = "ap_dump", flags = ConVarFlags.None,
            helpText = "Archipelago Challenges (dev): export game catalogs to JSON for the data pipeline.")]
        private static void CCDump(ConCommandArgs args)
        {
            try
            {
                var (path, problems) = Instance.WriteDump();
                Debug.Log($"Game data dump written to {path} ({problems} problem(s)).");
            }
            catch (Exception e)
            {
                Debug.LogError($"Game data dump failed: {e}");
            }
        }
    }
}
