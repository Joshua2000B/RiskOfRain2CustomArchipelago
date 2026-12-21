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
    ///   - transmutation groups (Artifact of Command choices, the Recycler): Reincarnation is left out,
    ///     unless the pickup being changed already is Reincarnation;
    ///   - ExplicitPickupDropTables: one that lists Reincarnation among other pages loses it; one that
    ///     gives nothing else (the cauldron's) keeps it.
    /// The first two are <see cref="Unlocks.ItemPoolGate"/>'s (Reincarnation is always in its blocked
    /// set); the explicit tables are here. On the Archipelago profile only.
    /// </summary>
    internal static class ReincarnationGate
    {
        internal static void Install()
        {
            On.RoR2.ExplicitPickupDropTable.GenerateWeightedSelection += ExplicitPickupDropTable_GenerateWeightedSelection;
        }

        /// <summary>The Page of Reincarnation's pickup, or none (no Hallowed Concepts content).</summary>
        internal static PickupIndex Reincarnation =>
            DLC4Content.Items.PageDie ? PickupCatalog.FindPickupIndex(DLC4Content.Items.PageDie.itemIndex) : PickupIndex.none;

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
    }
}
