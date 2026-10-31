using System;
using System.Collections.Generic;
using System.Linq;
using RoR2;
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
    /// Filler gifts (M12, item payloads "gift:&lt;id&gt;"). A received gift is queued and handed out as
    /// soon as you're alive in a stage of a run, 2 seconds into it at the earliest; outside a run it
    /// waits. Each is given once (the received-item index, as with Lunar Coins and traps).
    ///   common_items / uncommon_items / legendary_item / boss_item   5 / 2 / 1 / 1 items dropped at your
    ///       feet, from the run's own drop lists (only unlocked items of enabled DLCs). No boss items
    ///       in this run: an uncommon instead.
    ///   gold        three small chests' worth at the current price
    ///   experience  about two levels' worth from your current level
    ///   drone       a random common (tier 1) drone of an enabled DLC joins you, as if bought; no turrets
    /// Server side, on the Archipelago profile only; in single player that is us.
    /// </summary>
    internal static class GiftGate
    {
        private const float StageGrace = 2f;
        private const int SmallChestCost = 25;

        private static readonly System.Random Rng = new System.Random();
        private static float _stageStart = float.PositiveInfinity;

        internal static void Install()
        {
            Stage.onStageStartGlobal += _ => _stageStart = Time.time;
            RoR2Application.onUpdate += Update;
        }

        private static ProgressStore Store => ProfileGuard.IsActive ? ProgressStore.For(ProfileGuard.ActiveProfile) : null;

        /// <summary>Queues a newly received gift.</summary>
        internal static void Receive(string id, string name, string from)
        {
            var store = Store;
            if (store == null) return;
            store.PendingGifts.Add(new PendingGift { Id = id, Name = name, From = from });
            store.Save();
            Log.Info($"Gift received: {name}{(from != null ? $" from {from}" : "")} (queued).");
        }

        private static CharacterBody LocalBody => LocalUserManager.GetFirstLocalUser()?.cachedBody;

        private static void Update()
        {
            var store = Store;
            if (store == null || store.PendingGifts.Count == 0) return;
            var body = LocalBody;
            if (!Run.instance || !NetworkServer.active || !Stage.instance || Time.time - _stageStart < StageGrace
                || !body || !body.healthComponent.alive || !body.master) return;

            var gift = store.PendingGifts[0];
            store.PendingGifts.RemoveAt(0);
            store.Save();
            try
            {
                var what = Give(gift.Id, body);
                Notify.Chat($"<color=#7cff9a>{gift.Name}</color>{(gift.From != null ? $" from {gift.From}" : "")}: {what}");
            }
            catch (Exception e)
            {
                Log.Error($"Gift {gift.Id} failed: {e}");
            }
        }

        /// <summary>Hands a gift out; returns what it gave, for the log.</summary>
        internal static string Give(string id, CharacterBody body)
        {
            var run = Run.instance;
            switch (id)
            {
                case "common_items":
                    return DropItems(body, run.availableTier1DropList, 5);
                case "uncommon_items":
                    return DropItems(body, run.availableTier2DropList, 2);
                case "legendary_item":
                    return DropItems(body, run.availableTier3DropList, 1);
                case "boss_item":
                    return DropItems(body, run.availableBossDropList.Count > 0 ? run.availableBossDropList : run.availableTier2DropList, 1);
                case "gold":
                    var gold = (uint)(3 * run.GetDifficultyScaledCost(SmallChestCost));
                    body.master.GiveMoney(gold, bypassStatManager: false);
                    return $"${gold}";
                case "experience":
                    return GiveExperience(body);
                case "drone":
                    return SummonDrone(body);
                default:
                    Log.Warning($"Unknown gift {id}.");
                    return "nothing (unknown gift)";
            }
        }

        private static string DropItems(CharacterBody body, List<PickupIndex> pool, int count)
        {
            if (pool.Count == 0) return "nothing (no items of that kind are available)";
            var picks = Enumerable.Range(0, count).Select(_ => pool[Rng.Next(pool.Count)]).ToList();
            // A fan of droplets above you, as a multi-item chest drops them.
            var up = Vector3.up * 20f;
            var forward = body.inputBank ? Vector3.ProjectOnPlane(body.inputBank.aimDirection, Vector3.up).normalized : body.transform.forward;
            if (forward == Vector3.zero) forward = Vector3.forward;
            var spread = Quaternion.AngleAxis(360f / picks.Count, Vector3.up);
            var direction = forward * 6f;
            foreach (var pick in picks)
            {
                PickupDropletController.CreatePickupDroplet(new UniquePickup { pickupIndex = pick }, body.corePosition + Vector3.up * 1.5f, up + direction, isDuplicated: false);
                direction = spread * direction;
            }
            return string.Join(", ", picks.Select(p => Language.GetString(PickupCatalog.GetPickupDef(p)?.nameToken ?? "?")));
        }

        private static string GiveExperience(CharacterBody body)
        {
            var team = TeamManager.instance;
            var level = team.GetTeamLevel(TeamIndex.Player);
            var amount = TeamManager.GetExperienceForLevel(level + 2) - TeamManager.GetExperienceForLevel(level);
            if (ExperienceManager.instance) ExperienceManager.instance.AwardExperience(body.corePosition, body, amount);
            else team.GiveTeamExperience(TeamIndex.Player, amount);
            return $"{amount} experience";
        }

        /// <summary>The common drones of this run's DLCs (no turrets: they would stay where you stood).</summary>
        internal static List<DroneDef> CommonDrones() =>
            DroneCatalog.allDroneDefs.Where(d => d && d.tier == ItemTier.Tier1 && d.masterPrefab && d.bodyPrefab
                                                 && !d.bodyPrefab.name.Contains("Turret")
                                                 && (!d.requiredExpansion || Run.instance.IsExpansionEnabled(d.requiredExpansion)))
                .ToList();

        private static string SummonDrone(CharacterBody body)
        {
            var drones = CommonDrones();
            if (drones.Count == 0) return "nothing (no common drones)";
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
