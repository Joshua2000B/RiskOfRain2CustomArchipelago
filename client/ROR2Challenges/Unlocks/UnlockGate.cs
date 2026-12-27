using System.Collections.Generic;
using System.Linq;
using RoR2;
using ROR2Challenges.Safety;
using UnityEngine.Networking;

namespace ROR2Challenges.Unlocks
{
    /// <summary>
    /// Every unlockable that some challenge rewards is "Archipelago-managed": on the Archipelago profile it
    /// may only arrive through <see cref="Grant"/> (an Archipelago item). All other unlock paths for these
    /// (challenge rewards, artifact pickups, the game re-granting rewards of owned challenges, end-of-run
    /// stat merges) funnel through UserProfile.GrantUnlockable and are refused here. Unlockables that are
    /// not challenge rewards (logs, newt altars, Eclipse levels, …) behave as usual.
    /// </summary>
    internal static class UnlockGate
    {
        private static HashSet<UnlockableIndex> _managed;
        private static bool _granting;

        internal static void Install()
        {
            On.RoR2.UserProfile.GrantUnlockable += UserProfile_GrantUnlockable;
            NetworkUser.onNetworkUserUnlockablesUpdated += OnNetworkUserUnlockablesUpdated;
        }

        /// <summary>
        /// Server side: when a player's unlock list changes mid-run, refresh the run's unlock availability,
        /// then its drop lists (ItemPoolGate adds the newly unlocked items, which the lobby's rule book
        /// left out).
        /// </summary>
        private static void OnNetworkUserUnlockablesUpdated(NetworkUser networkUser)
        {
            if (!ProfileGuard.IsActive || !NetworkServer.active || !Run.instance) return;
            Run.instance.RefreshUnlockAvailability();
            Log.Debug("Refreshed run unlock availability after an unlock update.");
            ItemPoolGate.RefreshRun();
        }

        internal static bool IsManaged(UnlockableDef def)
        {
            if (!def) return false;
            if (_managed == null)
            {
                _managed = new HashSet<UnlockableIndex>();
                foreach (var id in AchievementManager.readOnlyAchievementIdentifiers)
                {
                    var reward = AchievementManager.GetAchievementDef(id)?.unlockableRewardIdentifier;
                    var rewardDef = string.IsNullOrEmpty(reward) ? null : UnlockableCatalog.GetUnlockableDef(reward);
                    if (rewardDef) _managed.Add(rewardDef.index);
                }
                Log.Info($"{_managed.Count} unlockables are Archipelago-managed.");
            }
            return _managed.Contains(def.index);
        }

        /// <summary>Managed unlockables the profile currently has.</summary>
        internal static List<UnlockableDef> ManagedUnlocksOn(UserProfile profile)
        {
            var result = new List<UnlockableDef>();
            var sheet = profile.statSheet;
            for (var i = 0; i < sheet.GetUnlockableCount(); i++)
            {
                var def = sheet.GetUnlockable(i);
                if (IsManaged(def)) result.Add(def);
            }
            return result.OrderBy(d => d.cachedName).ToList();
        }

        private static void UserProfile_GrantUnlockable(On.RoR2.UserProfile.orig_GrantUnlockable orig, UserProfile self, UnlockableDef unlockableDef)
        {
            if (!_granting && ProfileGuard.ShouldManage(self) && IsManaged(unlockableDef))
            {
                Log.Info($"Refused vanilla unlock of Archipelago-managed \"{unlockableDef.cachedName}\".");
                return;
            }
            orig(self, unlockableDef);
        }

        /// <summary>
        /// Gives the active Archipelago profile an unlockable (what receiving an Archipelago item does).
        /// Idempotent. Returns false if there is no active profile or the name is unknown.
        /// </summary>
        internal static bool Grant(string unlockableName, bool announce = true)
        {
            var profile = ProfileGuard.ActiveProfile;
            if (profile == null) return false;
            var def = UnlockableCatalog.GetUnlockableDef(unlockableName);
            if (!def) return false;
            if (profile.HasUnlockable(def)) return true;

            _granting = true;
            try
            {
                profile.GrantUnlockable(def);
            }
            finally
            {
                _granting = false;
            }

            SkillGate.OnUnlockableGranted(def);
            RefreshAfterUnlock();
            if (announce) Notify.Chat($"Unlocked: <color=#7cf0ff>{Language.GetString(def.nameToken)}</color> ({def.cachedName})");
            return true;
        }

        /// <summary>Pushes the profile's unlock list to the server so the lobby and the current run see it.</summary>
        private static void RefreshAfterUnlock()
        {
            var networkUser = LocalUserManager.GetFirstLocalUser()?.currentNetworkUser;
            if (networkUser && NetworkClient.active)
                networkUser.SendServerUnlockables();
            // The server applies the list asynchronously; OnNetworkUserUnlockablesUpdated takes it from there.
        }
    }
}
