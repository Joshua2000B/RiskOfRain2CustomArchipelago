using System.Collections.Generic;
using RoR2;
using RoR2.Achievements;
using RoR2.Achievements.Artifacts;
using ROR2Challenges.Safety;
using UnityEngine.Networking;

namespace ROR2Challenges.Challenges
{
    /// <summary>
    /// Artifact trials ("Trial of X", "Experienced Rebirth") are detected in vanilla by the profile
    /// <em>owning</em> the artifact's unlockable. On the Archipelago profile that's wrong both ways:
    /// receiving "Artifact: X" from Archipelago would complete the trial, and actually completing the trial
    /// would never be noticed, because the vanilla artifact unlock is refused (it's an Archipelago item)
    /// and the run skips the grant entirely once everyone already has the artifact.
    ///
    /// Instead, the trial counts when the game hands the artifact out (artifact pickup in Bulwark's Ambry,
    /// the Shrine of Rebirth), and ownership-based grants of these trackers are ignored.
    /// </summary>
    internal static class ArtifactTrials
    {
        private static readonly HashSet<string> Earned = new HashSet<string>();

        internal static void Install()
        {
            On.RoR2.Run.GrantUnlockToAllParticipatingPlayers_UnlockableDef += Run_GrantUnlockToAll;
            On.RoR2.Run.GrantUnlockToSinglePlayer_UnlockableDef_CharacterBody += Run_GrantUnlockToSingle;
            On.RoR2.Achievements.BaseAchievement.Grant += BaseAchievement_Grant;
        }

        private static void Run_GrantUnlockToAll(On.RoR2.Run.orig_GrantUnlockToAllParticipatingPlayers_UnlockableDef orig, Run self, UnlockableDef unlockableDef)
        {
            OnGameGrantedUnlock(unlockableDef);
            orig(self, unlockableDef);
        }

        private static void Run_GrantUnlockToSingle(On.RoR2.Run.orig_GrantUnlockToSinglePlayer_UnlockableDef_CharacterBody orig, Run self, UnlockableDef unlockableDef, CharacterBody body)
        {
            OnGameGrantedUnlock(unlockableDef);
            orig(self, unlockableDef, body);
        }

        /// <summary>Server side, single player: the local user earned whatever the game is handing out.</summary>
        private static void OnGameGrantedUnlock(UnlockableDef unlockableDef)
        {
            if (!ProfileGuard.IsActive || !NetworkServer.active || !unlockableDef) return;
            var achievement = AchievementManager.GetAchievementDefFromUnlockable(unlockableDef.cachedName);
            if (achievement == null || !typeof(BaseObtainArtifactAchievement).IsAssignableFrom(achievement.type)) return;

            Earned.Add(achievement.identifier);
            var localUser = LocalUserManager.GetFirstLocalUser();
            var manager = localUser != null ? AchievementManager.GetUserAchievementManager(localUser) : null;
            Log.Info($"Artifact trial earned: {achievement.identifier}.");
            manager?.GrantAchievement(achievement);
        }

        private static void BaseAchievement_Grant(On.RoR2.Achievements.BaseAchievement.orig_Grant orig, BaseAchievement self)
        {
            if (self is BaseObtainArtifactAchievement && self.owner != null && ProfileGuard.ShouldManage(self.owner.userProfile)
                && self.achievementDef != null && !Earned.Contains(self.achievementDef.identifier))
            {
                // Owning the artifact (e.g. received from Archipelago) is not completing its trial.
                return;
            }
            orig(self);
        }
    }
}
