using System.Linq;
using RoR2;

namespace ROR2Challenges.Safety
{
    /// <summary>
    /// Stops platform (Steam/Epic) achievements from being granted while a profile named "Archipelago"
    /// is involved. Calls made for any other profile pass through untouched.
    ///
    /// The game reaches the platform from two places: UserProfile.AddAchievement(isExternal: true) and
    /// UserProfile.OnLogin(), which re-pushes every stored achievement each time a profile logs in.
    /// </summary>
    internal static class SteamAchievementGuard
    {
        private static UserProfile _profileLoggingIn;

        internal static void Install()
        {
            On.RoR2.UserProfile.OnLogin += UserProfile_OnLogin;
            On.RoR2.AchievementSystemSteam.AddAchievement += AchievementSystemSteam_AddAchievement;
            On.RoR2.AchievementSystemEOS.AddAchievement += AchievementSystemEOS_AddAchievement;
        }

        private static void UserProfile_OnLogin(On.RoR2.UserProfile.orig_OnLogin orig, UserProfile self)
        {
            var previous = _profileLoggingIn;
            _profileLoggingIn = self;
            try
            {
                orig(self);
            }
            finally
            {
                _profileLoggingIn = previous;
            }
        }

        private static bool ShouldBlock()
        {
            if (ProfileGuard.IsArchipelagoProfile(_profileLoggingIn)) return true;
            return LocalUserManager.readOnlyLocalUsersList.Any(u => ProfileGuard.IsArchipelagoProfile(u?.userProfile));
        }

        private static void AchievementSystemSteam_AddAchievement(On.RoR2.AchievementSystemSteam.orig_AddAchievement orig, AchievementSystemSteam self, string achievementName)
        {
            if (ShouldBlock())
            {
                Log.Warning($"Blocked Steam achievement \"{achievementName}\" because an Archipelago profile is involved.");
                return;
            }
            orig(self, achievementName);
        }

        private static void AchievementSystemEOS_AddAchievement(On.RoR2.AchievementSystemEOS.orig_AddAchievement orig, AchievementSystemEOS self, string achievementName)
        {
            if (ShouldBlock())
            {
                Log.Warning($"Blocked Epic achievement \"{achievementName}\" because an Archipelago profile is involved.");
                return;
            }
            orig(self, achievementName);
        }
    }
}
