using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using RoR2;
using ROR2Challenges.Progress;
using ROR2Challenges.Safety;
using UnityEngine;
using UnityEngine.Networking;

namespace ROR2Challenges.Stages
{
    /// <summary>
    /// Environment shuffle: only environments received from Archipelago can be visited.
    ///
    /// - Ordered stages: Run.CanPickStage refuses locked scenes; if nothing is left for the next stage, the
    ///   run falls back to an unlocked environment of the same stage, else of stage 1 (a loop).
    /// - Portals to locked hidden realms refuse to activate (the teleporter still works).
    /// - A teleporter exit whose destination is locked (e.g. the Primordial Teleporter to a locked
    ///   Commencement) is redirected instead, so a run can never get stuck.
    /// - Bazaar seers only show unlocked environments.
    /// - Stage.BeginAdvanceStage is the final safety net.
    ///
    /// Which scenes are gated and which are unlocked is saved in the progress file, so gating also
    /// works while disconnected. Scenes outside the gated set (tests, Simulacrum, ...) are never touched.
    /// </summary>
    internal static class EnvironmentGate
    {
        private static readonly MethodInfo TryDetermineDestinationScene =
            typeof(SceneExitController).GetMethod("TryDetermineDestinationScene", BindingFlags.Instance | BindingFlags.NonPublic);

        private static readonly FieldInfo ExitStateField =
            typeof(SceneExitController).GetField("exitState", BindingFlags.Instance | BindingFlags.NonPublic);

        private static float _lastPortalMessageTime = -100f;

        internal static void Install()
        {
            On.RoR2.Run.CanPickStage += Run_CanPickStage;
            On.RoR2.Run.PickNextStageScene += Run_PickNextStageScene;
            On.RoR2.SceneExitController.Begin += SceneExitController_Begin;
            On.RoR2.SeerStationController.SetTargetScene += SeerStationController_SetTargetScene;
            On.RoR2.Stage.BeginAdvanceStage += Stage_BeginAdvanceStage;
            if (TryDetermineDestinationScene == null)
                Log.Error("SceneExitController.TryDetermineDestinationScene not found; portal gating falls back to the stage-advance safety net.");
        }

        private static ProgressStore Store => ProfileGuard.IsActive ? ProgressStore.For(ProfileGuard.ActiveProfile) : null;

        /// <summary>Called when connected: which scenes this seed gates (empty when environment shuffle is off).</summary>
        internal static void Configure(IEnumerable<string> gatedScenes)
        {
            var store = Store;
            if (store == null) return;
            var gated = new HashSet<string>(gatedScenes);
            if (gated.SetEquals(store.GatedScenes)) return;
            store.GatedScenes = gated;
            store.Save();
        }

        /// <summary>Called for each received Environment item. Returns true if anything new was unlocked.</summary>
        internal static bool Unlock(IEnumerable<string> scenes)
        {
            var store = Store;
            if (store == null) return false;
            var added = false;
            foreach (var scene in scenes) added |= store.UnlockedScenes.Add(scene);
            if (added) store.Save();
            return added;
        }

        internal static bool IsAllowed(SceneDef scene)
        {
            var store = Store;
            if (store == null || !scene) return true;
            var name = scene.cachedName;
            if (store.DevBlockedScenes.Contains(name)) return false;
            return !store.GatedScenes.Contains(name) || store.UnlockedScenes.Contains(name);
        }

        private static string DisplayName(SceneDef scene) => Language.GetString(scene.nameToken);

        private static bool IsOrderedStage(SceneDef scene) => scene && scene.stageOrder >= 1 && scene.stageOrder <= 5;

        /// <summary>An unlocked environment of the same stage, else of stage 1. Null if there is none.</summary>
        private static SceneDef Replacement(SceneDef locked)
        {
            var run = Run.instance;
            if (!run) return null;
            List<SceneDef> Candidates(int stageOrder) => SceneCatalog.allStageSceneDefs
                .Where(s => s && s.stageOrder == stageOrder && s.validForRandomSelection && s != locked && run.CanPickStage(s))
                .ToList();
            var candidates = IsOrderedStage(locked) ? Candidates(locked.stageOrder) : new List<SceneDef>();
            if (candidates.Count == 0) candidates = Candidates(1);
            return candidates.Count == 0 ? null : run.nextStageRng.NextElementUniform(candidates.ToArray());
        }

        private static bool Run_CanPickStage(On.RoR2.Run.orig_CanPickStage orig, Run self, SceneDef sceneDef)
        {
            if (!IsAllowed(sceneDef)) return false;
            return orig(self, sceneDef);
        }

        private static void Run_PickNextStageScene(On.RoR2.Run.orig_PickNextStageScene orig, Run self, WeightedSelection<SceneDef> choices)
        {
            if (choices.Count == 0 && Store != null && SceneCatalog.mostRecentSceneDef)
            {
                var current = SceneCatalog.mostRecentSceneDef;
                var nextOrder = IsOrderedStage(current) ? current.stageOrder % 5 + 1 : 1;
                var probe = SceneCatalog.allStageSceneDefs.FirstOrDefault(s => s && s.stageOrder == nextOrder);
                var replacement = probe ? Replacement(probe) : null;
                if (replacement)
                {
                    choices.AddChoice(replacement, 1f);
                    if (replacement.stageOrder != nextOrder)
                        Notify.Chat($"No unlocked environment for stage {nextOrder}; looping back to <color=#7cf0ff>{DisplayName(replacement)}</color>.");
                }
            }
            orig(self, choices);
        }

        private static void SceneExitController_Begin(On.RoR2.SceneExitController.orig_Begin orig, SceneExitController self)
        {
            var idle = ExitStateField == null || (SceneExitController.ExitState)ExitStateField.GetValue(self) == SceneExitController.ExitState.Idle;
            if (!NetworkServer.active || !idle || TryDetermineDestinationScene == null)
            {
                orig(self);
                return;
            }
            var args = new object[] { null };
            var known = (bool)TryDetermineDestinationScene.Invoke(self, args);
            var destination = args[0] as SceneDef;
            if (!known || IsAllowed(destination))
            {
                orig(self);
                return;
            }

            var isTeleporter = self.GetComponent<TeleporterInteraction>() || self.useRunNextStageScene;
            if (!isTeleporter)
            {
                // A portal into a locked environment: refuse; the teleporter is still there.
                if (Time.time - _lastPortalMessageTime > 3f)
                {
                    _lastPortalMessageTime = Time.time;
                    Notify.Chat($"This portal leads to <color=#ff7c7c>{DisplayName(destination)}</color>, which you haven't unlocked yet.");
                }
                return;
            }

            var replacement = Replacement(destination);
            if (!replacement)
            {
                Log.Warning($"No unlocked environment to replace {destination.cachedName}; letting the game continue.");
                orig(self);
                return;
            }
            Notify.Chat($"<color=#ff7c7c>{DisplayName(destination)}</color> is locked; heading to <color=#7cf0ff>{DisplayName(replacement)}</color> instead.");
            if (self.useRunNextStageScene)
            {
                Run.instance.nextStageScene = replacement;
            }
            else
            {
                self.isAlternatePath = false;
                self.destinationScene = replacement;
            }
            orig(self);
        }

        private static void SeerStationController_SetTargetScene(On.RoR2.SeerStationController.orig_SetTargetScene orig, SeerStationController self, SceneDef sceneDef)
        {
            if (sceneDef && !IsAllowed(sceneDef))
            {
                var replacement = Replacement(sceneDef);
                if (replacement && replacement.stageOrder == sceneDef.stageOrder)
                    sceneDef = replacement;
            }
            orig(self, sceneDef);
        }

        private static void Stage_BeginAdvanceStage(On.RoR2.Stage.orig_BeginAdvanceStage orig, Stage self, SceneDef destinationStage)
        {
            if (destinationStage && !IsAllowed(destinationStage))
            {
                var replacement = IsOrderedStage(destinationStage) || !Run.instance || !IsAllowed(Run.instance.nextStageScene)
                    ? Replacement(destinationStage)
                    : Run.instance.nextStageScene;
                if (replacement)
                {
                    Log.Warning($"Safety net: redirected locked {destinationStage.cachedName} to {replacement.cachedName}.");
                    Notify.Chat($"<color=#ff7c7c>{DisplayName(destinationStage)}</color> is locked; heading to <color=#7cf0ff>{DisplayName(replacement)}</color> instead.");
                    destinationStage = replacement;
                }
            }
            orig(self, destinationStage);
        }
    }
}
