using System.Collections.Generic;
using System.Linq;
using RoR2;
using ROR2Challenges.Safety;
using ROR2Challenges.Unlocks;
using UnityEngine;
using UnityEngine.Networking;

namespace ROR2Challenges.Dev
{
    /// <summary>ap_dev_items: checks the item randomization gate (unattended tests).</summary>
    internal static class ItemDevCommands
    {
        [ConCommand(commandName = "ap_dev_items", flags = ConVarFlags.None,
            helpText = "Archipelago Challenges (dev): item randomization. ap_dev_items [status|sample|lock <names or tiers>|unlock <names or tiers>]. " +
                       "status: locked count and the run's lists; sample: draw from every loaded drop table and report locked draws; " +
                       "lock/unlock: internal item or equipment names, or a tier (Tier1, Tier2, Tier3, Lunar, Equipment, ...), 'keep:N' keeps the first N of each tier unlocked.")]
        private static void CCDevItems(ConCommandArgs args)
        {
            if (!ProfileGuard.IsActive)
            {
                Debug.Log("[AP] ap_dev_items: needs the Archipelago profile.");
                return;
            }
            var mode = args.Count > 0 ? args.GetArgString(0) : "status";
            var rest = Enumerable.Range(1, System.Math.Max(0, args.Count - 1)).Select(args.GetArgString).ToList();
            switch (mode)
            {
                case "status": Status(); break;
                case "sample": Sample(); break;
                case "lock":
                case "unlock":
                    var names = Expand(rest);
                    var changed = ItemPoolGate.DevSet(names, mode == "unlock");
                    Log.Info($"[items] {mode}: {changed} of {names.Count} changed.");
                    if (Run.instance && NetworkServer.active) ItemPoolGate.RefreshRun();
                    Status();
                    break;
                default: Debug.Log("[AP] ap_dev_items: unknown mode " + mode); break;
            }
        }

        /// <summary>Names, or tiers (every droppable item of the tier; "keep:N" spares the first N of each).</summary>
        private static List<string> Expand(List<string> args)
        {
            var keep = 0;
            var names = new List<string>();
            foreach (var arg in args.Where(a => a.StartsWith("keep:")))
                int.TryParse(arg.Substring(5), out keep);
            foreach (var arg in args.Where(a => !a.StartsWith("keep:")))
            {
                if (arg == "Equipment" || arg == "LunarEquipment")
                    names.AddRange(EquipmentCatalog.equipmentList.Select(EquipmentCatalog.GetEquipmentDef)
                        .Where(d => d && d.canDrop && d.isLunar == (arg == "LunarEquipment")).Select(d => d.name).Skip(keep));
                else if (System.Enum.TryParse<ItemTier>(arg, out var tier))
                    names.AddRange(ItemCatalog.allItemDefs.Where(d => d && d.tier == tier && !d.hidden).Select(d => d.name).Skip(keep));
                else names.Add(arg);
            }
            return names;
        }

        private static string Name(PickupIndex pickup) => Language.GetString(PickupCatalog.GetPickupDef(pickup)?.nameToken ?? "?");

        private static void Status()
        {
            var gated = ItemPoolGate.Gated.ToList();
            var locked = gated.Count(ItemPoolGate.IsLocked);
            Log.Info($"[items] gated {gated.Count}, locked {locked}, blocked pickups {ItemPoolGate.Blocked.Count}");
            var run = Run.instance;
            if (!run) return;
            var blocked = ItemPoolGate.Blocked;
            foreach (var (label, list) in new[]
                     {
                         ("tier1", run.availableTier1DropList), ("tier2", run.availableTier2DropList), ("tier3", run.availableTier3DropList),
                         ("lunar", run.availableLunarItemDropList), ("lunar combined", run.availableLunarCombinedDropList),
                         ("equipment", run.availableEquipmentDropList), ("lunar equipment", run.availableLunarEquipmentDropList),
                         ("void1", run.availableVoidTier1DropList), ("void2", run.availableVoidTier2DropList), ("void3", run.availableVoidTier3DropList),
                         ("cursed", run.availableCursedTierDropList), ("hex", run.availableHexTierDropList), ("page", run.availablePageTierDropList),
                     })
                Log.Info($"[items]   {label}: {list.Count} ({list.Count(blocked.Contains)} locked) {string.Join(", ", list.Take(12).Select(Name))}{(list.Count > 12 ? ", ..." : "")}");
            foreach (var pair in run.allAvailableTierDroplists)
                Log.Info($"[items]   all-tier {pair.Key}: {pair.Value.Count} ({pair.Value.Count(blocked.Contains)} locked, {pair.Value.Count - pair.Value.Distinct().Count()} duplicates)");
            var first = run.availableTier1DropList.FirstOrDefault();
            var group = PickupTransmutationManager.GetAvailableGroupFromPickupIndex(first);
            Log.Info($"[items]   Command/Recycler group of {Name(first)}: {group?.Length} ({group?.Count(blocked.Contains)} locked)");
        }

        private static void Sample()
        {
            var blocked = ItemPoolGate.Blocked;
            var rng = new Xoroshiro128Plus(4242UL);
            int tables = 0, draws = 0, bad = 0;
            foreach (var table in Resources.FindObjectsOfTypeAll<PickupDropTable>())
            {
                if (!table || table is ExplicitPickupDropTable || table.GetPickupCount() == 0) continue;
                List<PickupIndex> picks;
                try
                {
                    picks = Enumerable.Range(0, 300).Select(_ => table.GeneratePickup(rng).pickupIndex).ToList();
                }
                catch (System.Exception)
                {
                    continue; // tables not set up for this run
                }
                tables++;
                draws += picks.Count;
                var locked = picks.Where(blocked.Contains).ToList();
                bad += locked.Count;
                if (locked.Count > 0)
                    Log.Info($"[items] {table.GetType().Name} {table.name} gave locked: {string.Join(", ", locked.Distinct().Select(Name))} ({locked.Count}/300)");
            }
            Log.Info($"[items] sample: {tables} tables, {draws} draws, {bad} locked draws.");
        }
    }
}
