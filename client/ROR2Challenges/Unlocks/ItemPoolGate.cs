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
    /// Which items and equipment a run can drop at random (M14 item randomization, and Reincarnation).
    ///
    /// Locked items: with item randomization the seed names the game items it locks (slot data
    /// "item_pool"); each stays locked until one of its Archipelago items is received. A locked item
    /// is taken out of the run's drop lists (Run.BuildDropTable), which every drop table, printer,
    /// shrine, gift and monster inventory draws from, and out of the transmutation groups (Artifact of
    /// Command choices, the Recycler) and the Artifact of Enigma's equipment. It stays in the run's
    /// availability mask, so a source that names it (an ExplicitPickupDropTable, a Wandering CHEF
    /// recipe) can still give it. The Page of Reincarnation is always kept out the same way (see
    /// <see cref="Stages.ReincarnationGate"/>).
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

        private static readonly Dictionary<PickupIndex[], PickupIndex[]> FilteredGroups = new Dictionary<PickupIndex[], PickupIndex[]>();
        private static HashSet<PickupIndex> _blocked;
        private static bool _refreshPosted;

        internal static void Install()
        {
            if (RegenerateAllDropTables == null || RebuildAvailableGroups == null || EnigmaEquipment == null)
                Log.Warning("Item pool: a game method moved; items unlocked mid-run may only drop from the next run.");
            On.RoR2.Run.BuildDropTable += Run_BuildDropTable;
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
        /// Artifact of Command choices and the Recycler: locked items are left out of the group, except
        /// the pickup being changed (a Command cube for the cauldron's Reincarnation still offers it).
        /// </summary>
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
