using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using RoR2;
using ROR2Challenges.Progress;
using ROR2Challenges.Safety;
using UnityEngine.AddressableAssets;
using UnityEngine.Networking;

namespace ROR2Challenges.Stages
{
    /// <summary>
    /// Stage tiers on the Archipelago profile.
    ///
    /// Stage-tier shuffle (slot data "stage_tiers"): for the length of a run, each moved scene's
    /// SceneDef.stageOrder is set to its assigned tier, so everything that reads the tier (next-stage
    /// fallbacks, Halcyon shrines, the storm portal, Bazaar seers) follows the new layout. The next
    /// stage is picked from the game's own destination lists (with their loop variants and weights),
    /// filtered to the assigned tier. An environment on tier 5 gets the Primordial Teleporter, one
    /// elsewhere a normal teleporter.
    ///
    /// Always (shuffle or not): the Celestial Portal follows the environment's tier (tier 3, once you
    /// have looped) instead of the stage counter, and the Access Node opens Conduit Canyon on tiers 1-3
    /// and Solutional Haunt on tiers 4-5. (StageCounter keeps the counter in step with the tier, except
    /// that it never goes down after an early loop-back.)
    /// </summary>
    internal static class StageTierGate
    {
        private static readonly FieldInfo LoopStartField =
            typeof(Run).GetField("stageClearCountAtLoopStart", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);

        private static readonly Dictionary<SceneDef, int> VanillaTiers = new Dictionary<SceneDef, int>();
        private static SpawnCard _teleporterCard, _lunarTeleporterCard;
        private static bool _pickingFirstStage;

        /// <summary>Tier of the last normal-path stage stood on this run (0 before the first), and that stage.</summary>
        private static int _lastStageTier;
        private static string _lastStageScene;

        /// <summary>Stages that take the tier after the stage you came from (slot data "floating_stages": Conduit Canyon).</summary>
        private static readonly HashSet<string> FallbackFloating = new HashSet<string> { "conduitcanyon" };

        internal static void Install()
        {
            // The first stage is picked inside Run.Start, before onRunStartGlobal.
            On.RoR2.Run.Start += Run_Start;
            Stage.onStageStartGlobal += stage =>
            {
                if (!stage || !stage.sceneDef) return;
                var tier = EffectiveTier(stage.sceneDef);
                if (tier < 1 || tier > 5) return;
                _lastStageTier = tier;
                _lastStageScene = stage.sceneDef.cachedName;
            };
            On.RoR2.Run.PickNextStageScene += Run_PickNextStageScene;
            Run.onRunDestroyGlobal += _ => Restore();
            On.RoR2.Run.PickNextStageSceneFromCurrentSceneDestinations += Run_PickNextStageSceneFromCurrentSceneDestinations;
            SceneDirector.onPrePopulateSceneServer += ChooseTeleporter;
            On.RoR2.TeleporterInteraction.Start += TeleporterInteraction_Start;
            On.RoR2.SolusFight.SetupPortalSpawnersStandard += SolusFight_SetupPortalSpawnersStandard;
            if (LoopStartField == null) Log.Error("Run.stageClearCountAtLoopStart not found; the Celestial Portal keeps the stage counter.");
        }

        private static ProgressStore Store => ProfileGuard.IsActive ? ProgressStore.For(ProfileGuard.ActiveProfile) : null;

        private static bool Shuffled => Store != null && Store.StageTiers.Count > 0;

        internal static void Configure(Dictionary<string, int> tiers, IEnumerable<string> floating)
        {
            var store = Store;
            if (store == null) return;
            store.StageTiers = tiers;
            store.FloatingStages = new HashSet<string>(floating ?? FallbackFloating);
            store.Save();
        }

        private static bool IsFloating(SceneDef scene) =>
            scene && (Store != null && Store.FloatingStages.Count > 0 ? Store.FloatingStages : FallbackFloating).Contains(scene.cachedName);

        /// <summary>A scene's tier this run; a floating stage counts as the tier after the stage you came from.</summary>
        private static int EffectiveTier(SceneDef scene)
        {
            if (!scene) return 0;
            if (!IsFloating(scene) || !ProfileGuard.IsActive) return scene.stageOrder;
            if (scene.cachedName == _lastStageScene) return _lastStageTier; // already counted on arrival
            return _lastStageTier > 0 ? _lastStageTier % 5 + 1 : scene.stageOrder;
        }

        /// <summary>A scene's tier this run (1-5 on the normal path; other values for hidden realms and final stages).</summary>
        internal static int TierOf(SceneDef scene) => EffectiveTier(scene);

        private static int CurrentTier =>EffectiveTier(Stage.instance ? Stage.instance.sceneDef : SceneCatalog.mostRecentSceneDef);

        // ------------------------------------------------------------------ assigned tiers

        private static void Apply()
        {
            Restore();
            // Vanilla tiers are recorded in every seed (CorrectNextStage needs them); scenes only move with the shuffle.
            foreach (var def in SceneCatalog.allStageSceneDefs.Where(d => d && d.stageOrder >= 1 && d.stageOrder <= 5))
                VanillaTiers[def] = def.stageOrder;
            if (!Shuffled) return;
            var moved = new List<string>();
            foreach (var pair in Store.StageTiers)
            {
                var def = SceneCatalog.FindSceneDef(pair.Key);
                if (!def)
                {
                    Log.Warning($"Stage-tier shuffle: unknown scene {pair.Key}.");
                    continue;
                }
                if (!VanillaTiers.ContainsKey(def)) VanillaTiers[def] = def.stageOrder;
                if (def.stageOrder != pair.Value) moved.Add($"{def.cachedName} {def.stageOrder}->{pair.Value}");
                def.stageOrder = pair.Value;
            }
            Log.Info($"Stage-tier shuffle: {moved.Count} scene(s) moved: {string.Join(", ", moved)}.");
        }

        private static void Restore()
        {
            foreach (var pair in VanillaTiers)
                if (pair.Key) pair.Key.stageOrder = pair.Value;
            VanillaTiers.Clear();
        }

        private static void Run_Start(On.RoR2.Run.orig_Start orig, Run self)
        {
            if (ProfileGuard.IsActive) Apply();
            _lastStageTier = 0;
            _lastStageScene = null;
            _pickingFirstStage = true;
            try
            {
                orig(self);
            }
            finally
            {
                _pickingFirstStage = false;
            }
        }

        /// <summary>The run's first stage: one of the environments now on tier 1.</summary>
        private static void Run_PickNextStageScene(On.RoR2.Run.orig_PickNextStageScene orig, Run self, WeightedSelection<SceneDef> choices)
        {
            if (_pickingFirstStage && Shuffled && VanillaTiers.Count > 0)
            {
                _pickingFirstStage = false;
                choices = Choices(self, 1);
                Log.Info($"Stage-tier shuffle: first stage from {choices.Count} tier-1 choice(s).");
            }
            orig(self, choices);
        }

        /// <summary>The next stage: the game's destination lists for every tier, filtered to the scenes now on the next tier.</summary>
        private static void Run_PickNextStageSceneFromCurrentSceneDestinations(On.RoR2.Run.orig_PickNextStageSceneFromCurrentSceneDestinations orig, Run self)
        {
            var current = CurrentTier;
            if (!Shuffled || VanillaTiers.Count == 0 || current < 1 || current > 5)
            {
                if (Shuffled) Log.Debug($"Stage-tier shuffle: next-stage pick on tier {current} left to the game.");
                orig(self);
                return;
            }
            var choices = Choices(self, current % 5 + 1);
            self.PickNextStageScene(choices); // empty: EnvironmentGate falls back to an unlocked environment
            Log.Debug($"Stage-tier shuffle: next stage after tier {current} is {(self.nextStageScene ? self.nextStageScene.cachedName : "none")} ({choices.Count} choice(s)).");
        }

        /// <summary>
        /// Called when leaving through an exit to "the next stage" (a teleporter, a hidden realm's exit):
        /// the destination must be on the tier after the last normal-path stage. Side paths such as Conduit
        /// Canyon pick from their own vanilla destinations, and hidden realms keep whatever was picked
        /// before them, so this corrects the pick when it doesn't fit.
        /// </summary>
        internal static void CorrectNextStage(Run run)
        {
            if (!ProfileGuard.IsActive || VanillaTiers.Count == 0 || !run || _lastStageTier == 0) return;
            var expected = _lastStageTier % 5 + 1;
            var next = run.nextStageScene;
            if (next && next.stageOrder == expected) return;
            var choices = Choices(run, expected);
            run.PickNextStageScene(choices);
            Log.Info($"Stage-tier shuffle: next stage after tier {_lastStageTier} corrected from {(next ? next.cachedName : "none")} " +
                     $"to {(run.nextStageScene ? run.nextStageScene.cachedName : "none")}.");
        }

        /// <summary>The tier the next stage should be on, from here (or from the last normal-path stage, in a hidden realm).</summary>
        internal static int NextTier
        {
            get
            {
                var current = CurrentTier;
                return current >= 1 && current <= 5 ? current % 5 + 1 : _lastStageTier % 5 + 1;
            }
        }

        internal static int LastStageTier => _lastStageTier;

        internal static WeightedSelection<SceneDef> Choices(Run run, int tier)
        {
            var all = new WeightedSelection<SceneDef>();
            // One scene per vanilla tier lists that tier's successors (looped variants included once looped).
            foreach (var sourceTier in Enumerable.Range(1, 5))
            {
                var source = VanillaTiers.Keys.FirstOrDefault(d => d && VanillaTiers[d] == sourceTier && d.destinationsGroup);
                if (source) source.AddDestinationsToWeightedSelection(all);
            }
            var choices = new WeightedSelection<SceneDef>();
            var seen = new HashSet<SceneDef>();
            for (var i = 0; i < all.Count; i++)
            {
                var choice = all.GetChoice(i);
                if (choice.value && choice.value.stageOrder == tier && seen.Add(choice.value) && run.CanPickStage(choice.value)
                    && EnvironmentGate.LoopVariantAllowed(run, choice.value))
                    choices.AddChoice(choice.value, choice.weight);
            }
            return choices;
        }

        /// <summary>Tier 5 gets the Primordial Teleporter, other tiers a normal one.</summary>
        private static void ChooseTeleporter(SceneDirector director)
        {
            if (!Shuffled || !NetworkServer.active || !director || !director.teleporterSpawnCard) return;
            var scene = SceneCatalog.mostRecentSceneDef;
            if (!scene || !Store.StageTiers.ContainsKey(scene.cachedName)) return;
            var lunar = director.teleporterSpawnCard.name.StartsWith("iscLunarTeleporter");
            var wantLunar = scene.stageOrder == 5;
            if (lunar == wantLunar) return;
            if (!_teleporterCard)
            {
                _teleporterCard = Addressables.LoadAssetAsync<SpawnCard>("RoR2/Base/Teleporters/iscTeleporter.asset").WaitForCompletion();
                _lunarTeleporterCard = Addressables.LoadAssetAsync<SpawnCard>("RoR2/Base/Teleporters/iscLunarTeleporter.asset").WaitForCompletion();
            }
            var card = wantLunar ? _lunarTeleporterCard : _teleporterCard;
            if (!card)
            {
                Log.Warning("Stage-tier shuffle: teleporter spawn card not found.");
                return;
            }
            Log.Info($"Stage-tier shuffle: {scene.cachedName} is on tier {scene.stageOrder}; using {card.name} instead of {director.teleporterSpawnCard.name}.");
            director.teleporterSpawnCard = card;
        }

        // ------------------------------------------------------------------ tier instead of the stage counter

        /// <summary>
        /// The teleporter decides at Start whether the Celestial Portal opens, from the stage of the
        /// current loop. For that moment the loop start is shifted so the game sees (tier - 1) stages.
        /// </summary>
        private static void TeleporterInteraction_Start(On.RoR2.TeleporterInteraction.orig_Start orig, TeleporterInteraction self)
        {
            var run = Run.instance;
            var tier = CurrentTier;
            if (!ProfileGuard.IsActive || !NetworkServer.active || !run || LoopStartField == null || tier < 1 || tier > 5)
            {
                if (ProfileGuard.IsActive) Log.Debug($"Teleporter start on tier {tier} ({(SceneCatalog.mostRecentSceneDef ? SceneCatalog.mostRecentSceneDef.cachedName : "?")}): Celestial Portal left to the game.");
                orig(self);
                return;
            }
            Log.Debug($"Teleporter start on tier {tier}: Celestial Portal follows the tier.");
            var saved = (int)LoopStartField.GetValue(run);
            LoopStartField.SetValue(run, run.stageClearCount - (tier - 1));
            try
            {
                orig(self);
            }
            finally
            {
                LoopStartField.SetValue(run, saved);
            }
        }

        /// <summary>Access Node portals: Computational Exchange once the Solus Wing is beaten, else Conduit Canyon on tiers 1-3, Solutional Haunt on 4-5.</summary>
        private static void SolusFight_SetupPortalSpawnersStandard(On.RoR2.SolusFight.orig_SetupPortalSpawnersStandard orig, SolusFight self)
        {
            if (!ProfileGuard.IsActive || !Run.instance)
            {
                orig(self);
                return;
            }
            var tier = CurrentTier;
            if (Run.instance.GetEventFlag("SolusWingBeaten"))
                self.computationalExchangePortalSpawner.WillSpawn = true;
            else if (tier >= 1 && tier <= 3)
                self.conduitCanyonPortalSpawner.WillSpawn = true;
            else
                self.solutionalHauntPortalSpawner.WillSpawn = true;
            Chat.ServerAttemptBroadcastChat("ACCESSCODES_PORTAL_WILL_OPEN");
            Log.Info($"Access Node on tier {tier}: portal to {(Run.instance.GetEventFlag("SolusWingBeaten") ? "Computational Exchange" : tier <= 3 && tier >= 1 ? "Conduit Canyon" : "Solutional Haunt")}.");
        }
    }
}
