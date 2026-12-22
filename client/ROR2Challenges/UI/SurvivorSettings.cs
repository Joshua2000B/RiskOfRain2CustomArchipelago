using System;
using System.Collections.Generic;
using System.Linq;
using RoR2;
using RoR2.UI;
using ROR2Challenges.Safety;
using UnityEngine;
using Object = UnityEngine.Object;

namespace ROR2Challenges.UI
{
    /// <summary>
    /// The settings menu locks a survivor's control settings until that survivor is unlocked. On the
    /// Archipelago profile they are open from the start, so you can set them up before the survivor
    /// arrives. Only the menu changes: nothing is granted, and settings of a DLC you don't own stay hidden.
    /// </summary>
    internal static class SurvivorSettings
    {
        internal static void Install()
        {
            On.RoR2.UI.HideIfUnlockableNotOwned.Apply += Apply;
            // The menu can outlive a profile switch, and a hidden setting never checks again by itself.
            ProfileGuard.Activated += _ => Recheck();
            ProfileGuard.Deactivated += _ => Recheck();
        }

        private static bool InSettings(Component component) =>
            component.GetComponentInParent<SettingsPanelController>(true) || component.GetComponentInParent<HGHeaderNavigationController>(true);

        private static void Apply(On.RoR2.UI.HideIfUnlockableNotOwned.orig_Apply orig, HideIfUnlockableNotOwned self)
        {
            var required = self.requiredUnlockables;
            if (!ProfileGuard.IsActive || required == null || required.Length == 0 || !InSettings(self))
            {
                orig(self);
                return;
            }
            // No required unlockable means "unlocked"; the DLC check still applies.
            self.requiredUnlockables = Array.Empty<UnlockableDef>();
            try
            {
                orig(self);
            }
            finally
            {
                self.requiredUnlockables = required;
            }
        }

        private static void Recheck()
        {
            foreach (var setting in Object.FindObjectsOfType<HideIfUnlockableNotOwned>(true))
                if (InSettings(setting)) setting.gameObject.SetActive(true); // OnEnable applies the rule again
        }

        /// <summary>Dev: every setting that asks for an unlock, and whether it shows.</summary>
        internal static IEnumerable<string> Describe()
        {
            foreach (var setting in Object.FindObjectsOfType<HideIfUnlockableNotOwned>(true))
            {
                var needs = string.Join(", ", setting.requiredUnlockables.Select(u => u ? u.cachedName : "?"));
                var dlc = string.Join(", ", setting.requiredEntitlements.Select(e => e ? e.name : "?"));
                var path = setting.name;
                for (var t = setting.transform.parent; t; t = t.parent) path = t.name + "/" + path;
                yield return $"  {(setting.gameObject.activeSelf ? "open  " : "hidden")} lock {(setting.lockedIndicator && setting.lockedIndicator.activeSelf ? "on " : "off")} " +
                             $"needs [{needs}] dlc [{dlc}] in settings: {InSettings(setting)}  {path}";
            }
        }
    }
}
