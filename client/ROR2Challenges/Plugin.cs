using System;
using System.Collections;
using System.IO;
using Path = System.IO.Path;
using BepInEx;
using BepInEx.Configuration;
using RoR2;
using ROR2Challenges.Dev;
using ROR2Challenges.Safety;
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

        private void Awake()
        {
            Instance = this;
            Log.Init(Logger);

            // Safety first: back up every profile before the game has loaded any of them.
            ProfileBackup.BackupFromDisk();
            SteamAchievementGuard.Install();
            ProfileGuard.Init();
            On.RoR2.SaveSystem.LoadUserProfiles += SaveSystem_LoadUserProfiles;

            BindConfig();
            RoR2Application.onLoadFinished += OnLoadFinished;

            Log.Info($"{PluginName} {PluginVersion} loaded. Profile backup {(ProfileBackup.Succeeded ? "succeeded" : "FAILED")}.");
        }

        private void BindConfig()
        {
            _dumpOnStartup = Config.Bind("Dev", "DumpOnStartup", false,
                "Write the game data dump (see the ap_dump console command) once the game has finished loading.");
            _quitAfterDump = Config.Bind("Dev", "QuitAfterDump", false,
                "Quit the game after DumpOnStartup has written the dump.");
            _dumpPath = Config.Bind("Dev", "DumpPath", "",
                "Where the dump is written. Empty means BepInEx/config/ROR2Challenges/dump/game_dump.json.");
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
            waited = 0f;
            while (LocalUserManager.readOnlyLocalUsersList.Count == 0 && waited < timeout)
            {
                waited += Time.unscaledDeltaTime;
                yield return null;
            }
            Log.Message(LocalUserManager.readOnlyLocalUsersList.Count > 0
                ? "QuitAfterDump: a profile signed in; quitting shortly."
                : "QuitAfterDump: no profile signed in after waiting; quitting.");
            yield return new WaitForSecondsRealtime(3f);
            Application.Quit();
        }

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
