using System;
using RoR2;
using ROR2Challenges.Progress;
using ROR2Challenges.Safety;
using UnityEngine.Networking;

namespace ROR2Challenges.Interactables
{
    /// <summary>
    /// A Newt Altar check in each environment (newt_altar_checks: per_environment; user, 2026-12-24). The altars
    /// cost nothing then, so the checks don't eat Lunar Coins. With interactable shuffle they still need the
    /// Newt Altar item (<see cref="InteractableGate"/>).
    /// </summary>
    internal static class NewtAltars
    {
        /// <summary>First Newt Altar used on a scene, in any run.</summary>
        internal static event Action<string> UsedFirstTime;

        private static bool Active =>
            ProfileGuard.IsActive && NetworkServer.active && Run.instance && ProgressStore.For(ProfileGuard.ActiveProfile).NewtAltarChecks;

        internal static void Install()
        {
            On.RoR2.PurchaseInteraction.Awake += PurchaseInteraction_Awake;
            On.RoR2.PortalStatueBehavior.GrantPortalEntry += PortalStatueBehavior_GrantPortalEntry;
        }

        /// <summary>From the slot data on connect: whether this seed has the checks (kept for offline runs).</summary>
        internal static void Configure(bool perEnvironment)
        {
            var store = ProgressStore.For(ProfileGuard.ActiveProfile);
            if (store.NewtAltarChecks == perEnvironment) return;
            store.NewtAltarChecks = perEnvironment;
            store.Save();
        }

        private static bool IsNewtAltar(PortalStatueBehavior statue) => statue && statue.portalType == PortalStatueBehavior.PortalType.Shop;

        private static void PurchaseInteraction_Awake(On.RoR2.PurchaseInteraction.orig_Awake orig, PurchaseInteraction self)
        {
            orig(self);
            if (!Active || !IsNewtAltar(self.GetComponent<PortalStatueBehavior>())) return;
            // Without a cost type the game shows no price at all, instead of "0".
            self.costType = CostTypeIndex.None;
            self.Networkcost = 0;
        }

        private static void PortalStatueBehavior_GrantPortalEntry(On.RoR2.PortalStatueBehavior.orig_GrantPortalEntry orig, PortalStatueBehavior self)
        {
            orig(self);
            var scene = Stage.instance ? Stage.instance.sceneDef : null;
            if (Active && scene && IsNewtAltar(self)) Record(scene.cachedName);
        }

        /// <summary>Records a used altar (also used by the ap_dev_newt command).</summary>
        internal static void Record(string scene)
        {
            var store = ProgressStore.For(ProfileGuard.ActiveProfile);
            if (!store.UsedNewtAltars.Add(scene)) return;
            store.Save();
            Log.Info($"First Newt Altar used on {scene}.");
            UsedFirstTime?.Invoke(scene);
        }
    }
}
