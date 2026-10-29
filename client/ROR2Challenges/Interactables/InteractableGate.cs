using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Newtonsoft.Json;
using RoR2;
using ROR2Challenges.Progress;
using ROR2Challenges.Safety;
using UnityEngine;
using UnityEngine.Networking;

namespace ROR2Challenges.Interactables
{
    /// <summary>How the mod recognizes one interactable kind (slot data "interactables").</summary>
#pragma warning disable CS0649 // Filled from JSON.
    internal sealed class InteractableKind
    {
        public List<string> Tokens = new List<string>();
        public List<string> Prefabs = new List<string>();
        [JsonProperty("spawn_cards")] public List<string> SpawnCards = new List<string>();
        /// <summary>RoR2 component class names that identify it (objects with no name token, e.g. the Ritual Gong).</summary>
        public List<string> Components = new List<string>();
        /// <summary>Never locked; only its first use is a location (the normal Chest).</summary>
        public bool Always;
    }
#pragma warning restore CS0649

    /// <summary>
    /// Interactable shuffle: every kind in the seed's list stays out of the game until its
    /// "Interactable: X" item arrives, and the first use of each kind is a location ("use:X").
    /// Kinds not in the list (the normal Chest, portals, the teleporter, ...) are never touched.
    ///
    /// Spawns are blocked in two places: DirectorCore.TrySpawnObject, and objects already placed in the
    /// scene, which are swept away after the director runs and every few seconds after that. The scene
    /// director keeps locked kinds in its card list: it pays for a pick before trying to spawn it, so a
    /// refused spawn uses up the same credits the real interactable would have, and unlocked kinds keep
    /// their normal counts instead of filling the gap. Server side; in single player that is us.
    /// </summary>
    internal static class InteractableGate
    {
        /// <summary>Raised once per kind, the first time it is used (kind id).</summary>
        internal static event Action<string> FirstUse;

        private static readonly Dictionary<string, string> CardKinds = new Dictionary<string, string>(StringComparer.Ordinal);
        private static readonly HashSet<string> UnknownTokens = new HashSet<string>(StringComparer.Ordinal);
        private static float _nextSweep;
        private static int _blockedThisStage;
        private static readonly Dictionary<string, int> RefusedSpawns = new Dictionary<string, int>(StringComparer.Ordinal);
        private static readonly HashSet<GameObject> Removed = new HashSet<GameObject>();

        internal static void Install()
        {
            // Per-stage bookkeeping resets before the director runs (Stage.onServerStageBegin comes later).
            SceneDirector.onPrePopulateSceneServer += _ =>
            {
                RefusedSpawns.Clear();
                Removed.Clear();
                _blockedThisStage = 0;
            };
            SceneDirector.onPostPopulateSceneServer += _ =>
            {
                if (RefusedSpawns.Count > 0)
                    Log.Info("Interactable shuffle: the director's picks of locked kinds were refused (credits spent as if spawned): " +
                             string.Join(", ", RefusedSpawns.Keys.OrderBy(k => k)) + ".");
                Sweep(log: true);
            };
            On.RoR2.DirectorCore.TrySpawnObject += DirectorCore_TrySpawnObject;
            On.RoR2.CampDirector.GenerateInteractableCardSelection += CampDirector_GenerateInteractableCardSelection;
            GlobalEventManager.OnInteractionsGlobal += OnInteraction;
            On.EntityStates.VoidCamp.Deactivate.OnEnter += VoidCampDeactivate_OnEnter;
            On.EntityStates.Interactables.TrialGong.GongRungState.OnEnter += GongRung_OnEnter;
            RoR2Application.onUpdate += Update;
        }

        private static ProgressStore Store => ProfileGuard.IsActive ? ProgressStore.For(ProfileGuard.ActiveProfile) : null;

        private static bool Active => NetworkServer.active && Store != null && Store.InteractableKinds.Count > 0;

        /// <summary>Stores the seed's interactable kinds (empty when the shuffle is off).</summary>
        internal static void Configure(Dictionary<string, InteractableKind> kinds)
        {
            var store = Store;
            if (store == null) return;
            store.InteractableKinds = kinds;
            store.Save();
            CardKinds.Clear();
        }

        /// <summary>Called for each received "Interactable: X". Returns true if it was newly unlocked.</summary>
        internal static bool Unlock(string kind)
        {
            var store = Store;
            if (store == null || !store.UnlockedInteractables.Add(kind)) return false;
            store.Save();
            return true;
        }

        private static bool IsLocked(string kind) =>
            kind != null && !Store.InteractableKinds[kind].Always && !Store.UnlockedInteractables.Contains(kind);

        private static readonly Dictionary<string, Type> ComponentTypes = new Dictionary<string, Type>(StringComparer.Ordinal);

        private static Type ComponentType(string name)
        {
            if (!ComponentTypes.TryGetValue(name, out var type))
            {
                type = typeof(TeleporterInteraction).Assembly.GetType("RoR2." + name) ?? typeof(TeleporterInteraction).Assembly.GetType(name);
                if (type == null) Log.Warning($"Interactable shuffle: unknown component type {name}.");
                ComponentTypes[name] = type;
            }
            return type;
        }

        // ------------------------------------------------------------------ recognizing kinds

        private static string KindOfCard(SpawnCard card)
        {
            if (!card) return null;
            if (CardKinds.Count == 0)
                foreach (var pair in Store.InteractableKinds)
                    foreach (var name in pair.Value.SpawnCards)
                        CardKinds[name] = pair.Key;
            if (CardKinds.TryGetValue(card.name, out var kind)) return kind;
            return card.prefab ? KindOf(card.prefab) : null;
        }

        /// <summary>"ShrineChanceSandy Variant (1)(Clone)" -> "ShrineChanceSandy".</summary>
        private static string PrefabName(GameObject go) =>
            Regex.Replace(go.name, @"\(Clone\)| Variant| \(\d+\)", "").Trim();

        private static string KindOf(GameObject go)
        {
            if (!go) return null;
            var prefab = PrefabName(go);
            string token = null;
            foreach (var pair in Store.InteractableKinds)
            {
                if (pair.Value.Prefabs.Count > 0)
                {
                    if (pair.Value.Prefabs.Contains(prefab)) return pair.Key;
                    continue;
                }
                foreach (var component in pair.Value.Components)
                {
                    var type = ComponentType(component);
                    if (type != null && go.GetComponent(type)) return pair.Key;
                }
                if (token == null) token = Dev.GameDataDump.InteractableToken(go) ?? "";
                if (pair.Value.Tokens.Contains(token)) return pair.Key;
            }
            return null;
        }

        /// <summary>The kind of what the player interacted with (multishop terminals belong to their shop).</summary>
        private static string KindOfTarget(GameObject target)
        {
            var terminal = target.GetComponent<ShopTerminalBehavior>();
            if (terminal && terminal.serverMultiShopController)
            {
                var shopKind = KindOf(terminal.serverMultiShopController.gameObject);
                if (shopKind != null) return shopKind;
            }
            return KindOf(target);
        }

        // ------------------------------------------------------------------ blocking

        private static GameObject DirectorCore_TrySpawnObject(On.RoR2.DirectorCore.orig_TrySpawnObject orig, DirectorCore self, DirectorSpawnRequest request)
        {
            if (Active && request?.spawnCard is InteractableSpawnCard card)
            {
                var kind = KindOfCard(card);
                if (IsLocked(kind))
                {
                    RefusedSpawns.TryGetValue(kind, out var attempts);
                    RefusedSpawns[kind] = attempts + 1;
                    return null;
                }
            }
            return orig(self, request);
        }

        /// <summary>
        /// Void Seed camps get few picks, so they drop locked kinds from their list instead of paying for
        /// them: a camp fills with whatever void interactables you have.
        /// </summary>
        private static WeightedSelection<DirectorCard> CampDirector_GenerateInteractableCardSelection(
            On.RoR2.CampDirector.orig_GenerateInteractableCardSelection orig, CampDirector self)
        {
            var selection = orig(self);
            if (!Active || selection == null) return selection;
            var removed = new List<string>();
            for (var i = selection.Count - 1; i >= 0; i--)
            {
                var kind = KindOfCard(selection.GetChoice(i).value?.GetSpawnCard());
                if (!IsLocked(kind)) continue;
                removed.Add(kind);
                selection.RemoveChoice(i);
            }
            Log.Info($"Interactable shuffle: Void Seed camp can spawn {selection.Count} kind(s)" +
                     (removed.Count > 0 ? $"; left out locked {string.Join(", ", removed.Distinct())}." : "."));
            return selection;
        }

        /// <summary>Every object in the scene that can be interacted with or names an interactable.</summary>
        private static HashSet<GameObject> InteractableObjects()
        {
            var result = new HashSet<GameObject>();
            foreach (var behaviour in UnityEngine.Object.FindObjectsOfType<MonoBehaviour>())
            {
                if (behaviour is IInteractable || behaviour is GenericDisplayNameProvider || behaviour is MultiShopController)
                    result.Add(behaviour.gameObject);
            }
            return result;
        }

        private static void Update()
        {
            if (Time.unscaledTime < _nextSweep || !Run.instance || !Stage.instance) return;
            _nextSweep = Time.unscaledTime + 3f;
            if (Active) Sweep(log: false);
        }

        /// <summary>Removes objects of locked kinds that are already in the scene (placed by the level, or spawned some other way).</summary>
        private static void Sweep(bool log)
        {
            if (!Active) return;
            var candidates = InteractableObjects();
            var removed = new List<string>();
            foreach (var go in candidates)
            {
                if (!go || Removed.Contains(go) || go.GetComponent<GenericPickupController>()) continue;
                var terminal = go.GetComponent<ShopTerminalBehavior>();
                var kind = terminal && terminal.serverMultiShopController ? KindOf(terminal.serverMultiShopController.gameObject) : KindOf(go);
                if (kind == null)
                {
                    NoteUnknown(go);
                    continue;
                }
                if (!IsLocked(kind))
                {
                    // Charging-zone kinds (the Ancient Sepulcher) count as used once their event starts.
                    var holdout = go.GetComponent<HoldoutZoneController>();
                    if (holdout && holdout.enabled && holdout.charge > 0f) RecordUse(kind);
                    continue;
                }
                removed.Add(kind);
                Removed.Add(go); // destruction happens at the end of the frame
                if (go.GetComponent<NetworkIdentity>()) NetworkServer.Destroy(go);
                else UnityEngine.Object.Destroy(go);
            }
            _blockedThisStage += removed.Count;
            if (removed.Count > 0 || log)
                Log.Info($"Interactable shuffle: removed {removed.Count} placed interactable(s) of locked kinds" +
                         (removed.Count > 0 ? $" ({string.Join(", ", removed.Distinct())})" : "") + $"; {_blockedThisStage} this stage.");
        }

        /// <summary>Logs interactables the seed doesn't know (once per token), to find kinds the catalog misses.</summary>
        private static void NoteUnknown(GameObject go)
        {
            var token = Dev.GameDataDump.InteractableToken(go);
            if (string.IsNullOrEmpty(token) || !UnknownTokens.Add(token)) return;
            Log.Debug($"Interactable shuffle: not a shuffled kind: {token} ({PrefabName(go)}).");
        }

        internal static IEnumerable<string> SeenUnknownTokens => UnknownTokens;

        // ------------------------------------------------------------------ first uses

        private static void OnInteraction(Interactor interactor, IInteractable interactable, GameObject target)
        {
            if (!Active || !target) return;
            var local = LocalUserManager.GetFirstLocalUser()?.cachedBody;
            if (!local || !interactor || interactor.gameObject != local.gameObject) return;
            RecordUse(KindOfTarget(target));
        }

        private static void VoidCampDeactivate_OnEnter(On.EntityStates.VoidCamp.Deactivate.orig_OnEnter orig, EntityStates.VoidCamp.Deactivate self)
        {
            orig(self);
            if (Active) RecordUse("VoidSeed");
        }

        private static void GongRung_OnEnter(On.EntityStates.Interactables.TrialGong.GongRungState.orig_OnEnter orig, EntityStates.Interactables.TrialGong.GongRungState self)
        {
            orig(self);
            if (Active) RecordUse("RitualGong");
        }

        private static void RecordUse(string kind)
        {
            if (kind == null || !Store.InteractableKinds.ContainsKey(kind) || !Store.UsedInteractables.Add(kind)) return;
            Store.Save();
            Log.Info($"First use of interactable {kind}.");
            FirstUse?.Invoke(kind);
        }

        /// <summary>Interactables standing in the current stage, by kind (or token when not shuffled), for ap_interactables.</summary>
        internal static IEnumerable<string> SceneCensus()
        {
            if (Store == null || Store.InteractableKinds.Count == 0 || !Stage.instance) return Enumerable.Empty<string>();
            var counts = new Dictionary<string, int>();
            foreach (var go in InteractableObjects())
            {
                if (go.GetComponent<ShopTerminalBehavior>() || go.GetComponent<GenericPickupController>()) continue;
                var name = KindOf(go) ?? Dev.GameDataDump.InteractableToken(go) ?? PrefabName(go);
                counts.TryGetValue(name, out var n);
                counts[name] = n + 1;
            }
            return counts.OrderBy(p => p.Key).Select(p => $"{p.Key} x{p.Value}");
        }

        /// <summary>For ap_interactables.</summary>
        internal static (List<string> Unlocked, List<string> Locked, List<string> Used) Describe()
        {
            var store = Store;
            if (store == null) return (new List<string>(), new List<string>(), new List<string>());
            var all = store.InteractableKinds.Keys.OrderBy(k => k).ToList();
            return (all.Where(store.UnlockedInteractables.Contains).ToList(), all.Where(k => !store.UnlockedInteractables.Contains(k)).ToList(),
                all.Where(store.UsedInteractables.Contains).ToList());
        }
    }
}
