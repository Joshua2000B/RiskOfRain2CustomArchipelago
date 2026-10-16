using System;
using RoR2;
using ROR2Challenges.Progress;
using ROR2Challenges.Safety;
using UnityEngine.Networking;

namespace ROR2Challenges.Tracking
{
    /// <summary>
    /// First kill of each champion body. Server side; in single player that is us. Which bodies end a
    /// boss encounter comes from the seed (slot data "boss_bodies"), so multi-phase fights count once.
    /// </summary>
    internal static class BossKillTracker
    {
        internal static event Action<string> BossKilledFirstTime;

        internal static void Install()
        {
            GlobalEventManager.onCharacterDeathServer += OnCharacterDeath;
        }

        private static void OnCharacterDeath(DamageReport report)
        {
            if (!ProfileGuard.IsActive || !NetworkServer.active || report == null || !report.victimIsChampion) return;
            var bodyName = BodyCatalog.GetBodyName(report.victimBodyIndex);
            if (string.IsNullOrEmpty(bodyName)) return;

            var store = ProgressStore.For(ProfileGuard.ActiveProfile);
            if (!store.BossKills.Add(bodyName)) return;
            store.Save();

            // Only some champion bodies are bosses (phases and copies are not); the connection decides
            // with the seed's boss table and announces real boss checks.
            Log.Info($"First kill of champion body {bodyName}.");
            BossKilledFirstTime?.Invoke(bodyName);
        }
    }

    /// <summary>Records which survivor won with which ending (the "Win as X" checks and the goal).</summary>
    internal static class RunOutcomeTracker
    {
        internal static event Action<string, string> SurvivorWon;

        internal static void Install()
        {
            On.RoR2.Run.BeginGameOver += Run_BeginGameOver;
        }

        private static void Run_BeginGameOver(On.RoR2.Run.orig_BeginGameOver orig, Run self, GameEndingDef gameEndingDef)
        {
            // Read state before orig: the run may tear things down afterwards.
            var alreadyOver = self.isGameOverServer;
            string survivor = null;
            if (ProfileGuard.IsActive && !alreadyOver && gameEndingDef && gameEndingDef.isWin)
                survivor = CurrentSurvivorName();

            orig(self, gameEndingDef);

            if (survivor != null) RecordWin(survivor, gameEndingDef.cachedName);
        }

        internal static void RecordWin(string survivor, string ending)
        {
            if (!ProfileGuard.IsActive) return;
            var store = ProgressStore.For(ProfileGuard.ActiveProfile);
            store.SurvivorWins.Add(new ProgressStore.SurvivorWin { Survivor = survivor, Ending = ending, At = DateTime.UtcNow });
            store.Save();
            Notify.Chat($"Win recorded: <color=#7cff9a>{survivor}</color> via {ending}");
            SurvivorWon?.Invoke(survivor, ending);
        }

        /// <summary>The survivor the local player is playing right now (after any Metamorphosis swaps).</summary>
        private static string CurrentSurvivorName()
        {
            var master = LocalUserManager.GetFirstLocalUser()?.cachedMaster;
            var body = master ? master.GetBody() : null;
            var bodyIndex = body ? body.bodyIndex : (master && master.bodyPrefab ? BodyCatalog.FindBodyIndex(master.bodyPrefab) : BodyIndex.None);
            var survivorIndex = SurvivorCatalog.GetSurvivorIndexFromBodyIndex(bodyIndex);
            var survivor = SurvivorCatalog.GetSurvivorDef(survivorIndex);
            return survivor ? survivor.cachedName : BodyCatalog.GetBodyName(bodyIndex);
        }
    }
}
