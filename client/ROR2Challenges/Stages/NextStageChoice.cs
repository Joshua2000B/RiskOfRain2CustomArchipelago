using System.Collections.Generic;
using System.Linq;
using RoR2;
using ROR2Challenges.Progress;
using ROR2Challenges.Safety;
using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.Networking;

namespace ROR2Challenges.Stages
{
    /// <summary>
    /// Choosing the next stage (slot data "next_stage_choice"):
    ///   teleporter_seers: when the teleporter is charged, a free Lunar Seer appears around it for each
    ///     unlocked environment of the next tier (or of stage 1, when the run would loop back); buying one
    ///     sends the teleporter there. Receiving an environment afterwards rebuilds them. The Bazaar's
    ///     seers are turned off.
    ///   bazaar_seers: the Bazaar's seers are free and offer every unlocked environment of the next tier,
    ///     plus Gilded Coast and (after a tier-5 stage) Commencement when unlocked. Extra seers are placed
    ///     next to the Bazaar's own two.
    /// One seer per environment: for Titanic Plains and Distant Roost the layout is random; day/night
    /// variants follow the loop, as in the game's own destination lists.
    /// </summary>
    internal static class NextStageChoice
    {
        private const string SeerPrefabPath = "RoR2/Base/Scenes/bazaar/SeerStation.prefab";
        private static bool _seerSearched;
        private static GameObject _seerPrefab;

        /// <summary>Teleporter seers spawned on this stage, and the exit they point at.</summary>
        private static readonly List<GameObject> TeleporterSeers = new List<GameObject>();
        private static SceneExitController _teleporterSeerExit;

        internal static void Install()
        {
            TeleporterInteraction.onTeleporterChargedGlobal += OnTeleporterCharged;
            Stage.onServerStageBegin += _ =>
            {
                TeleporterSeers.Clear();
                _teleporterSeerExit = null;
            };
            // An environment received after the teleporter charged: offer it too.
            EnvironmentGate.EnvironmentsUnlocked += () =>
            {
                if (_teleporterSeerExit && Mode == "teleporter_seers") SpawnTeleporterSeers(_teleporterSeerExit);
            };
            On.RoR2.BazaarController.SetUpSeerStations += BazaarController_SetUpSeerStations;
        }

        private static ProgressStore Store => ProfileGuard.IsActive ? ProgressStore.For(ProfileGuard.ActiveProfile) : null;

        private static string Mode => Store?.NextStageChoice ?? "default";

        internal static void Configure(string mode, Dictionary<string, string> environmentScenes)
        {
            var store = Store;
            if (store == null) return;
            store.NextStageChoice = string.IsNullOrEmpty(mode) ? "default" : mode;
            store.EnvironmentScenes = environmentScenes ?? new Dictionary<string, string>();
            store.Save();
        }

        /// <summary>
        /// What a seer can offer from here: the unlocked environments of the next tier, or, when none is
        /// unlocked, those of stage 1 (where the run would loop back to).
        /// </summary>
        private static List<SceneDef> NextStageOffers(Run run, out bool loopsBack)
        {
            var rng = new Xoroshiro128Plus(run.stageRng.nextUlong);
            var offers = Offers(run, StageTierGate.NextTier, rng);
            loopsBack = offers.Count == 0 && StageTierGate.NextTier != 1;
            return loopsBack ? Offers(run, 1, rng) : offers;
        }

        /// <summary>One scene per unlocked environment of the given tier, from the game's destination lists.</summary>
        private static List<SceneDef> Offers(Run run, int tier, Xoroshiro128Plus rng)
        {
            var choices = StageTierGate.Choices(run, tier);
            var groups = new Dictionary<string, WeightedSelection<SceneDef>>();
            for (var i = 0; i < choices.Count; i++)
            {
                var choice = choices.GetChoice(i);
                var key = Store.EnvironmentScenes.TryGetValue(choice.value.cachedName, out var env) ? env : choice.value.cachedName;
                if (!groups.TryGetValue(key, out var group)) groups[key] = group = new WeightedSelection<SceneDef>();
                group.AddChoice(choice.value, choice.weight);
            }
            return groups.OrderBy(g => g.Key).Select(g => g.Value.Evaluate(rng.nextNormalizedFloat)).ToList();
        }

        /// <summary>
        /// The Bazaar's seer prefab. It isn't addressable by its path (only by a GUID), so the catalog is
        /// searched once for the location whose internal id is that path.
        /// </summary>
        private static GameObject SeerPrefab()
        {
            if (_seerPrefab || _seerSearched) return _seerPrefab;
            _seerSearched = true;
            foreach (var locator in Addressables.ResourceLocators)
            {
                foreach (var key in locator.Keys)
                {
                    if (!locator.Locate(key, typeof(GameObject), out var locations)) continue;
                    var location = locations.FirstOrDefault(l => l.InternalId != null && l.InternalId.EndsWith(SeerPrefabPath));
                    if (location == null) continue;
                    _seerPrefab = Addressables.LoadAssetAsync<GameObject>(location).WaitForCompletion();
                    if (_seerPrefab) return _seerPrefab;
                }
            }
            Log.Warning($"Next-stage choice: {SeerPrefabPath} not found.");
            return null;
        }

        /// <summary>A free seer for the scene that, when bought, sets the given exit's destination.</summary>
        private static SeerStationController SpawnSeer(Vector3 position, Quaternion rotation, SceneDef scene, SceneExitController exit)
        {
            var prefab = SeerPrefab();
            if (!prefab) return null;
            var go = Object.Instantiate(prefab, position, rotation);
            var seer = go.GetComponent<SeerStationController>();
            seer.explicitTargetSceneExitController = exit;
            seer.fallBackToFirstActiveExitController = !exit;
            NetworkServer.Spawn(go);
            Prepare(seer, scene);
            return seer;
        }

        private static void Prepare(SeerStationController seer, SceneDef scene)
        {
            var purchase = seer.GetComponent<PurchaseInteraction>();
            if (purchase)
            {
                purchase.Networkcost = 0;
                purchase.SetAvailable(true);
            }
            seer.SetTargetScene(scene);
        }

        private static Vector3 Ground(Vector3 position)
        {
            return Physics.Raycast(position + Vector3.up * 15f, Vector3.down, out var hit, 60f, LayerIndex.world.mask)
                ? hit.point
                : position;
        }

        // ------------------------------------------------------------------ teleporter seers

        /// <summary>Dev: spawn the teleporter seers now, as if the teleporter had just charged.</summary>
        internal static void DevSpawnTeleporterSeers() => OnTeleporterCharged(TeleporterInteraction.instance);

        private static void OnTeleporterCharged(TeleporterInteraction teleporter)
        {
            if (Mode != "teleporter_seers" || !NetworkServer.active || !teleporter || !Run.instance) return;
            var exit = teleporter.GetComponent<SceneExitController>();
            if (!exit || !exit.useRunNextStageScene) return; // the Primordial Teleporter set to the moon
            SpawnTeleporterSeers(exit);
        }

        /// <summary>(Re)places the seers around the teleporter. A seer already bought keeps its effect until another is bought.</summary>
        private static void SpawnTeleporterSeers(SceneExitController exit)
        {
            foreach (var old in TeleporterSeers.Where(s => s)) NetworkServer.Destroy(old);
            TeleporterSeers.Clear();
            _teleporterSeerExit = exit;
            var offers = NextStageOffers(Run.instance, out var loopsBack);
            if (offers.Count == 0)
            {
                Log.Info("Next-stage choice: no unlocked environment to offer; no seers.");
                return;
            }
            var center = exit.transform.position;
            const float radius = 14f;
            for (var i = 0; i < offers.Count; i++)
            {
                var angle = Mathf.PI * 2f * i / offers.Count;
                var position = Ground(center + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * radius);
                var facing = Quaternion.LookRotation(Vector3.ProjectOnPlane(center - position, Vector3.up).normalized + Vector3.forward * 1e-4f);
                var seer = SpawnSeer(position, facing, offers[i], exit);
                if (seer) TeleporterSeers.Add(seer.gameObject);
            }
            Log.Info($"Next-stage choice: seers for {string.Join(", ", offers.Select(s => s.cachedName))}{(loopsBack ? " (looping back)" : "")}.");
            Notify.Chat($"Choose your next stage: {offers.Count} Lunar Seer(s) around the teleporter" +
                        (loopsBack ? " (no environment of the next stage is unlocked, so these loop back to stage 1)." : "."));
        }

        // ------------------------------------------------------------------ Bazaar seers

        private static void BazaarController_SetUpSeerStations(On.RoR2.BazaarController.orig_SetUpSeerStations orig, BazaarController self)
        {
            var mode = Mode;
            if (!ProfileGuard.IsActive || mode == "default" || !Run.instance)
            {
                orig(self);
                return;
            }
            var stations = self.seerStations ?? new SeerStationController[0];
            if (mode == "teleporter_seers")
            {
                orig(self);
                foreach (var station in stations.Where(s => s))
                    station.GetComponent<PurchaseInteraction>()?.SetAvailable(false);
                Log.Info("Next-stage choice: Bazaar seers are off (teleporter seers mode).");
                return;
            }

            // bazaar_seers
            var run = Run.instance;
            var offers = NextStageOffers(run, out _);
            var goldshores = SceneCatalog.FindSceneDef("goldshores");
            if (goldshores && EnvironmentGate.IsAllowed(goldshores)) offers.Add(goldshores);
            var moon = SceneCatalog.FindSceneDef("moon2");
            if (moon && StageTierGate.LastStageTier == 5 && EnvironmentGate.IsAllowed(moon)) offers.Add(moon);

            var template = stations.FirstOrDefault(s => s);
            for (var i = 0; i < Mathf.Max(offers.Count, stations.Length); i++)
            {
                if (i < stations.Length && stations[i])
                {
                    if (i < offers.Count) Prepare(stations[i], offers[i]);
                    else stations[i].GetComponent<PurchaseInteraction>()?.SetAvailable(false);
                    continue;
                }
                if (!template || i >= offers.Count) continue;
                // Extra seers in a row beside the Bazaar's own.
                var offset = template.transform.right * 3.5f * (i - stations.Length + 1);
                SpawnSeer(Ground(template.transform.position + offset), template.transform.rotation, offers[i],
                    template.explicitTargetSceneExitController);
            }
            Log.Info($"Next-stage choice: Bazaar seers for {string.Join(", ", offers.Select(s => s.cachedName))}.");
        }
    }
}
