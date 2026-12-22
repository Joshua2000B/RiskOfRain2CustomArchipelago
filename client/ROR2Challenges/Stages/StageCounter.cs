using System;
using MonoMod.RuntimeDetour;
using RoR2;
using ROR2Challenges.Safety;
using UnityEngine.Networking;

namespace ROR2Challenges.Stages
{
    /// <summary>
    /// The stage counter only goes up along the normal path, so it matches what logic expects: a tier-N
    /// environment is reached with N-1 stages cleared, plus 5 per loop.
    ///
    /// When the run loops back early (the next tier has nothing unlocked, so EnvironmentGate falls back to
    /// a stage-1 environment), the counter holds. It never goes down, so it stops at (highest tier reached
    /// - 1) until the run can really loop (leaving a tier-5 stage). The rule: a stage clear counts only if
    /// the stage you land on is far enough along for it (count after clearing &lt;= loop start + its tier - 1).
    /// Going into a hidden realm, the stage you land on is the one after the realm (Run.nextStageScene);
    /// the game only counts leaving normal stages, so leaving a realm such as the Bazaar never counts.
    ///
    /// Difficulty still grows with every stage cleared: the held-back stages are added back for the
    /// difficulty calculation (server side).
    ///
    /// The game drops you in by pod while no stage has been cleared, so with the counter held at 0 every
    /// loop-back to a stage 1 would use it. The pod is kept for the run's first stage only.
    /// </summary>
    internal static class StageCounter
    {
        /// <summary>Stage count when the current loop began (0 in the first loop).</summary>
        private static int _loopStart;

        /// <summary>Stage clears held back this run; difficulty still counts them.</summary>
        private static int _held;

        private static bool _blockNext;

        /// <summary>Stages started this run (any machine; hidden realms count too).</summary>
        private static int _stagesStarted;

        private static Hook _podHook;

        internal static int Held => _held;

        internal static void Install()
        {
            Run.onRunStartGlobal += run =>
            {
                _loopStart = 0;
                _held = 0;
                _blockNext = false;
                _stagesStarted = 0;
                run.modifyAdvanceStage += ModifyAdvanceStage;
            };
            On.RoR2.Run.AdvanceStage += Run_AdvanceStage;
            On.RoR2.Run.RecalculateDifficultyCoefficentInternal += Run_RecalculateDifficultyCoefficentInternal;
            // Stage.usePod reads spawnWithPod when the Stage is created, before it starts.
            Stage.onStageStartGlobal += _ => _stagesStarted++;
            // MMHOOK has no property hooks. Kept alive by the static field.
            _podHook = new Hook(typeof(Run).GetProperty(nameof(Run.spawnWithPod)).GetGetMethod(),
                new Func<Func<Run, bool>, Run, bool>(Run_get_spawnWithPod));
        }

        private static bool Run_get_spawnWithPod(Func<Run, bool> orig, Run self)
        {
            return orig(self) && (_stagesStarted == 0 || !ProfileGuard.IsActive);
        }

        private static void Run_AdvanceStage(On.RoR2.Run.orig_AdvanceStage orig, Run self, SceneDef nextScene)
        {
            var current = SceneCatalog.GetSceneDefForCurrentScene();
            _blockNext = ProfileGuard.IsActive && NetworkServer.active && ShouldHold(self, current, nextScene);
            try
            {
                orig(self, nextScene);
            }
            finally
            {
                _blockNext = false;
            }
            // A loop begins when a tier-5 stage is left (Run.ShouldBeginLoop).
            if (ProfileGuard.IsActive && current && current.stageOrder == 5) _loopStart = self.stageClearCount;
        }

        private static void ModifyAdvanceStage(ref Run.ModifyAdvanceStageArgs args)
        {
            if (_blockNext) args.blockStageCounterAdvancement = true;
        }

        private static bool ShouldHold(Run run, SceneDef current, SceneDef nextScene)
        {
            // Only clears the game would count: a normal stage being left.
            if (!Stage.instance || !current || current.preventStageAdvanceCounter) return false;
            if (current.sceneType != SceneType.Stage && current.sceneType != SceneType.UntimedStage) return false;
            if (current.stageOrder == 5) return false; // a real loop
            var landing = IsPathStage(nextScene) ? nextScene : run.nextStageScene;
            if (!IsPathStage(landing)) return false; // nothing to compare with (final stages)
            var tier = StageTierGate.TierOf(landing);
            var allowed = _loopStart + tier - 1;
            if (run.stageClearCount + 1 <= allowed) return false;
            _held++;
            Log.Info($"Stage counter held at {run.stageClearCount}: {landing.cachedName} is on tier {tier} " +
                     $"(at most {allowed} stage(s) cleared there); {_held} stage(s) held back this run.");
            return true;
        }

        /// <summary>
        /// Stages cleared on arriving at target from the stage you're on (Lunar Seer counts): leaving a
        /// normal stage counts unless the rule above holds it; leaving a hidden realm (the Bazaar) never does.
        /// </summary>
        internal static int ClearsOnArrival(SceneDef target)
        {
            var run = Run.instance;
            if (!run) return 0;
            var count = run.stageClearCount;
            var current = SceneCatalog.GetSceneDefForCurrentScene();
            if (!current || current.preventStageAdvanceCounter) return count;
            if (current.sceneType != SceneType.Stage && current.sceneType != SceneType.UntimedStage) return count;
            if (current.stageOrder == 5 || !IsPathStage(target) || !ProfileGuard.IsActive) return count + 1;
            var loopStart = NetworkServer.active ? _loopStart : run.NetworkstageClearCountAtLoopStart;
            return count + 1 <= loopStart + StageTierGate.TierOf(target) - 1 ? count + 1 : count;
        }

        private static bool IsPathStage(SceneDef scene)
        {
            if (!scene) return false;
            var tier = StageTierGate.TierOf(scene);
            return tier >= 1 && tier <= 5;
        }

        private static void Run_RecalculateDifficultyCoefficentInternal(On.RoR2.Run.orig_RecalculateDifficultyCoefficentInternal orig, Run self)
        {
            if (_held == 0 || !ProfileGuard.IsActive || !NetworkServer.active)
            {
                orig(self);
                return;
            }
            // The raw field, not the SyncVar setter: clients never see the borrowed stages.
            self.stageClearCount += _held;
            try
            {
                orig(self);
            }
            finally
            {
                self.stageClearCount -= _held;
            }
        }
    }
}
