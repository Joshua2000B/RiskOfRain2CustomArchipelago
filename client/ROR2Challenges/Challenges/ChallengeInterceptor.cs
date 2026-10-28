using System;
using RoR2;
using RoR2.Achievements;
using ROR2Challenges.Progress;
using ROR2Challenges.Safety;

namespace ROR2Challenges.Challenges
{
    /// <summary>
    /// Turns challenge completions on the Archipelago profile into checks instead of unlocks.
    ///
    /// Vanilla flow: BaseAchievement.Grant → UserAchievementManager.Update → UserProfile.AddAchievement
    /// (writes achievementsList, pushes Steam) → BaseAchievement.OnGranted (grants the unlockable reward).
    /// On a managed profile we record the completion in the sidecar store and skip both vanilla effects.
    /// Every hook passes straight through for any other profile.
    /// </summary>
    internal static class ChallengeInterceptor
    {
        /// <summary>Raised once per newly completed challenge (achievement identifier).</summary>
        internal static event Action<string> ChallengeCompleted;

        /// <summary>Whether completing a challenge still gives its vanilla lunar coins (seed option).</summary>
        internal static bool AwardLunarCoins = true;

        internal static void Install()
        {
            On.RoR2.UserProfile.HasAchievement += UserProfile_HasAchievement;
            On.RoR2.UserProfile.CanSeeAchievement += UserProfile_CanSeeAchievement;
            On.RoR2.UserProfile.AddAchievement += UserProfile_AddAchievement;
            On.RoR2.Achievements.BaseAchievement.OnGranted += BaseAchievement_OnGranted;
        }

        private static bool UserProfile_HasAchievement(On.RoR2.UserProfile.orig_HasAchievement orig, UserProfile self, string achievementName)
        {
            if (!ProfileGuard.ShouldManage(self)) return orig(self, achievementName);
            return ProgressStore.For(self).CompletedChallenges.Contains(achievementName);
        }

        /// <summary>
        /// Survivor challenges are hidden until their prerequisite achievement is owned. Here a survivor
        /// arrives as an item instead, so owning the prerequisite's reward also counts.
        /// </summary>
        private static bool UserProfile_CanSeeAchievement(On.RoR2.UserProfile.orig_CanSeeAchievement orig, UserProfile self, string achievementName)
        {
            if (!ProfileGuard.ShouldManage(self)) return orig(self, achievementName);

            var store = ProgressStore.For(self);
            if (store.CompletedChallenges.Contains(achievementName)) return true;
            var def = AchievementManager.GetAchievementDef(achievementName);
            if (def == null) return false;
            if (string.IsNullOrEmpty(def.prerequisiteAchievementIdentifier)) return true;
            if (store.CompletedChallenges.Contains(def.prerequisiteAchievementIdentifier)) return true;
            var prerequisite = AchievementManager.GetAchievementDef(def.prerequisiteAchievementIdentifier);
            return prerequisite != null && self.HasUnlockable(prerequisite.unlockableRewardIdentifier);
        }

        private static void UserProfile_AddAchievement(On.RoR2.UserProfile.orig_AddAchievement orig, UserProfile self, string achievementName, bool isExternal)
        {
            if (!ProfileGuard.ShouldManage(self))
            {
                orig(self, achievementName, isExternal);
                return;
            }

            // Deliberately no orig: nothing goes into achievementsList and nothing reaches Steam.
            var store = ProgressStore.For(self);
            if (!store.CompletedChallenges.Add(achievementName)) return;
            store.Save();

            var def = AchievementManager.GetAchievementDef(achievementName);
            var displayName = def != null ? Language.GetString(def.nameToken) : achievementName;
            Notify.Chat($"Challenge complete: <color=#ffd34d>{displayName}</color>");
            if (def != null) UI.ApPopups.ChallengeCompleted(def);
            ChallengeCompleted?.Invoke(achievementName);
        }

        private static void BaseAchievement_OnGranted(On.RoR2.Achievements.BaseAchievement.orig_OnGranted orig, BaseAchievement self)
        {
            var owner = self.owner;
            if (owner == null || !ProfileGuard.ShouldManage(owner.userProfile))
            {
                orig(self);
                return;
            }

            // Skip the vanilla reward (AddUnlockToken + CmdReportUnlock): it is an Archipelago item now.
            // Keep the lunar coin reward the challenge normally gives.
            var def = self.achievementDef;
            var networkUser = owner.localUser?.currentNetworkUser;
            if (AwardLunarCoins && def != null && def.lunarCoinReward != 0 && networkUser)
                networkUser.CallCmdAwardLunarCoins(def.lunarCoinReward);
            Log.Debug($"Suppressed vanilla reward \"{def?.unlockableRewardIdentifier}\" for {def?.identifier}.");
        }
    }
}
