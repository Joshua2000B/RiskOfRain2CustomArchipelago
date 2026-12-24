using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using RoR2;
using RoR2.Items;
using ROR2Challenges.Progress;
using ROR2Challenges.Safety;
using UnityEngine.Networking;

namespace ROR2Challenges.Unlocks
{
    /// <summary>
    /// Which items and equipment a run can drop at random (M13 item randomization, and Reincarnation).
    ///
    /// Locked items: with item randomization the seed names the game items it locks (slot data
    /// "item_pool"); each stays locked until one of its Archipelago items is received. A locked item
    /// is taken out of the run's drop lists (Run.BuildDropTable), which every drop table, printer,
    /// shrine, gift and monster inventory draws from, and out of the Recycler's groups, the Artifact of
    /// Command's choices and the Artifact of Enigma's equipment. It stays in the run's
    /// availability mask, so a source that names it (a boss's item, a Wandering CHEF recipe) can still
    /// give it. Hand-made tables with several items (ExplicitPickupDropTable: N'kuhana's Endowment,
    /// Mithrix's gifts, ...) only read that mask, so they are filtered on their own, and so is the Potential
    /// a Winnowing gives for its loans. The Page of
    /// Reincarnation is always kept out the same way (see <see cref="Stages.ReincarnationGate"/>).
    ///
    /// Mid-run: the drop lists are fixed when a run starts, and items that need an unlockable are only
    /// in the run's mask if they were unlocked in the lobby. So each build also adds the items the
    /// profile has unlocked since (an Archipelago item or an unlockable), and an unlock during a run
    /// rebuilds the drop lists and every drop table at once. Chests and printers that already rolled
    /// keep their item; the next roll (a shrine, the boss, the next stage) can give the new one.
    /// On the Archipelago profile only.
    /// </summary>
    internal static class ItemPoolGate
    {
        private static readonly MethodInfo RegenerateAllDropTables =
            typeof(PickupDropTable).GetMethod("RegenerateAll", BindingFlags.NonPublic | BindingFlags.Static);
        private static readonly MethodInfo RebuildAvailableGroups =
            typeof(PickupTransmutationManager).GetMethod("RebuildAvailablePickupGroups", BindingFlags.NonPublic | BindingFlags.Static);
        private static readonly FieldInfo EnigmaEquipment =
            typeof(RoR2.Artifacts.EnigmaArtifactManager).GetField("validEquipment", BindingFlags.NonPublic | BindingFlags.Static);

        // Not in the game version the mod is built against; without it every table asks the run.
        private static readonly FieldInfo AvailabilityRule = typeof(ExplicitPickupDropTable).GetField("pickupAvailabilityRule");

        /// <summary>How many options a Potential shows: a filtered table keeps at least this many.</summary>
        private const int PotentialOptions = 3;

        private static readonly Dictionary<PickupIndex[], PickupIndex[]> FilteredGroups = new Dictionary<PickupIndex[], PickupIndex[]>();
        private static HashSet<PickupIndex> _blocked;
        private static bool _refreshPosted;

        internal static void Install()
        {
            if (RegenerateAllDropTables == null || RebuildAvailableGroups == null || EnigmaEquipment == null)
                Log.Warning("Item pool: a game method moved; items unlocked mid-run may only drop from the next run.");
            On.RoR2.Run.BuildDropTable += Run_BuildDropTable;
            On.RoR2.ExplicitPickupDropTable.GenerateWeightedSelection += ExplicitPickupDropTable_GenerateWeightedSelection;
            On.RoR2.CreateItemPotentialFromPickedUpItems.PreparePickupSpawns += CreateItemPotentialFromPickedUpItems_PreparePickupSpawns;
            On.RoR2.PickupPickerController.GetOptionsFromPickupState += PickupPickerController_GetOptionsFromPickupState;
            On.RoR2.PickupTransmutationManager.GetAvailableGroupFromPickupIndex += GetAvailableGroupFromPickupIndex;
            On.RoR2.Artifacts.EnigmaArtifactManager.OnRunStartGlobal += EnigmaArtifactManager_OnRunStartGlobal;
            Run.onRunStartGlobal += _ => Invalidate();
            ProfileGuard.Activated += _ => Invalidate();
            ProfileGuard.Deactivated += _ => Invalidate();
        }

        private static ProgressStore Store => ProfileGuard.IsActive ? ProgressStore.For(ProfileGuard.ActiveProfile) : null;

        /// <summary>The game items and equipment this seed locks (slot data "item_pool"; empty when off).</summary>
        internal static void Configure(IEnumerable<string> gated)
        {
            var store = Store;
            if (store == null) return;
            var set = new HashSet<string>(gated, StringComparer.Ordinal);
            if (set.SetEquals(store.GatedItems)) return;
            store.GatedItems = set;
            store.Save();
            Changed();
        }

        /// <summary>Unlocks game items or equipment (a received Archipelago item). True if any was new.</summary>
        internal static bool Unlock(IEnumerable<string> names)
        {
            var store = Store;
            if (store == null) return false;
            var added = false;
            foreach (var name in names) added |= store.UnlockedItems.Add(name);
            if (!added) return false;
            store.Save();
            Changed();
            return true;
        }

        /// <summary>Dev: lock again (or unlock) game items by name, on top of what the seed says.</summary>
        internal static int DevSet(IEnumerable<string> names, bool unlocked)
        {
            var store = Store;
            if (store == null) return 0;
            var changed = 0;
            foreach (var name in names)
            {
                if (unlocked ? store.UnlockedItems.Add(name) : store.UnlockedItems.Remove(name)) changed++;
                if (!unlocked) store.GatedItems.Add(name);
            }
            store.Save();
            Changed();
            return changed;
        }

        internal static bool IsLocked(string name)
        {
            var store = Store;
            return store != null && store.GatedItems.Contains(name) && !store.UnlockedItems.Contains(name);
        }

        internal static IEnumerable<string> Gated => Store?.GatedItems ?? Enumerable.Empty<string>();

        /// <summary>Pickups that never drop at random right now.</summary>
        internal static HashSet<PickupIndex> Blocked
        {
            get
            {
                if (_blocked != null) return _blocked;
                var blocked = new HashSet<PickupIndex>();
                if (!ProfileGuard.IsActive) return _blocked = blocked;
                var die = Stages.ReincarnationGate.Reincarnation;
                if (die != PickupIndex.none) blocked.Add(die);
                var store = Store;
                foreach (var name in store.GatedItems)
                {
                    if (store.UnlockedItems.Contains(name)) continue;
                    var pickup = PickupOf(name);
                    if (pickup != PickupIndex.none) blocked.Add(pickup);
                }
                return _blocked = blocked;
            }
        }

        private static PickupIndex PickupOf(string name)
        {
            var item = ItemCatalog.FindItemIndex(name);
            if (item != ItemIndex.None) return PickupCatalog.FindPickupIndex(item);
            var equipment = EquipmentCatalog.FindEquipmentIndex(name);
            return equipment != EquipmentIndex.None ? PickupCatalog.FindPickupIndex(equipment) : PickupIndex.none;
        }

        private static void Invalidate()
        {
            _blocked = null;
            FilteredGroups.Clear();
        }

        /// <summary>The lock state changed: rebuild the current run's drop lists (once per frame).</summary>
        private static void Changed()
        {
            Invalidate();
            if (_refreshPosted || !Run.instance || !Run.instance.isRunning || !NetworkServer.active) return;
            _refreshPosted = true;
            MainThread.Post(() =>
            {
                _refreshPosted = false;
                RefreshRun();
            });
        }

        /// <summary>Server: rebuilds the run's drop lists, every drop table, the transmutation groups and Enigma's list.</summary>
        internal static void RefreshRun()
        {
            var run = Run.instance;
            if (!run || !run.isRunning || !NetworkServer.active || !ProfileGuard.IsActive) return;
            Invalidate();
            try
            {
                run.BuildDropTable();
                RebuildAvailableGroups?.Invoke(null, new object[] { run });
                RegenerateAllDropTables?.Invoke(null, new object[] { run });
                FilterEnigma(run);
                Log.Info("Item pool: rebuilt the run's drop lists.");
            }
            catch (Exception e)
            {
                Log.Warning($"Item pool: could not rebuild the run's drop lists: {e}");
            }
        }

        private static void Run_BuildDropTable(On.RoR2.Run.orig_BuildDropTable orig, Run self)
        {
            var active = ProfileGuard.IsActive;
            // Run.Start builds the drop lists before onRunStartGlobal: don't use a blocked set from before.
            Invalidate();
            if (active && NetworkServer.active) AddUnlockedToMasks(self);
            orig(self);
            if (active) Filter(self);
        }

        /// <summary>
        /// Items unlocked since the lobby built the run's rules: received Archipelago items (also those
        /// whose unlockable the profile lacks, like Beads of Fealty) and unlockables granted mid-run.
        /// </summary>
        private static void AddUnlockedToMasks(Run run)
        {
            var store = Store;
            var added = 0;
            foreach (var def in ItemCatalog.allItemDefs)
            {
                if (!def || run.availableItems.Contains(def.itemIndex) || !Unlocked(run, store, def.name, def.unlockableDef)) continue;
                if (def.requiredExpansion && !run.IsExpansionEnabled(def.requiredExpansion)) continue;
                run.availableItems.Add(def.itemIndex);
                added++;
            }
            for (var i = 0; i < EquipmentCatalog.equipmentCount; i++)
            {
                var def = EquipmentCatalog.GetEquipmentDef((EquipmentIndex)i);
                if (!def || run.availableEquipment.Contains(def.equipmentIndex) || !Unlocked(run, store, def.name, def.unlockableDef)) continue;
                if (def.requiredExpansion && !run.IsExpansionEnabled(def.requiredExpansion)) continue;
                run.availableEquipment.Add(def.equipmentIndex);
                added++;
            }
            if (added > 0) Log.Info($"Item pool: {added} item(s) unlocked since the lobby added to the run.");
        }

        private static bool Unlocked(Run run, ProgressStore store, string name, UnlockableDef unlockable)
        {
            if (store.GatedItems.Contains(name)) return store.UnlockedItems.Contains(name);
            return unlockable && run.IsUnlockableUnlocked(unlockable);
        }

        private static void Filter(Run run)
        {
            var blocked = Blocked;
            var suppressed = SuppressedItemManager.HasAnyItemBeenSuppressed();
            bool Drop(PickupIndex pickup)
            {
                if (blocked.Contains(pickup)) return true;
                if (!suppressed) return false;
                var def = PickupCatalog.GetPickupDef(pickup);
                return def != null && def.itemIndex != ItemIndex.None && SuppressedItemManager.HasItemBeenSuppressed(def.itemIndex);
            }

            var removed = 0;
            foreach (var list in new[]
                     {
                         run.availableTier1DropList, run.availableTier2DropList, run.availableTier3DropList,
                         run.availableLunarItemDropList, run.availableLunarEquipmentDropList, run.availableLunarCombinedDropList,
                         run.availableEquipmentDropList, run.availableBossDropList, run.availableVoidTier1DropList,
                         run.availableVoidTier2DropList, run.availableVoidTier3DropList, run.availableVoidBossDropList,
                         run.availableFoodTierDropList, run.availablePowerShapeItemsDropList, run.availableCursedTierDropList,
                         run.availableHexTierDropList, run.availablePageTierDropList,
                     })
                removed += list.RemoveAll(Drop);
            // The game appends to these on every build without clearing them.
            foreach (var list in run.allAvailableTierDroplists.Values)
            {
                var kept = list.Where(p => !Drop(p)).Distinct().ToList();
                list.Clear();
                list.AddRange(kept);
            }
            var keys = run.availableKeyItemsDropList.Distinct().ToList();
            run.availableKeyItemsDropList.Clear();
            run.availableKeyItemsDropList.AddRange(keys);

            // A void suppressor that took a tier's last item drops that tier's strange scrap instead.
            if (suppressed)
            {
                AddScrapIfEmpty(run.availableTier1DropList, DLC1Content.Items.ScrapWhiteSuppressed);
                AddScrapIfEmpty(run.availableTier2DropList, DLC1Content.Items.ScrapGreenSuppressed);
                AddScrapIfEmpty(run.availableTier3DropList, DLC1Content.Items.ScrapRedSuppressed);
            }
            if (removed > 0) Log.Info($"Item pool: {removed} locked pickup(s) kept out of the run's drop lists.");
        }

        private static void AddScrapIfEmpty(List<PickupIndex> list, ItemDef scrap)
        {
            if (list.Count == 0 && scrap) list.Add(PickupCatalog.FindPickupIndex(scrap.itemIndex));
        }

        /// <summary>
        /// Whether a hand-made table gives its items even while they are locked: one that names a single
        /// item (a boss's, the bands' altar), and the Winnowings' loans for a trial, which the game too
        /// hands out before you unlock them.
        /// </summary>
        internal static bool KeepsLockedItems(ExplicitPickupDropTable table)
        {
            if (AvailabilityRule != null && Convert.ToInt32(AvailabilityRule.GetValue(table)) != 0) return true;
#pragma warning disable CS0618 // the old name-based entries still count
            return table.pickupEntries.Length + table.entries.Length < 2;
#pragma warning restore CS0618
        }

        /// <summary>
        /// Takes the locked items out of a hand-made table. If that leaves too few for a Potential,
        /// unlocked items of the same tiers share the locked ones' weight.
        /// </summary>
        private static void ExplicitPickupDropTable_GenerateWeightedSelection(On.RoR2.ExplicitPickupDropTable.orig_GenerateWeightedSelection orig,
            ExplicitPickupDropTable self)
        {
            orig(self);
            var run = Run.instance;
            if (!ProfileGuard.IsActive || !run || KeepsLockedItems(self)) return;
            var selection = self.weightedSelection;
            var blocked = Blocked;
            var listed = selection.Count;
            var locked = new List<PickupIndex>();
            var weight = 0f;
            for (var i = selection.Count - 1; i >= 0; i--)
            {
                var choice = selection.GetChoice(i);
                var pickup = choice.value.pickupIndex;
                if (!blocked.Contains(pickup) || pickup == Stages.ReincarnationGate.Reincarnation) continue;
                locked.Add(pickup);
                weight += choice.weight;
                selection.RemoveChoice(i);
            }
            if (locked.Count == 0 || selection.Count >= Math.Min(PotentialOptions, listed)) return;

            var present = new HashSet<PickupIndex>(Enumerable.Range(0, selection.Count).Select(i => selection.GetChoice(i).value.pickupIndex));
            var standIns = locked.SelectMany(p => SameTier(run, p)).Distinct().Where(p => !present.Contains(p) && !blocked.Contains(p)).ToList();
            foreach (var pickup in standIns) selection.AddChoice(new UniquePickup(pickup), weight / standIns.Count);
            if (selection.Count == 0) orig(self); // nothing of those tiers is unlocked: better the game's list than no reward
        }

        /// <summary>
        /// A Winnowing lends you items whether or not they're unlocked, and its reward is a Potential to
        /// keep one of them. A locked one is offered as an unlocked item of the same tier instead.
        /// </summary>
        private static bool CreateItemPotentialFromPickedUpItems_PreparePickupSpawns(
            On.RoR2.CreateItemPotentialFromPickedUpItems.orig_PreparePickupSpawns orig, CreateItemPotentialFromPickedUpItems self)
        {
            var run = Run.instance;
            if (NetworkServer.active && ProfileGuard.IsActive && run) ReplaceLocked(run, self._pickedUpItems);
            return orig(self);
        }

        private static void ReplaceLocked(Run run, HashSet<PickupIndex> pickups)
        {
            var blocked = Blocked;
            var locked = pickups.Where(blocked.Contains).ToList();
            if (locked.Count == 0) return;
            var offered = new HashSet<PickupIndex>(pickups.Where(p => !blocked.Contains(p)));
            foreach (var pickup in locked)
            {
                var choices = SameTier(run, pickup).Where(p => !blocked.Contains(p) && !offered.Contains(p)).Distinct().ToList();
                if (choices.Count > 0) offered.Add(run.treasureRng.NextElementUniform(choices));
            }
            if (offered.Count == 0) return; // nothing of those tiers is unlocked: better the loans than no reward
            pickups.Clear();
            pickups.UnionWith(offered);
            Log.Info($"Item pool: {locked.Count} locked item(s) replaced in a Winnowing's reward.");
        }

        /// <summary>Dev: a Winnowing's reward for these loans, as it would be offered now.</summary>
        internal static HashSet<PickupIndex> DevLoanReward(IEnumerable<PickupIndex> loans)
        {
            var pickups = new HashSet<PickupIndex>(loans);
            ReplaceLocked(Run.instance, pickups);
            return pickups;
        }

        /// <summary>The run's drop list a pickup belongs to.</summary>
        private static IEnumerable<PickupIndex> SameTier(Run run, PickupIndex pickup)
        {
            var def = PickupCatalog.GetPickupDef(pickup);
            if (def == null) return Enumerable.Empty<PickupIndex>();
            if (def.equipmentIndex != EquipmentIndex.None)
                return def.isLunar ? run.availableLunarEquipmentDropList : run.availableEquipmentDropList;
            return run.allAvailableTierDroplists.TryGetValue(def.itemTier, out var list) ? list : Enumerable.Empty<PickupIndex>();
        }

        /// <summary>
        /// Artifact of Command: a cube lists its whole tier and only greys out what isn't in the run's
        /// mask, where locked items stay. Grey those out too, except the pickup the cube stands for (a
        /// cube for the cauldron's Reincarnation still offers it).
        /// </summary>
        private static PickupPickerController.Option[] PickupPickerController_GetOptionsFromPickupState(
            On.RoR2.PickupPickerController.orig_GetOptionsFromPickupState orig, UniquePickup pickupState)
        {
            var options = orig(pickupState);
            if (options == null || !ProfileGuard.IsActive) return options;
            var blocked = Blocked;
            for (var i = 0; i < options.Length; i++)
            {
                var pickup = options[i].pickup.pickupIndex;
                if (pickup != pickupState.pickupIndex && blocked.Contains(pickup)) options[i].available = false;
            }
            return options;
        }

        /// <summary>The Recycler: locked items are left out of the group, except the pickup being changed.</summary>
        private static PickupIndex[] GetAvailableGroupFromPickupIndex(On.RoR2.PickupTransmutationManager.orig_GetAvailableGroupFromPickupIndex orig,
            PickupIndex pickupIndex)
        {
            var group = orig(pickupIndex);
            if (group == null || !ProfileGuard.IsActive) return group;
            var blocked = Blocked;
            if (!group.Any(blocked.Contains)) return group;
            if (!FilteredGroups.TryGetValue(group, out var filtered))
                FilteredGroups[group] = filtered = group.Where(p => !blocked.Contains(p)).ToArray();
            return blocked.Contains(pickupIndex) ? filtered.Concat(new[] { pickupIndex }).ToArray() : filtered;
        }

        private static void EnigmaArtifactManager_OnRunStartGlobal(On.RoR2.Artifacts.EnigmaArtifactManager.orig_OnRunStartGlobal orig, Run run)
        {
            orig(run);
            FilterEnigma(run);
        }

        /// <summary>Artifact of Enigma's equipment (the game ignores unlocks there): unlocked ones only.</summary>
        private static void FilterEnigma(Run run)
        {
            if (!ProfileGuard.IsActive || !NetworkServer.active || !(EnigmaEquipment?.GetValue(null) is List<EquipmentIndex> valid)) return;
            var store = Store;
            if (store.GatedItems.Count == 0) return;
            var kept = new List<EquipmentIndex>();
            foreach (var index in EquipmentCatalog.enigmaEquipmentList)
            {
                var def = EquipmentCatalog.GetEquipmentDef(index);
                if (!def || (def.requiredExpansion && !run.IsExpansionEnabled(def.requiredExpansion)) || IsLocked(def.name)) continue;
                kept.Add(index);
            }
            if (kept.Count == 0) return; // nothing unlocked yet: Enigma keeps the game's list
            valid.Clear();
            valid.AddRange(kept);
        }
    }
}
