using System;
using RoR2;
using ROR2Challenges.Progress;
using ROR2Challenges.Safety;
using UnityEngine.Networking;

namespace ROR2Challenges.Tracking
{
    /// <summary>
    /// First kill of each enemy body (anything not on the player team), wherever it happens; not only
    /// teleporter bosses. The killing blow must come from you or your minions (drones, turrets, ...):
    /// monsters killing each other, and deaths with no killer (falls, hazards), don't count (decided
    /// 2026-10-24). Server side; in single player that is us. Which bodies are checks, and which body
    /// ends a multi-phase fight, comes from the seed (slot data "kill_bodies").
    /// </summary>
    internal static class KillTracker
    {
        internal static event Action<string> BodyKilledFirstTime;

        internal static void Install()
        {
            GlobalEventManager.onCharacterDeathServer += OnCharacterDeath;
        }

        private static void OnCharacterDeath(DamageReport report)
        {
            if (!ProfileGuard.IsActive || !NetworkServer.active || report == null || report.victimTeamIndex == TeamIndex.Player) return;
            var local = LocalUserManager.GetFirstLocalUser()?.cachedMaster;
            if (!local || (report.attackerMaster != local && report.attackerOwnerMaster != local)) return;
            var bodyName = BodyCatalog.GetBodyName(report.victimBodyIndex);
            if (!string.IsNullOrEmpty(bodyName)) Record(bodyName);
        }

        /// <summary>Records a first kill (also used by the ap_dev_kill command).</summary>
        internal static void Record(string bodyName)
        {
            var store = ProgressStore.For(ProfileGuard.ActiveProfile);
            if (!store.KilledBodies.Add(bodyName)) return;
            store.Save();
            Log.Info($"First kill of {bodyName}.");
            BodyKilledFirstTime?.Invoke(bodyName);
        }
    }

    /// <summary>Records every scene entered during a run (exploration goal, visit checks).</summary>
    internal static class VisitTracker
    {
        internal static event Action<string> SceneVisitedFirstTime;

        internal static void Install()
        {
            Stage.onStageStartGlobal += OnStageStart;
        }

        private static void OnStageStart(Stage stage)
        {
            if (!ProfileGuard.IsActive || !Run.instance || !stage || !stage.sceneDef) return;
            Record(stage.sceneDef.cachedName);
        }

        /// <summary>Records a scene visit (also used by the ap_dev_visit command).</summary>
        internal static void Record(string scene)
        {
            var store = ProgressStore.For(ProfileGuard.ActiveProfile);
            if (!store.VisitedScenes.Add(scene)) return;
            store.Save();
            Log.Info($"First visit to {scene}.");
            SceneVisitedFirstTime?.Invoke(scene);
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
