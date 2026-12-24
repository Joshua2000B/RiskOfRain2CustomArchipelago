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
        /// <summary>Never locked; only its first use is a location (the normal Chest, lockboxes, Lunar Buds, ...).</summary>
        public bool Always;
    }
#pragma warning restore CS0649

    /// <summary>
    /// Interactable shuffle: every kind in the seed's list stays out of the game until its
    /// "Interactable: X" item arrives, and the first use of each kind is a location ("use:X").
    /// Kinds marked Always (the normal Chest, lockboxes, Lunar Buds, ...) are never locked, and kinds not
    /// in the list (portals, the teleporter, ...) are never touched.
    ///
    /// Spawns are blocked in two places: DirectorCore.TrySpawnObject, and objects already placed in the
    /// scene, which are swept away after the director runs and every few seconds after that. The scene
    /// director keeps locked kinds in its card list: it pays for a pick before trying to spawn it, so a
    /// refused spawn uses up the same credits the real interactable would have, and unlocked kinds keep
    /// their normal counts instead of filling the gap. Server side; in single player that is us.
    ///
    /// Placed objects are destroyed, except kinds the game's own systems keep a reference to (the
    /// Access Node: its mission switches every node off when a teleporter starts charging, and a
    /// destroyed one made that throw before the boss was set up). Those are moved far below the map
    /// and switched off, and come back where they were if their item arrives during the stage.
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

        /// <summary>Kinds hidden instead of destroyed (see the class summary).</summary>
        private static readonly HashSet<string> HiddenKinds = new HashSet<string>(StringComparer.Ordinal) { "AccessNode" };
        private const float HideDepth = 10000f;

        private sealed class HiddenObject
        {
            public string Kind;
            public GameObject Swept; // the object the sweep found (may be a child of Target)
            public Vector3 Position;
            public Quaternion Rotation;
            public bool WasActive;
        }

        private static readonly Dictionary<GameObject, HiddenObject> Hidden = new Dictionary<GameObject, HiddenObject>();

        internal static void Install()
        {
            // Per-stage bookkeeping resets before the director runs (Stage.onServerStageBegin comes later).
            SceneDirector.onPrePopulateSceneServer += _ =>
            {
                RefusedSpawns.Clear();
                Removed.Clear();
                Hidden.Clear();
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
            On.RoR2.MealPrepController.BeginCookingServer += MealPrep_BeginCookingServer;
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
            Unhide(kind);
            return true;
        }

        private static bool IsLocked(string kind) =>
            kind != null && !Store.InteractableKinds[kind].Always && !Store.UnlockedInteractables.Contains(kind);

        /// <summary>Whether this spawn card is of a kind the seed still locks (false when the shuffle is off).</summary>
        internal static bool CardLocked(SpawnCard card) =>
            card && Store != null && Store.InteractableKinds.Count > 0 && IsLocked(KindOfCard(card));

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
            KeepHidden();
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
                if (HiddenKinds.Contains(kind)) Hide(go, kind);
                else if (go.GetComponent<NetworkIdentity>()) NetworkServer.Destroy(go);
                else UnityEngine.Object.Destroy(go);
            }
            _blockedThisStage += removed.Count;
            if (removed.Count > 0 || log)
                Log.Info($"Interactable shuffle: removed or hid {removed.Count} placed interactable(s) of locked kinds" +
                         (removed.Count > 0 ? $" ({string.Join(", ", removed.Distinct())})" : "") + $"; {_blockedThisStage} this stage.");
        }

        /// <summary>The whole object to hide: an Access Node's own object when the sweep found a part of it.</summary>
        private static GameObject HideTarget(GameObject go)
        {
            foreach (var mission in UnityEngine.Object.FindObjectsOfType<AccessCodesMissionController>())
                foreach (var data in mission.nodes ?? Array.Empty<AccessCodesNodeData>())
                    if (data.node && go.transform.IsChildOf(data.node.transform))
                        return data.node;
            return go;
        }

        private static void Hide(GameObject go, string kind)
        {
            var target = HideTarget(go);
            if (Hidden.ContainsKey(target)) return;
            target.transform.GetPositionAndRotation(out var position, out var rotation);
            Hidden[target] = new HiddenObject { Kind = kind, Swept = go, Position = position, Rotation = rotation, WasActive = target.activeSelf };
            target.transform.position = position + Vector3.down * HideDepth;
            target.SetActive(false);
        }

        /// <summary>
        /// Hides again what the game brought back (the Access Node mission places and switches on its
        /// nodes when it starts); where it was put becomes the spot to restore.
        /// </summary>
        private static void KeepHidden()
        {
            foreach (var pair in Hidden)
            {
                if (!pair.Key || !pair.Key.activeSelf) continue;
                pair.Key.transform.GetPositionAndRotation(out var position, out var rotation);
                if (position.y > pair.Value.Position.y - HideDepth / 2f) // moved back up, not just switched on
                {
                    pair.Value.Position = position;
                    pair.Value.Rotation = rotation;
                }
                pair.Value.WasActive = true;
                pair.Key.transform.position = pair.Value.Position + Vector3.down * HideDepth;
                pair.Key.SetActive(false);
                Log.Debug($"Interactable shuffle: hid a {pair.Value.Kind} again.");
            }
        }

        /// <summary>Brings back this stage's hidden objects of a kind whose item just arrived.</summary>
        private static void Unhide(string kind)
        {
            var restored = 0;
            foreach (var pair in Hidden.Where(p => p.Value.Kind == kind).ToList())
            {
                Hidden.Remove(pair.Key);
                Removed.Remove(pair.Value.Swept);
                if (!pair.Key) continue;
                pair.Key.transform.SetPositionAndRotation(pair.Value.Position, pair.Value.Rotation);
                pair.Key.SetActive(pair.Value.WasActive);
                restored++;
            }
            if (restored > 0) Log.Info($"Interactable shuffle: {kind} unlocked; {restored} hidden on this stage brought back.");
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
            var kind = KindOfTarget(target);
            if (kind == ChefKind) return; // opening the menu isn't enough: crafting counts (MealPrep_BeginCookingServer)
            RecordUse(kind);
        }

        private const string ChefKind = "WanderingChef";

        /// <summary>Wandering CHEF counts as used once you craft something, whatever the recipe.</summary>
        private static void MealPrep_BeginCookingServer(On.RoR2.MealPrepController.orig_BeginCookingServer orig, MealPrepController self,
            Interactor activator, PickupIndex[] itemsToTake, PickupIndex reward, int count)
        {
            var body = activator ? activator.GetComponent<CharacterBody>() : null;
            // The game does nothing when you no longer hold the ingredients; ask before it takes them.
            var crafted = Active && body && body == LocalUserManager.GetFirstLocalUser()?.cachedBody && self.IsAffordable(itemsToTake, body);
            orig(self, activator, itemsToTake, reward, count);
            if (crafted) RecordUse(ChefKind);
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
            return (all.Where(k => !IsLocked(k)).ToList(), all.Where(IsLocked).ToList(),
                all.Where(store.UsedInteractables.Contains).ToList());
        }
    }
}
