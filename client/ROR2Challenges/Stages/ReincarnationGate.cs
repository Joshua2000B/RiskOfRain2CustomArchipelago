using System.Collections.Generic;
using System.Linq;
using RoR2;
using ROR2Challenges.Safety;

namespace ROR2Challenges.Stages
{
    /// <summary>
    /// Reincarnation only from the Winnowing cauldron (since 1.5.1 it turns 3 pages into the Page of
    /// Reincarnation), so logic can count on it: "Winnowings AND Cauldron". Every other page source is a
    /// drop table:
    ///   - the run's page list (Run.availablePageTierDropList), read by every BasicPickupDropTable with a
    ///     page weight: the trials' and the Wake's rewards, Shrine of Compulsion pages, the Discarded
    ///     Pages' choices, CursedBookDramaticPickup; also the per-tier list the page upgrade spell reads;
    ///   - ExplicitPickupDropTables: one that lists Reincarnation among other pages loses it; one that
    ///     gives nothing else (the cauldron's) keeps it;
    ///   - transmutation groups (Artifact of Command choices, the Recycler): Reincarnation is left out,
    ///     unless the pickup being changed already is Reincarnation.
    /// On the Archipelago profile only.
    /// </summary>
    internal static class ReincarnationGate
    {
        private static readonly Dictionary<PickupIndex[], PickupIndex[]> FilteredGroups = new Dictionary<PickupIndex[], PickupIndex[]>();

        internal static void Install()
        {
            On.RoR2.Run.BuildDropTable += Run_BuildDropTable;
            On.RoR2.ExplicitPickupDropTable.GenerateWeightedSelection += ExplicitPickupDropTable_GenerateWeightedSelection;
            On.RoR2.PickupTransmutationManager.GetAvailableGroupFromPickupIndex += GetAvailableGroupFromPickupIndex;
            Run.onRunStartGlobal += _ => FilteredGroups.Clear();
        }

        /// <summary>The Page of Reincarnation's pickup, or none (no Hallowed Concepts content).</summary>
        internal static PickupIndex Reincarnation =>
            DLC4Content.Items.PageDie ? PickupCatalog.FindPickupIndex(DLC4Content.Items.PageDie.itemIndex) : PickupIndex.none;

        private static void Run_BuildDropTable(On.RoR2.Run.orig_BuildDropTable orig, Run self)
        {
            orig(self);
            if (!ProfileGuard.IsActive) return;
            var die = Reincarnation;
            if (die == PickupIndex.none) return;
            var removed = self.availablePageTierDropList.Remove(die);
            if (self.allAvailableTierDroplists.TryGetValue(ItemTier.Page, out var tierList)) removed |= tierList.Remove(die);
            if (removed) Log.Info("Reincarnation: taken out of the run's random pages (it comes from the Winnowings' cauldron).");
        }

        private static void ExplicitPickupDropTable_GenerateWeightedSelection(On.RoR2.ExplicitPickupDropTable.orig_GenerateWeightedSelection orig,
            ExplicitPickupDropTable self)
        {
            orig(self);
            if (!ProfileGuard.IsActive) return;
            var die = Reincarnation;
            var selection = self.weightedSelection;
            if (die == PickupIndex.none || selection == null) return;
            var hasOther = false;
            for (var i = 0; i < selection.Count; i++)
                if (selection.GetChoice(i).value.pickupIndex != die) hasOther = true;
            if (!hasOther) return; // a table of nothing but Reincarnation: the cauldron's
            for (var i = selection.Count - 1; i >= 0; i--)
            {
                if (selection.GetChoice(i).value.pickupIndex != die) continue;
                selection.RemoveChoice(i);
                Log.Info($"Reincarnation: taken out of drop table {self.name}.");
            }
        }

        private static PickupIndex[] GetAvailableGroupFromPickupIndex(On.RoR2.PickupTransmutationManager.orig_GetAvailableGroupFromPickupIndex orig,
            PickupIndex pickupIndex)
        {
            var group = orig(pickupIndex);
            if (group == null || !ProfileGuard.IsActive) return group;
            var die = Reincarnation;
            if (die == PickupIndex.none || pickupIndex == die || !group.Contains(die)) return group;
            if (!FilteredGroups.TryGetValue(group, out var filtered))
                FilteredGroups[group] = filtered = group.Where(p => p != die).ToArray();
            return filtered;
        }
    }
}
