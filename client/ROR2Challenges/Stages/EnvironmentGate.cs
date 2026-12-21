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
    /// - Portals to locked hidden realms refuse to activate (the teleporter still works). When such a portal
    ///   is the only way forward (no usable teleporter and no other open exit, e.g. the Eye portal after
    ///   the Solus Wing, or the Ritual portal after a teleporter burned out by a Shrine of Descent), it
    ///   takes you to the next stage instead.
    /// - A teleporter exit whose destination is locked (e.g. the Primordial Teleporter to a locked
    ///   Commencement) is redirected instead, so a run can never get stuck.
    /// - Bazaar seers only show unlocked environments.
    /// - Reincarnation's sacrifice zones (CursedBookSacrificeZone) only lead to unlocked environments:
    ///   their own CanPickStage check also asks us, so the 30-second reroll picks among unlocked
    ///   environments of the same tier, and a zone whose destination is locked is simply not a valid
    ///   zone (the game then neither kills nor moves anyone). Refusing the exit afterwards would leave
    ///   the players the ritual already killed.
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

        /// <summary>Raised after an Environment item unlocks something new (the next stage has been re-picked).</summary>
        internal static event System.Action EnvironmentsUnlocked;

        internal static void Install()
        {
            On.RoR2.Run.CanPickStage += Run_CanPickStage;
            On.RoR2.Run.PickNextStageScene += Run_PickNextStageScene;
            On.RoR2.SceneExitController.Begin += SceneExitController_Begin;
            On.RoR2.SeerStationController.SetTargetScene += SeerStationController_SetTargetScene;
            On.RoR2.Stage.BeginAdvanceStage += Stage_BeginAdvanceStage;
            On.RoR2.CursedBookSacrificeZone.CanPickStage += CursedBookSacrificeZone_CanPickStage;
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
            if (added)
            {
                store.Save();
                RefreshNextStage();
                EnvironmentsUnlocked?.Invoke();
            }
            return added;
        }

        /// <summary>The stage the teleporter should normally lead to from the current one, or 0 off the ordered path.</summary>
        private static int ExpectedNextStageOrder()
        {
            var current = Stage.instance ? Stage.instance.sceneDef : SceneCatalog.mostRecentSceneDef;
            return IsOrderedStage(current) ? current.stageOrder % 5 + 1 : 0;
        }

        /// <summary>
        /// The game picks the next stage when a stage starts. If that pick was a loop-back because nothing was
        /// unlocked, pick again with the current unlocks (e.g. an environment received during the stage).
        /// </summary>
        private static void RefreshNextStage()
        {
            var run = Run.instance;
            if (!NetworkServer.active || !run || !run.nextStageScene) return;
            var expected = ExpectedNextStageOrder();
            if (expected == 0 || (run.nextStageScene.stageOrder == expected && IsAllowed(run.nextStageScene))) return;
            var previous = run.nextStageScene;
            run.PickNextStageSceneFromCurrentSceneDestinations();
            if (run.nextStageScene != previous)
                Log.Info($"Next stage re-picked with new unlocks: {previous.cachedName} -> {run.nextStageScene.cachedName}.");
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

        private static HashSet<SceneDef> _teleporterDestinations;

        /// <summary>
        /// Whether some stage's teleporter can lead here (the scene is in a destination list), as the game's
        /// own pick requires. Reformed Altar, Treeborn Colony and Golden Dieback are on the green portal's
        /// path only, although Reformed Altar and Golden Dieback are marked valid for random selection.
        /// </summary>
        private static bool IsTeleporterDestination(SceneDef scene)
        {
            if (_teleporterDestinations == null)
            {
                _teleporterDestinations = new HashSet<SceneDef>();
                foreach (var def in SceneCatalog.allSceneDefs)
                {
                    if (!def) continue;
                    foreach (var group in new[] { def.destinationsGroup, def.loopedDestinationsGroup })
                    {
                        if (!group) continue;
                        foreach (var entry in group.sceneEntries)
                        {
                            if (entry.sceneDef) _teleporterDestinations.Add(entry.sceneDef);
                            if (entry.fallbackSceneDef) _teleporterDestinations.Add(entry.fallbackSceneDef);
                        }
                    }
                }
            }
            return _teleporterDestinations.Contains(scene);
        }

        /// <summary>
        /// An unlocked environment of the same stage that a teleporter can lead to, else of stage 1. Null if
        /// there is none.
        /// </summary>
        private static SceneDef Replacement(SceneDef locked)
        {
            var run = Run.instance;
            if (!run) return null;
            List<SceneDef> Candidates(int stageOrder) => SceneCatalog.allStageSceneDefs
                .Where(s => s && s.stageOrder == stageOrder && IsTeleporterDestination(s) && s != locked && run.CanPickStage(s)
                            && LoopVariantAllowed(run, s))
                .ToList();
            var candidates = IsOrderedStage(locked) ? Candidates(locked.stageOrder) : new List<SceneDef>();
            if (candidates.Count == 0) candidates = Candidates(1);
            return candidates.Count == 0 ? null : run.nextStageRng.NextElementUniform(candidates.ToArray());
        }

        /// <summary>Variants the game only offers once a run loops (logic lists their spawns as "after looping").</summary>
        private static readonly HashSet<string> LoopVariants = new HashSet<string> { "lakesnight", "villagenight", "habitatfall", "ironalluvium2" };

        /// <summary>
        /// A loop-only variant only from 4 stages cleared, when the game switches to its looped destination lists
        /// (SceneDef.AddDestinationsToWeightedSelection). The stage counter holds on early loop-backs, so that
        /// means standing on tier 5 or later.
        /// </summary>
        internal static bool LoopVariantAllowed(Run run, SceneDef scene) =>
            !scene || !LoopVariants.Contains(scene.cachedName) || (run && run.stageClearCount >= 4);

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
                // Announced when the stage is actually left (SceneExitController_Begin): the game picks the
                // next stage more than once per stage, so the final choice is only known then.
                if (replacement) choices.AddChoice(replacement, 1f);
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
            if (self.useRunNextStageScene)
            {
                RefreshNextStage();
                StageTierGate.CorrectNextStage(Run.instance);
            }
            var args = new object[] { null };
            var known = (bool)TryDetermineDestinationScene.Invoke(self, args);
            var destination = args[0] as SceneDef;
            if (!known || IsAllowed(destination))
            {
                AnnounceLoopBack(self, destination);
                orig(self);
                return;
            }

            var isTeleporter = self.GetComponent<TeleporterInteraction>() || self.useRunNextStageScene;
            if (!isTeleporter && IsOnlyWayForward(self))
            {
                var next = Run.instance.nextStageScene;
                var target = next && IsAllowed(next) ? next : Replacement(next ? next : destination);
                if (target)
                {
                    Notify.Chat($"<color=#ff7c7c>{DisplayName(destination)}</color> is locked; this portal takes you to <color=#7cf0ff>{DisplayName(target)}</color> instead.");
                    self.isAlternatePath = false;
                    self.isColossusPortal = false;
                    self.destinationScene = target;
                    orig(self);
                    return;
                }
            }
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

        /// <summary>
        /// Whether this portal is the only way to leave the stage: the teleporter is missing or burned out
        /// (overcharged by a Shrine of Descent), and no other exit in the scene is open.
        /// </summary>
        private static bool IsOnlyWayForward(SceneExitController portal)
        {
            var teleporter = TeleporterInteraction.instance;
            if (teleporter && !teleporter.isOverCharged) return false;
            return !Object.FindObjectsOfType<SceneExitController>().Any(exit =>
                exit != portal && exit.isActiveAndEnabled && !exit.GetComponent<TeleporterInteraction>()
                && (exit.useRunNextStageScene || (exit.destinationScene && IsAllowed(exit.destinationScene))));
        }

        private static void AnnounceLoopBack(SceneExitController exit, SceneDef destination)
        {
            var expected = ExpectedNextStageOrder();
            var viaTeleporter = exit.useRunNextStageScene || exit.GetComponent<TeleporterInteraction>();
            if (viaTeleporter && expected > 1 && IsOrderedStage(destination) && destination.stageOrder != expected)
                Notify.Chat($"No unlocked environment for stage {expected}; looping back to <color=#7cf0ff>{DisplayName(destination)}</color>.");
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

        private static bool CursedBookSacrificeZone_CanPickStage(On.RoR2.CursedBookSacrificeZone.orig_CanPickStage orig,
            CursedBookSacrificeZone self, SceneDef sceneDef)
        {
            return orig(self, sceneDef) && (!sceneDef || IsAllowed(sceneDef));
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
