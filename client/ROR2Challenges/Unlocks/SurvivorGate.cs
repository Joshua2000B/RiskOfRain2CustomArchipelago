using System.Collections.Generic;
using System.Linq;
using RoR2;
using ROR2Challenges.Progress;
using ROR2Challenges.Safety;

namespace ROR2Challenges.Unlocks
{
    /// <summary>
    /// Random starter mode: survivors that normally start unlocked (no UnlockableDef, so nothing for
    /// <see cref="UnlockGate"/> to hold back) stay locked on the Archipelago profile until their
    /// "Survivor: X" item arrives. The seed lists them in slot data "gated_survivors".
    /// </summary>
    internal static class SurvivorGate
    {
        internal static void Install()
        {
            On.RoR2.UserProfile.HasSurvivorUnlocked += UserProfile_HasSurvivorUnlocked;
            On.RoR2.UserProfile.GetSurvivorPreference += UserProfile_GetSurvivorPreference;
        }

        internal static void Configure(IEnumerable<string> gatedSurvivors)
        {
            var store = ProgressStore.For(ProfileGuard.ActiveProfile);
            store.GatedSurvivors = new HashSet<string>(gatedSurvivors);
            store.Save();
        }

        /// <summary>Unlocks a gated survivor by SurvivorDef name. Returns true if it was newly unlocked.</summary>
        internal static bool Unlock(string survivorName)
        {
            if (!ProfileGuard.IsActive) return false;
            var store = ProgressStore.For(ProfileGuard.ActiveProfile);
            if (!store.UnlockedSurvivors.Add(survivorName)) return false;
            store.Save();
            return true;
        }

        private static bool IsLocked(UserProfile profile, SurvivorDef survivor)
        {
            if (!survivor || survivor.unlockableDef || !ProfileGuard.ShouldManage(profile)) return false;
            var store = ProgressStore.For(profile);
            return store.GatedSurvivors.Contains(survivor.cachedName) && !store.UnlockedSurvivors.Contains(survivor.cachedName);
        }

        private static bool UserProfile_HasSurvivorUnlocked(On.RoR2.UserProfile.orig_HasSurvivorUnlocked orig, UserProfile self, SurvivorIndex survivorIndex)
        {
            if (IsLocked(self, SurvivorCatalog.GetSurvivorDef(survivorIndex))) return false;
            return orig(self, survivorIndex);
        }

        /// <summary>A new profile prefers Commando; if that survivor is locked, offer an unlocked one instead.</summary>
        private static SurvivorDef UserProfile_GetSurvivorPreference(On.RoR2.UserProfile.orig_GetSurvivorPreference orig, UserProfile self)
        {
            var preferred = orig(self);
            if (!ProfileGuard.ShouldManage(self) || !preferred || self.HasSurvivorUnlocked(preferred.survivorIndex)) return preferred;
            var fallback = SurvivorCatalog.orderedSurvivorDefs.FirstOrDefault(s => s && !s.hidden && s.CheckLocalUserHasRequiredEntitlement() && self.HasSurvivorUnlocked(s.survivorIndex));
            return fallback ? fallback : preferred;
        }
    }
}
