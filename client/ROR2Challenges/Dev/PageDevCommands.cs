using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using RoR2;
using ROR2Challenges.Safety;
using ROR2Challenges.Stages;
using UnityEngine;
using UnityEngine.Networking;

namespace ROR2Challenges.Dev
{
    /// <summary>ap_dev_pages: checks that Reincarnation only comes from the Winnowings' cauldron (unattended tests).</summary>
    internal static class PageDevCommands
    {
        [ConCommand(commandName = "ap_dev_pages", flags = ConVarFlags.None,
            helpText = "Archipelago Challenges (dev): page sources. ap_dev_pages [sample|cauldron|buy|ground]. sample: draw from the page tables and " +
                       "groups; cauldron: in a Winnowing, list its cauldrons, describe the trial's cauldron card and spawn it; buy: give 3 pages and use a cauldron; ground: list pickups.")]
        private static void CCDevPages(ConCommandArgs args)
        {
            if (!ProfileGuard.IsActive || !Run.instance || !NetworkServer.active)
            {
                Debug.Log("[AP] ap_dev_pages: needs the Archipelago profile, a run, and to be the host.");
                return;
            }
            var mode = args.Count > 0 ? args.GetArgString(0) : "sample";
            switch (mode)
            {
                case "sample": Sample(); break;
                case "cauldron": Cauldron(); break;
                case "buy": Buy(); break;
                case "ground": Ground(); break;
                default: Debug.Log("[AP] ap_dev_pages: unknown mode " + mode); break;
            }
        }

        private static string Name(PickupIndex pickup) => Language.GetString(PickupCatalog.GetPickupDef(pickup)?.nameToken ?? "?");

        private static void Report(string what, IEnumerable<PickupIndex> picks)
        {
            var die = ReincarnationGate.Reincarnation;
            var list = picks.ToList();
            var counts = list.GroupBy(p => p).OrderByDescending(g => g.Count()).Select(g => $"{Name(g.Key)} {g.Count()}");
            Log.Info($"[pages] {what}: {list.Count} draws, Reincarnation {list.Count(p => p == die)}; {string.Join(", ", counts)}");
        }

        private static void Sample()
        {
            var run = Run.instance;
            var die = ReincarnationGate.Reincarnation;
            var rng = new Xoroshiro128Plus(12345UL);
            Log.Info($"[pages] Reincarnation pickup {die.value}; run page list ({run.availablePageTierDropList.Count}) has it: " +
                     $"{run.availablePageTierDropList.Contains(die)}; tier list has it: " +
                     $"{run.allAvailableTierDroplists.TryGetValue(ItemTier.Page, out var tier) && tier.Contains(die)}");
            if (DLC4ProgressionController.pageDropTable)
                Report($"pageDropTable ({DLC4ProgressionController.pageDropTable.GetType().Name} {DLC4ProgressionController.pageDropTable.name})",
                    Enumerable.Range(0, 1000).Select(_ => DLC4ProgressionController.pageDropTable.GeneratePickup(rng).pickupIndex));
            var controller = DLC4ProgressionController.instance;
            if (controller && controller.pagePickupDropTable)
                Report($"pagePickupDropTable ({controller.pagePickupDropTable.GetType().Name} {controller.pagePickupDropTable.name})",
                    Enumerable.Range(0, 1000).Select(_ => controller.pagePickupDropTable.GeneratePickup(rng).pickupIndex));
            else Log.Info("[pages] no DLC4ProgressionController (or no pagePickupDropTable) in this run.");
            var other = run.availablePageTierDropList.FirstOrDefault();
            var group = PickupTransmutationManager.GetAvailableGroupFromPickupIndex(other);
            Log.Info($"[pages] Command/Recycler group of {Name(other)}: {group?.Length} pages, Reincarnation in it: {group?.Contains(die)}");
            var own = PickupTransmutationManager.GetAvailableGroupFromPickupIndex(die);
            Log.Info($"[pages] Command/Recycler group of Reincarnation itself: {own?.Length} pages, Reincarnation in it: {own?.Contains(die)}");
            // Every loaded drop table that can still give Reincarnation.
            foreach (var table in Resources.FindObjectsOfTypeAll<PickupDropTable>())
            {
                if (!table || table.GetPickupCount() == 0) continue;
                List<PickupIndex> draws;
                try
                {
                    draws = Enumerable.Range(0, 300).Select(_ => table.GeneratePickup(rng).pickupIndex).ToList();
                }
                catch (System.Exception)
                {
                    continue; // tables not set up for this run (empty selections)
                }
                if (draws.Contains(die)) Report($"loaded table that gives Reincarnation: {table.GetType().Name} {table.name}", draws);
            }
        }

        private static void Cauldron()
        {
            var placed = Object.FindObjectsOfType<PurchaseInteraction>().Where(p => p.displayNameToken == "PAGE_CAULDRON_NAME").ToList();
            if (placed.Count > 0) Log.Info($"[pages] cauldrons already in the scene: {placed.Count} ({string.Join(", ", placed.Select(p => p.name))})");
            var mission = Object.FindObjectOfType<ChampRushMissionController>();
            if (!mission)
            {
                Debug.Log("[AP] ap_dev_pages cauldron: no trial controller here (not in a Winnowing, or the trial hasn't started).");
                return;
            }
            var card = mission.cauldronSpawnCard;
            Log.Info($"[pages] cauldron spawn card {card?.name}, prefab {card?.prefab?.name}");
            if (card && card.prefab)
            {
                foreach (var component in card.prefab.GetComponentsInChildren<Component>(true))
                {
                    if (!component) continue;
                    var fields = component.GetType().GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)
                        .Where(f => typeof(PickupDropTable).IsAssignableFrom(f.FieldType)).ToList();
                    Log.Info($"[pages]   component {component.GetType().Name}{(fields.Count > 0 ? " tables: " + string.Join(", ", fields.Select(f => f.Name + "=" + ((f.GetValue(component) as Object)?.name ?? "null"))) : "")}");
                    foreach (var field in fields)
                    {
                        var table = field.GetValue(component) as PickupDropTable;
                        if (!table) continue;
                        var rng = new Xoroshiro128Plus(7UL);
                        Report($"cauldron table {table.GetType().Name} {table.name}", Enumerable.Range(0, 200).Select(_ => table.GeneratePickup(rng).pickupIndex));
                    }
                }
            }
            mission.SpawnCauldrons();
            Log.Info("[pages] cauldrons spawned at the trial's spawn points.");
        }

        private static void Buy()
        {
            var body = LocalUserManager.GetFirstLocalUser()?.cachedBody;
            var cauldron = Object.FindObjectsOfType<PurchaseInteraction>().FirstOrDefault(p => p.displayNameToken == "PAGE_CAULDRON_NAME");
            if (!body || !cauldron)
            {
                Debug.Log("[AP] ap_dev_pages buy: needs a living body and a spawned cauldron (ap_dev_pages cauldron).");
                return;
            }
            var die = ReincarnationGate.Reincarnation;
            var pages = Run.instance.availablePageTierDropList.Where(p => p != die).Take(3).ToList();
            foreach (var page in pages) body.inventory.GiveItemPermanent(PickupCatalog.GetPickupDef(page).itemIndex, 1);
            Log.Info($"[pages] gave {string.Join(", ", pages.Select(Name))}; cauldron cost {cauldron.cost} ({cauldron.costType}); " +
                     $"can afford: {cauldron.CanBeAffordedByInteractor(body.GetComponent<Interactor>())}");
            body.transform.position = cauldron.transform.position + Vector3.up * 2f;
            cauldron.OnInteractionBegin(body.GetComponent<Interactor>());
            Log.Info("[pages] cauldron used.");
        }

        private static void Ground()
        {
            foreach (var pickup in Object.FindObjectsOfType<GenericPickupController>())
                Log.Info($"[pages] on the ground: {Name(pickup.pickup.pickupIndex)}");
            foreach (var picker in Object.FindObjectsOfType<PickupPickerController>())
                Log.Info($"[pages] picker {picker.name}: {string.Join(", ", (picker.options ?? new PickupPickerController.Option[0]).Select(o => Name(o.pickup.pickupIndex)))}");
            var body = LocalUserManager.GetFirstLocalUser()?.cachedBody;
            var die = DLC4Content.Items.PageDie;
            if (body && die) Log.Info($"[pages] you hold Reincarnation: {body.inventory.GetItemCountPermanent(die.itemIndex)}");
        }
    }
}
