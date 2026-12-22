using System;
using System.Collections.Generic;
using System.Linq;
using RoR2;
using ROR2Challenges.Interactables;
using ROR2Challenges.Progress;
using ROR2Challenges.Safety;
using UnityEngine;
using UnityEngine.Networking;

namespace ROR2Challenges.Gifts
{
    /// <summary>A received filler gift not handed out yet (kept in the progress file).</summary>
    internal sealed class PendingGift
    {
        public string Id;
        public string Name;
        public string From;
    }

    /// <summary>
    /// Filler gifts (M12, item payloads "gift:&lt;id&gt;"). Every gift received so far is handed out
    /// again at the start of each run (the starting gifts, from ProgressStore.GiftTotals); a gift
    /// received during a run also arrives at once. Outside a run a new gift just waits for the next
    /// run's starting gifts. Nothing drops until you're ready: 2 seconds after you first move, or 5
    /// seconds after you're out of the drop pod (spawn animations), whichever comes first.
    ///   common_items / uncommon_items / legendary_item / boss_item / lunar_item   one item dropped at
    ///       your feet, from the run's own drop lists (only unlocked items of enabled DLCs). No boss
    ///       items in this run: an uncommon instead. (common_items and uncommon_items were 5 and 2
    ///       items until 2026-12-20; the ids stayed.)
    ///   equipment   one equipment from the run's drop list (no lunar equipment)
    ///   elite_aspect one elite aspect of the run's DLCs (Ifrit's Distinction, ...)
    ///   gold        three small chests' worth at the current price
    ///   experience  two levels' worth from your current level (several: two levels each)
    ///   drone       a random common (tier 1) drone joins you, as if bought; no turrets. Only drones you
    ///       could buy yourself: unlocked, on a stage in reach (none: nothing)
    /// Server side, on the Archipelago profile only; in single player that is us.
    /// </summary>
    internal static class GiftGate
    {
        /// <summary>After the first move (a metre from where you came out), and the most to wait once out of the pod.</summary>
        private const float AfterMove = 2f;
        private const float AfterFree = 5f;
        private const float MoveDistance = 1f;
        private const int SmallChestCost = 25;

        private static readonly System.Random Rng = new System.Random();

        // Readiness of the current body (a new body each stage).
        private static CharacterBody _body;
        private static Vector3 _freeAt;
        private static float _freeTime = float.PositiveInfinity;
        private static float _moveTime = float.PositiveInfinity;
        private static bool _ready;

        /// <summary>This run's starting gifts (id -> count), until they're handed out.</summary>
        private static Dictionary<string, int> _startingGifts;

        internal static void Install()
        {
            Run.onRunStartGlobal += OnRunStart;
            Run.onRunDestroyGlobal += _ => _startingGifts = null;
            RoR2Application.onUpdate += Update;
        }

        private static ProgressStore Store => ProfileGuard.IsActive ? ProgressStore.For(ProfileGuard.ActiveProfile) : null;

        /// <summary>
        /// A newly received gift: queued to arrive now if you're in a run; otherwise the next run's
        /// starting gifts include it (GiftTotals).
        /// </summary>
        internal static void Receive(string id, string name, string from)
        {
            var store = Store;
            if (store == null) return;
            if (!Run.instance)
            {
                Log.Info($"Gift received: {name}{(from != null ? $" from {from}" : "")} (arrives with the next run's starting gifts).");
                return;
            }
            store.PendingGifts.Add(new PendingGift { Id = id, Name = name, From = from });
            store.Save();
            Log.Info($"Gift received: {name}{(from != null ? $" from {from}" : "")} (queued).");
        }

        /// <summary>The seed's gifts so far, from the full received-item list (ApConnection).</summary>
        internal static void SetTotals(Dictionary<string, int> totals)
        {
            var store = Store;
            if (store == null) return;
            if (store.GiftTotals.Count == totals.Count && totals.All(p => store.GiftTotals.TryGetValue(p.Key, out var n) && n == p.Value)) return;
            store.GiftTotals = new Dictionary<string, int>(totals, StringComparer.Ordinal);
            store.Save();
        }

        /// <summary>The drones in reach with the items received so far (ApConnection; null: not known for this seed).</summary>
        internal static void SetDrones(HashSet<string> cards)
        {
            var store = Store;
            if (store == null) return;
            if (cards == null ? store.GiftDrones == null : store.GiftDrones != null && store.GiftDrones.SetEquals(cards)) return;
            store.GiftDrones = cards;
            store.Save();
        }

        /// <summary>ap_dev_gift: one now (in a run) and one more in every run's starting gifts.</summary>
        internal static void DevGift(string id)
        {
            var store = Store;
            if (store == null) return;
            store.DevGiftTotals[id] = store.DevGiftTotals.TryGetValue(id, out var n) ? n + 1 : 1;
            store.Save();
            Receive(id, "Gift: " + id, "Tester");
        }

        internal static void DevClear()
        {
            var store = Store;
            if (store == null) return;
            store.DevGiftTotals.Clear();
            store.PendingGifts.Clear();
            store.Save();
        }

        private static void OnRunStart(Run run)
        {
            var store = Store;
            if (store == null || !NetworkServer.active) return;
            // Everything received so far, including gifts still waiting from the last run.
            _startingGifts = new Dictionary<string, int>(StringComparer.Ordinal);
            foreach (var pair in store.GiftTotals.Concat(store.DevGiftTotals))
                _startingGifts[pair.Key] = (_startingGifts.TryGetValue(pair.Key, out var n) ? n : 0) + pair.Value;
            if (store.PendingGifts.Count > 0)
            {
                store.PendingGifts.Clear();
                store.Save();
            }
            _body = null;
            if (_startingGifts.Count > 0) Log.Info($"Starting gifts: {Describe(_startingGifts)}.");
        }

        private static CharacterBody LocalBody => LocalUserManager.GetFirstLocalUser()?.cachedBody;

        /// <summary>The body has spawned and moved (or had time to), so drops won't land in a pod or an animation.</summary>
        private static bool Ready(CharacterBody body)
        {
            if (body != _body)
            {
                _body = body;
                _freeTime = _moveTime = float.PositiveInfinity;
                _ready = false;
            }
            if (_ready) return true;
            var now = Time.time;
            if (body.currentVehicle)
            {
                _freeTime = float.PositiveInfinity;
                return false;
            }
            if (float.IsPositiveInfinity(_freeTime))
            {
                _freeTime = now;
                _freeAt = body.footPosition;
            }
            if (float.IsPositiveInfinity(_moveTime) && Vector3.ProjectOnPlane(body.footPosition - _freeAt, Vector3.up).magnitude >= MoveDistance)
                _moveTime = now;
            _ready = now - _moveTime >= AfterMove || now - _freeTime >= AfterFree;
            return _ready;
        }

        private static void Update()
        {
            var store = Store;
            if (store == null || (store.PendingGifts.Count == 0 && _startingGifts == null)) return;
            var body = LocalBody;
            if (!Run.instance || !NetworkServer.active || !Stage.instance
                || !body || !body.healthComponent.alive || !body.master || !Ready(body)) return;

            if (_startingGifts != null)
            {
                var gifts = _startingGifts;
                _startingGifts = null;
                if (gifts.Count > 0) GiveStarting(gifts, body);
                return;
            }

            var gift = store.PendingGifts[0];
            store.PendingGifts.RemoveAt(0);
            store.Save();
            try
            {
                var what = Give(new[] { gift.Id }, body);
                Notify.Chat($"<color=#7cff9a>{gift.Name}</color>{(gift.From != null ? $" from {gift.From}" : "")}: {what}");
            }
            catch (Exception e)
            {
                Log.Error($"Gift {gift.Id} failed: {e}");
            }
        }

        private static void GiveStarting(Dictionary<string, int> gifts, CharacterBody body)
        {
            try
            {
                var ids = gifts.OrderBy(p => p.Key, StringComparer.Ordinal).SelectMany(p => Enumerable.Repeat(p.Key, p.Value)).ToList();
                var what = Give(ids, body);
                Notify.Chat($"<color=#7cff9a>Starting gifts</color> ({ids.Count}): {what}");
            }
            catch (Exception e)
            {
                Log.Error($"Starting gifts failed: {e}");
            }
        }

        private static string Describe(Dictionary<string, int> gifts) =>
            string.Join(", ", gifts.OrderBy(p => p.Key, StringComparer.Ordinal).Select(p => $"{p.Key} x{p.Value}"));

        /// <summary>
        /// Hands gifts out: every pickup in one fan of droplets, then gold, experience and drones.
        /// Returns what it gave, for the chat line.
        /// </summary>
        internal static string Give(IEnumerable<string> ids, CharacterBody body)
        {
            var run = Run.instance;
            var pickups = new List<PickupIndex>();
            var given = new List<string>();
            uint gold = 0;
            var levels = 0;
            foreach (var id in ids)
            {
                switch (id)
                {
                    case "common_items":
                        Pick(pickups, given, run.availableTier1DropList);
                        break;
                    case "uncommon_items":
                        Pick(pickups, given, run.availableTier2DropList);
                        break;
                    case "legendary_item":
                        Pick(pickups, given, run.availableTier3DropList);
                        break;
                    case "boss_item":
                        Pick(pickups, given, run.availableBossDropList.Count > 0 ? run.availableBossDropList : run.availableTier2DropList);
                        break;
                    case "lunar_item":
                        Pick(pickups, given, run.availableLunarItemDropList);
                        break;
                    case "equipment":
                        Pick(pickups, given, run.availableEquipmentDropList);
                        break;
                    case "elite_aspect":
                        Pick(pickups, given, EliteAspects());
                        break;
                    case "gold":
                        gold += (uint)(3 * run.GetDifficultyScaledCost(SmallChestCost));
                        break;
                    case "experience":
                        levels += 2;
                        break;
                    case "drone":
                        given.Add(SummonDrone(body));
                        break;
                    default:
                        Log.Warning($"Unknown gift {id}.");
                        given.Add("nothing (unknown gift)");
                        break;
                }
            }
            DropPickups(body, pickups);
            if (gold > 0)
            {
                body.master.GiveMoney(gold, bypassStatManager: false);
                given.Add($"${gold}");
            }
            if (levels > 0) given.Add($"{GiveExperience(body, levels)} experience");
            return given.Count > 0 ? string.Join(", ", given) : "nothing";
        }

        private static void Pick(List<PickupIndex> pickups, List<string> given, List<PickupIndex> pool)
        {
            if (pool.Count == 0)
            {
                given.Add("nothing (no items of that kind are available)");
                return;
            }
            var pick = pool[Rng.Next(pool.Count)];
            pickups.Add(pick);
            given.Add(Language.GetString(PickupCatalog.GetPickupDef(pick)?.nameToken ?? "?"));
        }

        /// <summary>The aspects of the run's elite types (the Elites of RoR2Content and each DLC's content).</summary>
        internal static List<PickupIndex> EliteAspects()
        {
            var aspects = new List<PickupIndex>();
            foreach (var content in new[] { "RoR2Content", "DLC1Content", "DLC2Content", "DLC3Content", "DLC4Content" })
            {
                var type = typeof(RoR2Content).Assembly.GetType($"RoR2.{content}+Elites");
                if (type == null) continue;
                foreach (var field in type.GetFields())
                {
                    if (!(field.GetValue(null) is EliteDef def) || !def.eliteEquipmentDef || !def.IsAvailable()) continue;
                    var pickup = PickupCatalog.FindPickupIndex(def.eliteEquipmentDef.equipmentIndex);
                    if (pickup.isValid && !aspects.Contains(pickup)) aspects.Add(pickup);
                }
            }
            return aspects;
        }

        private static void DropPickups(CharacterBody body, List<PickupIndex> picks)
        {
            if (picks.Count == 0) return;
            // A fan of droplets above you, as a multi-item chest drops them; wider and higher for more.
            var up = Vector3.up * (picks.Count > 8 ? 25f : 20f);
            var forward = body.inputBank ? Vector3.ProjectOnPlane(body.inputBank.aimDirection, Vector3.up).normalized : body.transform.forward;
            if (forward == Vector3.zero) forward = Vector3.forward;
            var spread = Quaternion.AngleAxis(360f / picks.Count, Vector3.up);
            var direction = forward * (picks.Count > 8 ? 9f : 6f);
            foreach (var pick in picks)
            {
                PickupDropletController.CreatePickupDroplet(new UniquePickup { pickupIndex = pick }, body.corePosition + Vector3.up * 1.5f, up + direction, isDuplicated: false);
                direction = spread * direction;
            }
        }

        /// <summary>Enough experience for this many levels from the current one, as one orb.</summary>
        private static ulong GiveExperience(CharacterBody body, int levels)
        {
            var team = TeamManager.instance;
            var level = team.GetTeamLevel(TeamIndex.Player);
            var amount = TeamManager.GetExperienceForLevel(level + (uint)levels) - TeamManager.GetExperienceForLevel(level);
            if (ExperienceManager.instance) ExperienceManager.instance.AwardExperience(body.corePosition, body, amount);
            else team.GiveTeamExperience(TeamIndex.Player, amount);
            return amount;
        }

        /// <summary>The common drones of this run's DLCs (no turrets: they would stay where you stood).</summary>
        internal static List<DroneDef> CommonDrones() =>
            DroneCatalog.allDroneDefs.Where(d => d && d.tier == ItemTier.Tier1 && d.masterPrefab && d.bodyPrefab
                                                 && !d.bodyPrefab.name.Contains("Turret")
                                                 && (!d.requiredExpansion || Run.instance.IsExpansionEnabled(d.requiredExpansion)))
                .ToList();

        /// <summary>The common drones you could buy: unlocked, and on a stage in reach (seeds without that data: unlocked).</summary>
        internal static List<DroneDef> BuyableDrones()
        {
            var reachable = Store?.GiftDrones;
            return CommonDrones().Where(d => d.droneBrokenSpawnCard && !InteractableGate.CardLocked(d.droneBrokenSpawnCard)
                                             && (reachable == null || reachable.Contains(d.droneBrokenSpawnCard.name))).ToList();
        }

        private static string SummonDrone(CharacterBody body)
        {
            var drones = BuyableDrones();
            if (drones.Count == 0) return "no drone (none unlocked on a stage you can reach)";
            var drone = drones[Rng.Next(drones.Count)];
            var master = new MasterSummon
            {
                masterPrefab = drone.masterPrefab,
                position = body.corePosition + Vector3.up * 3f,
                rotation = body.transform.rotation,
                summonerBodyObject = body.gameObject,
                ignoreTeamMemberLimit = true,
                useAmbientLevel = true,
            }.Perform();
            return master ? Language.GetString(drone.nameToken) : "nothing (the drone couldn't be summoned)";
        }
    }
}
