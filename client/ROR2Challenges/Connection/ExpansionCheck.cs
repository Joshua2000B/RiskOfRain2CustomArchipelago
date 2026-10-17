using System.Collections.Generic;
using System.Linq;
using RoR2;
using RoR2.EntitlementManagement;
using RoR2.ExpansionManagement;
using ROR2Challenges.Safety;

namespace ROR2Challenges.Connection
{
    /// <summary>
    /// The seed's logic assumes a fixed set of expansions (slot data "enabled_expansions"). At run start
    /// this warns when the run's expansions differ from the seed's, and says when one isn't owned.
    /// (Ownership is only known reliably once the game has resolved entitlements, which can be after
    /// sign-in, so it isn't checked on connect.)
    /// </summary>
    internal static class ExpansionCheck
    {
        private static HashSet<string> _seedExpansions;

        internal static void Install()
        {
            Run.onRunStartGlobal += OnRunStart;
        }

        private static string Name(ExpansionDef def) => ((UnityEngine.ScriptableObject)def).name;

        private static string Display(ExpansionDef def) => Language.GetString(def.nameToken);

        private static bool Owned(ExpansionDef def) =>
            !def.requiredEntitlement || EntitlementManager.localUserEntitlementTracker == null
            || EntitlementManager.localUserEntitlementTracker.AnyUserHasEntitlement(def.requiredEntitlement);

        /// <summary>Records the seed's expansions. Warns about ones this game version doesn't know.</summary>
        internal static void Configure(IEnumerable<string> names)
        {
            _seedExpansions = new HashSet<string>(names);
            var known = new HashSet<string>(ExpansionCatalog.expansionDefs.Where(def => def).Select(Name));
            var unknown = _seedExpansions.Where(n => !known.Contains(n)).OrderBy(n => n).ToList();
            if (unknown.Count > 0)
                Notify.Chat($"<color=#ff7c7c>This seed uses expansions this game version doesn't have: {string.Join(", ", unknown)}.</color>");
        }

        private static void OnRunStart(Run run)
        {
            if (!ProfileGuard.IsActive || _seedExpansions == null || !ApConnection.IsConnected) return;
            var defs = ExpansionCatalog.expansionDefs.Where(def => def).ToList();
            var missing = defs.Where(def => _seedExpansions.Contains(Name(def)) && !run.IsExpansionEnabled(def)).ToList();
            var extra = defs.Where(def => !_seedExpansions.Contains(Name(def)) && run.IsExpansionEnabled(def)).Select(Display).ToList();
            var notOwned = missing.Where(def => !Owned(def)).Select(Display).ToList();
            var off = missing.Where(Owned).Select(Display).ToList();
            if (notOwned.Count > 0)
                Notify.Chat($"<color=#ff7c7c>This seed includes {string.Join(", ", notOwned)}, which you don't own.</color> " +
                            "Its environments and challenges are part of the seed's logic, so the seed may not be completable.");
            if (off.Count > 0)
                Notify.Chat($"<color=#ff7c7c>This run has {string.Join(", ", off)} turned off, but the seed expects {(off.Count == 1 ? "it" : "them")}.</color> " +
                            "Turn expansions on in the lobby's settings to reach everything in logic.");
            if (extra.Count > 0)
                Notify.Chat($"This run has {string.Join(", ", extra)} turned on, but the seed doesn't include {(extra.Count == 1 ? "it" : "them")}. " +
                            "That content isn't part of the seed's logic.");
        }
    }
}
