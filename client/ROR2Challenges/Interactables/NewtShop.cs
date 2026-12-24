using System;
using System.Collections.Generic;
using System.Linq;
using RoR2;
using ROR2Challenges.Connection;
using ROR2Challenges.Progress;
using ROR2Challenges.Safety;
using ROR2Challenges.UI;
using TMPro;
using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.Networking;

namespace ROR2Challenges.Interactables
{
    /// <summary>One stand (slot data "newt_shop"): its scene, its number there and its price.</summary>
#pragma warning disable CS0649 // Filled from JSON.
    internal sealed class ShopStand
    {
        public string Scene;
        public int Stand;
        public string Price; // lunar_coins, hexes or key_item
        public int Cost;
    }

    /// <summary>
    /// Where a stand is. In the Winnowings it is relative to their final platform, which is the same in all three.
    /// </summary>
    internal sealed class ShopPlace
    {
        public float X, Y, Z;
        public float Turn; // degrees around the up axis; the price side faces +x at 0

        public ShopPlace(float x, float y, float z, float turn)
        {
            X = x;
            Y = y;
            Z = z;
            Turn = turn;
        }

        /// <summary>The place of a point in the world; platform is null outside the Winnowings.</summary>
        internal static ShopPlace At(Vector3 position, float turn, Transform platform)
        {
            if (platform)
            {
                position = platform.InverseTransformPoint(position);
                turn -= platform.eulerAngles.y;
            }
            return new ShopPlace(Round(position.x), Round(position.y), Round(position.z), Mathf.Round(Mathf.DeltaAngle(0f, turn)));
        }

        internal Vector3 Position(Transform platform) => platform ? platform.TransformPoint(new Vector3(X, Y, Z)) : new Vector3(X, Y, Z);

        internal Quaternion Rotation(Transform platform) => Quaternion.Euler(0f, Turn + (platform ? platform.eulerAngles.y : 0f), 0f);

        public override string ToString() => $"({X}, {Y}, {Z}) turn {Turn}";

        private static float Round(float value) => Mathf.Round(value * 100f) / 100f;
    }

    /// <summary>What a stand sells, as the server told us.</summary>
    internal sealed class ShopWare
    {
        public string Item;
        public string Receiver; // null: you
        public long ItemId;
        public bool Progression;
    }
#pragma warning restore CS0649

    /// <summary>
    /// Newt Shop checks (user, 2026-12-24): stands of the Newt that sell a check each, in the Bazaar Between Time
    /// (Lunar Coins), the Computational Exchange (a key item) and at the end of the Winnowings (hexes). A stand
    /// shows what it sells and for whom; once bought it stays empty. The stand is the game's own unfinished one
    /// (BlueprintStation), without the part that sold blueprints. Server side, like the interactable shuffle.
    /// </summary>
    internal static class NewtShop
    {
        /// <summary>Where the stands are, by scene. Heights are rough: stands go down to the floor.</summary>
        private static readonly Dictionary<string, ShopPlace[]> Places = new Dictionary<string, ShopPlace[]>
        {
            // On the left as you come in, before the lunar shop.
            ["bazaar"] = new[] { new ShopPlace(-80f, -26.2f, -20f, 180f), new ShopPlace(-80f, -26.2f, -24.2f, 180f), new ShopPlace(-80f, -26.2f, -28.4f, 180f) },
            // Wandering CHEF's platform, along its edge.
            ["computationalexchange"] = new[] { new ShopPlace(33.3f, 30f, -198.9f, 0f), new ShopPlace(33.3f, 30f, -202f, 0f), new ShopPlace(33.3f, 30f, -205.1f, 0f) },
            // Beside the hand in the middle, facing it.
            ["soul1"] = new[] { FinalPlace },
            ["sad1"] = new[] { FinalPlace },
            ["surv2"] = new[] { FinalPlace },
        };

        private static ShopPlace FinalPlace => new ShopPlace(2f, -1.8f, -14f, -90f);

        private const string FinalPlatform = "PostTrialIsland";
        internal const string StandAddress = "RoR2/Junk/BlueprintStation.prefab";
        private const float RefreshEvery = 0.5f;
        internal const float StandSize = 0.6f;    // of the game's stand, which is six metres high
        internal const float LabelHeight = 4.85f; // metres above the floor: over the glass
        private const float LabelWidth = 3.1f;   // longer names wrap; the closest stands are this far apart
        internal const float LabelSize = 0.45f;   // of a price
        private const float IconHeight = 0.9f;
        private const int InFrontQueue = 4100;   // after the shimmer of the Bazaar's ice (4000), which would hide it

        private sealed class Stand
        {
            public string Key;
            public PurchaseInteraction Purchase;
            public TextMeshPro Label;
            public SpriteRenderer Icon;
            public GameObject Glass; // gone once bought
            public GameObject Effect;
            public string Sound;
            public string Shown; // what the label says now
        }

        private static readonly List<Stand> Stands = new List<Stand>();
        private static GameObject _spawnedFor; // the stage object, so a stage gets its stands once
        private static float _nextRefresh;

        /// <summary>The price of one key item: any of the seed's, the first one you have.</summary>
        private static readonly CostTypeDef KeyItemPrice = new CostTypeDef
        {
            name = "ArchipelagoKeyItem",
            colorIndex = ColorCatalog.ColorIndex.KeyItem,
            buildCostString = (def, context) => context.stringBuilder.Append("1 Key Item"),
            isAffordable = (def, context) => FindKey(InventoryOf(context.activator)) != null,
            payCost = (context, results) =>
            {
                var key = FindKey(context.activatorInventory);
                if (key != null && key.Value.TryTransform(context.activatorInventory, out var taken))
                    results.AddTakenItemsFromTransformation(in taken);
            },
        };

        /// <summary>A stand was bought from for the first time (location key).</summary>
        internal static event Action<string> Bought;

        private static ProgressStore Store => ProfileGuard.IsActive ? ProgressStore.For(ProfileGuard.ActiveProfile) : null;

        internal static void Install()
        {
            CostTypeCatalog.modHelper.getAdditionalEntries += entries => entries.Add(KeyItemPrice);
            RoR2Application.onUpdate += Update;
            RoR2Application.onLateUpdate += FaceCamera;
        }

        /// <summary>From the slot data on connect (kept for offline runs); empty when the option is off.</summary>
        internal static void Configure(Dictionary<string, ShopStand> stands, List<string> keyItems)
        {
            var store = Store;
            if (store == null) return;
            store.ShopStands = stands;
            store.KeyItems = keyItems;
            store.Save();
        }

        /// <summary>What the stands sell, from the server.</summary>
        internal static void SetWares(Dictionary<string, ShopWare> wares)
        {
            var store = Store;
            if (store == null) return;
            store.ShopWares = wares;
            store.Save();
            Log.Info($"Newt Shop: {string.Join("; ", wares.Select(p => $"{p.Key} sells {Describe(p.Value)}"))}.");
        }

        // ------------------------------------------------------------------ key items

        private static Inventory InventoryOf(Interactor activator)
        {
            var body = activator ? activator.GetComponent<CharacterBody>() : null;
            return body ? body.inventory : null;
        }

        /// <summary>Taking one key item, the way the game's own item prices do, or null without one.</summary>
        private static Inventory.ItemTransformation? FindKey(Inventory inventory)
        {
            if (!inventory || Store == null) return null;
            foreach (var name in Store.KeyItems)
            {
                var item = ItemCatalog.FindItemIndex(name);
                if (item == ItemIndex.None) continue;
                var take = new Inventory.ItemTransformation
                {
                    allowWhenDisabled = false,
                    minToTransform = 1,
                    maxToTransform = 1,
                    originalItemIndex = item,
                    newItemIndex = ItemIndex.None,
                    transformationType = ItemTransformationTypeIndex.None,
                };
                if (take.CanTake(inventory).HasValue) return take;
            }
            return null;
        }

        // ------------------------------------------------------------------ stands

        private static void Update()
        {
            if (Time.unscaledTime < _nextRefresh) return;
            _nextRefresh = Time.unscaledTime + RefreshEvery;
            Stands.RemoveAll(s => !s.Purchase);
            var store = Store;
            if (store == null || !NetworkServer.active || !Run.instance || !Stage.instance || store.ShopStands.Count == 0) return;
            if (_spawnedFor != Stage.instance.gameObject) Spawn(store);
            foreach (var stand in Stands) Refresh(store, stand);
        }

        private static void Spawn(ProgressStore store)
        {
            var scene = Stage.instance.sceneDef ? Stage.instance.sceneDef.cachedName : null;
            var here = store.ShopStands.Where(p => p.Value.Scene == scene).OrderBy(p => p.Value.Stand).ToList();
            if (here.Count == 0 || !Places.TryGetValue(scene, out var places))
            {
                _spawnedFor = Stage.instance.gameObject;
                return;
            }
            var platform = Platform(scene);
            if (!platform && IsWinnowing(scene)) return;
            _spawnedFor = Stage.instance.gameObject;
            var prefab = Addressables.LoadAssetAsync<GameObject>(StandAddress).WaitForCompletion();
            if (!prefab)
            {
                Log.Error("Newt Shop: the game's stand is missing; no stands on this stage.");
                return;
            }
            foreach (var pair in here)
            {
                if (pair.Value.Stand > places.Length) continue;
                var place = places[pair.Value.Stand - 1];
                var position = place.Position(platform);
                if (FindFloor(position, out var floor)) position = floor;
                Stands.Add(Build(pair.Key, pair.Value, prefab, position, place.Rotation(platform)));
                Log.Info($"Newt Shop: {pair.Key} at {position}{(Done(pair.Key) ? ", bought already" : "")}.");
            }
        }

        internal static bool IsWinnowing(string scene) => scene == "soul1" || scene == "sad1" || scene == "surv2";

        /// <summary>A Winnowing's final platform; null elsewhere, or before it is there.</summary>
        internal static Transform Platform(string scene) => !IsWinnowing(scene) ? null
            : UnityEngine.Object.FindObjectsOfType<RoR2.Networking.NetworkChildActivation>().FirstOrDefault(o => o.name == FinalPlatform)?.transform;

        /// <summary>The floor at most four metres below a point.</summary>
        internal static bool FindFloor(Vector3 position, out Vector3 floor)
        {
            var found = Physics.Raycast(position + Vector3.up * 2f, Vector3.down, out var hit, 6f, LayerIndex.world.mask, QueryTriggerInteraction.Ignore);
            floor = hit.point;
            return found;
        }

        /// <summary>How many stands the shop has in an environment.</summary>
        internal static int StandsOn(string scene) => Places.TryGetValue(scene, out var places) ? places.Length : 0;

        private static Stand Build(string key, ShopStand spec, GameObject prefab, Vector3 position, Quaternion rotation)
        {
            var go = UnityEngine.Object.Instantiate(prefab, position, rotation);
            go.name = "NewtShopStand";
            go.transform.localScale = Vector3.one * StandSize;
            // The part that sold blueprints: it would set its own price and hand out an unlock.
            var blueprints = go.GetComponent<BlueprintTerminal>();
            var stand = new Stand
            {
                Key = key, Purchase = go.GetComponent<PurchaseInteraction>(),
                Glass = blueprints.displayBaseTransform.gameObject, Effect = blueprints.unlockEffect, Sound = blueprints.unlockSoundString,
            };
            UnityEngine.Object.DestroyImmediate(blueprints);

            var purchase = stand.Purchase;
#pragma warning disable CS0618 // The stand's own listener belongs to the part removed above.
            purchase.onPurchase = new PurchaseEvent();
#pragma warning restore CS0618
            purchase.onDetailedPurchaseServer = new DetailedPurchaseEvent();
            purchase.onDetailedPurchaseServer.AddListener((context, results) => Buy(key));
            purchase.costType = spec.Price == "hexes" ? CostTypeIndex.Hex : spec.Price == "key_item" ? KeyItemPrice.costTypeIndex : CostTypeIndex.LunarCoin;
            purchase.cost = spec.Cost;
            purchase.available = !Done(key);
            purchase.requiredUnlockable = "";

            var projector = go.GetComponent<RoR2.Hologram.HologramProjector>();
            if (projector && projector.hologramPivot) projector.hologramPivot.localScale /= StandSize; // prices are the same size everywhere
            stand.Label = WorldLabel.Create("NewtShopLabel", go.transform, LabelSize);
            if (stand.Label)
            {
                var rect = stand.Label.rectTransform;
                rect.sizeDelta = new Vector2(LabelWidth, 1f) / LabelSize;
                rect.pivot = new Vector2(0.5f, 0f);
                stand.Label.enableWordWrapping = true;
                stand.Label.transform.position = position + Vector3.up * LabelHeight;
                stand.Label.fontMaterial.renderQueue = InFrontQueue;
            }
            var icon = new GameObject("NewtShopIcon");
            icon.transform.SetParent(go.transform, false);
            icon.transform.position = stand.Glass.transform.position + Vector3.up * 0.2f; // the middle of the glass
            stand.Icon = icon.AddComponent<SpriteRenderer>();
            stand.Icon.material.renderQueue = InFrontQueue;
            NetworkServer.Spawn(go);
            return stand;
        }

        /// <summary>Keeps a stand's text and icon right: the server's answer may come late, and a check can be collected.</summary>
        private static void Refresh(ProgressStore store, Stand stand)
        {
            var done = Done(stand.Key);
            var known = store.ShopWares.TryGetValue(stand.Key, out var ware);
            var text = done ? "" : known ? Describe(ware) : "Archipelago item";
            if (text == stand.Shown) return;
            stand.Shown = text;
            stand.Purchase.NetworkdisplayNameToken = done ? "Newt Shop (sold out)" : $"Newt Shop: {text}";
            stand.Purchase.NetworkcontextToken = $"Buy {text}";
            if (stand.Purchase.available == done) stand.Purchase.SetAvailable(!done);
            if (stand.Label)
            {
                stand.Label.gameObject.SetActive(!done);
                stand.Label.text = !known ? text
                    : $"<color={(ware.Progression ? "#c47cff" : "#ffffff")}>{ware.Item}</color>\n<size=65%><color=#d8d8d8>for {ware.Receiver ?? "you"}</color></size>";
            }
            stand.Icon.gameObject.SetActive(!done);
            stand.Glass.SetActive(!done);
            var sprite = done ? null : known && ware.Receiver == null ? ItemIcons.Load(ApConnection.Payload(ware.ItemId)) : ItemIcons.Archipelago;
            stand.Icon.sprite = sprite;
            if (sprite) stand.Icon.transform.localScale = Vector3.one * IconHeight / Mathf.Max(0.01f, sprite.bounds.size.y) / stand.Purchase.transform.lossyScale.x;
        }

        private static void FaceCamera()
        {
            if (Stands.Count == 0) return;
            var camera = WorldLabel.Camera();
            if (!camera) return;
            foreach (var stand in Stands)
            {
                if (!stand.Purchase || !stand.Purchase.available) continue;
                if (stand.Label) WorldLabel.Face(stand.Label.transform, camera);
                WorldLabel.Face(stand.Icon.transform, camera);
            }
        }

        private static void Buy(string key)
        {
            var store = Store;
            if (store == null || !store.BoughtStands.Add(key)) return;
            store.Save();
            Log.Info($"Newt Shop: bought {key}.");
            if (!ApConnection.IsConnected) Notify.Chat("Bought. It is sent when you connect to Archipelago again.");
            Bought?.Invoke(key);
            foreach (var stand in Stands.Where(s => s.Purchase && s.Key == key))
            {
                if (stand.Effect) EffectManager.SpawnEffect(stand.Effect, new EffectData { origin = stand.Purchase.transform.position }, transmit: true);
                if (!string.IsNullOrEmpty(stand.Sound)) Util.PlaySound(stand.Sound, stand.Purchase.gameObject);
                Refresh(store, stand);
            }
        }

        private static bool Done(string key) =>
            Store.BoughtStands.Contains(key)
            || (ApConnection.LocationIds.TryGetValue(key, out var id) && ApConnection.IsChecked(id));

        // ------------------------------------------------------------------ for the tracker and dev commands

        private static string Describe(ShopWare ware) => $"{ware.Item} for {ware.Receiver ?? "you"}";

        /// <summary>Whether a stand is on this scene.</summary>
        internal static bool OnScene(string key, string scene) =>
            Store is ProgressStore store && store.ShopStands.TryGetValue(key, out var stand) && stand.Scene == scene;

        /// <summary>"Hookshot for Player2 (5 Lunar Coins)", for the tracker.</summary>
        internal static string Description(string key)
        {
            var store = Store;
            if (store == null || !store.ShopStands.TryGetValue(key, out var stand)) return null;
            var price = stand.Price == "hexes" ? $"{stand.Cost} Hexes" : stand.Price == "key_item" ? "1 key item" : $"{stand.Cost} Lunar Coins";
            return store.ShopWares.TryGetValue(key, out var ware) ? $"{Describe(ware)} ({price})" : price;
        }

        internal static IEnumerable<string> Status()
        {
            var store = Store;
            if (store == null) yield break;
            foreach (var pair in store.ShopStands)
                yield return $"{pair.Key}: {Description(pair.Key)}{(Done(pair.Key) ? ", bought" : "")}";
            foreach (var stand in Stands.Where(s => s.Purchase))
                yield return $"here: {stand.Key} at {stand.Purchase.transform.position}, available {stand.Purchase.available}, price {stand.Purchase.costType} {stand.Purchase.cost}, text \"{stand.Purchase.GetDisplayName()}\"";
        }

        /// <summary>Dev: buys from a stand here as the local player, paying its price.</summary>
        internal static string DevBuy(int number)
        {
            var stand = Stands.Where(s => s.Purchase).ElementAtOrDefault(number - 1);
            var body = LocalUserManager.GetFirstLocalUser()?.cachedBody;
            if (stand == null || !body) return "no such stand here";
            var interactor = body.GetComponent<Interactor>();
            var before = $"{stand.Purchase.GetInteractability(interactor)}, \"{stand.Purchase.GetContextString(interactor)}\"";
            interactor.AttemptInteraction(stand.Purchase.gameObject);
            return $"{before}; bought now: {Done(stand.Key)}";
        }
    }
}
