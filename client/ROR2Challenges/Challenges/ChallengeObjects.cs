using RoR2;
using ROR2Challenges.Progress;
using ROR2Challenges.Safety;
using ROR2Challenges.Unlocks;
using UnityEngine;

namespace ROR2Challenges.Challenges
{
    /// <summary>
    /// Some challenge objects in the world (N'kuhana's altar, survivors waiting to be freed, ...) are hidden
    /// by the game once the challenge's reward is unlocked. Here rewards arrive as Archipelago items long
    /// before the challenge is done, so for Archipelago-managed unlockables "hide once unlocked" must mean
    /// "hide once the challenge is completed". Rules that show content <em>because</em> something is
    /// unlocked keep using the real unlock.
    /// </summary>
    internal static class ChallengeObjects
    {
        internal static void Install()
        {
            On.RoR2.GameObjectUnlockableFilter.ShouldShowGameObject += GameObjectUnlockableFilter_ShouldShowGameObject;
            On.RoR2.HideObjectsIfUnlockable.CheckAgainstUnlockables += HideObjectsIfUnlockable_CheckAgainstUnlockables;
            On.RoR2.DestroyIfNoUnlockable.Awake += DestroyIfNoUnlockable_Awake;
        }

        /// <summary>True when the challenge that normally rewards this unlockable has been completed.</summary>
        private static bool ChallengeDone(UnlockableDef unlockable)
        {
            var achievement = AchievementManager.GetAchievementDefFromUnlockable(unlockable.cachedName);
            return achievement != null && ProgressStore.For(ProfileGuard.ActiveProfile).CompletedChallenges.Contains(achievement.identifier);
        }

        private static bool Managed(UnlockableDef unlockable) =>
            ProfileGuard.IsActive && unlockable && UnlockGate.IsManaged(unlockable);

#pragma warning disable CS0618 // the game still reads its obsolete string fields
        private static bool GameObjectUnlockableFilter_ShouldShowGameObject(On.RoR2.GameObjectUnlockableFilter.orig_ShouldShowGameObject orig, GameObjectUnlockableFilter self)
        {
            if (!ProfileGuard.IsActive || !Run.instance) return orig(self);
            if (!self.requiredUnlockableDef && !string.IsNullOrEmpty(self.requiredUnlockable))
            {
                self.requiredUnlockableDef = UnlockableCatalog.GetUnlockableDef(self.requiredUnlockable);
                self.requiredUnlockable = null;
            }
            if (!self.forbiddenUnlockableDef && !string.IsNullOrEmpty(self.forbiddenUnlockable))
            {
                self.forbiddenUnlockableDef = UnlockableCatalog.GetUnlockableDef(self.forbiddenUnlockable);
                self.forbiddenUnlockable = null;
            }
#pragma warning restore CS0618
            var forbidden = self.forbiddenUnlockableDef;
            if (!Managed(forbidden)) return orig(self);

            var required = !self.requiredUnlockableDef || Run.instance.IsUnlockableUnlocked(self.requiredUnlockableDef);
            var show = required && !ChallengeDone(forbidden);
            Log.Debug($"Challenge object {self.name}: hidden once {forbidden.cachedName}'s challenge is done -> {(show ? "shown" : "hidden")}.");
            return show;
        }

        private static void HideObjectsIfUnlockable_CheckAgainstUnlockables(On.RoR2.HideObjectsIfUnlockable.orig_CheckAgainstUnlockables orig, HideObjectsIfUnlockable self, UserProfile userProfile)
        {
            if (!ProfileGuard.ShouldManage(userProfile))
            {
                orig(self, userProfile);
                return;
            }
            foreach (var pair in self.pairs)
            {
                if (!pair.gameObject) continue;
                // idealState false = "show while not unlocked", i.e. a challenge object.
                var unlocked = !pair.idealState && Managed(pair.unlockableDef)
                    ? ChallengeDone(pair.unlockableDef)
                    : userProfile.HasUnlockable(pair.unlockableDef);
                pair.gameObject.SetActive(unlocked == pair.idealState);
            }
        }

        private static void DestroyIfNoUnlockable_Awake(On.RoR2.DestroyIfNoUnlockable.orig_Awake orig, DestroyIfNoUnlockable self)
        {
            // targetState true = "destroy once unlocked", i.e. a challenge object.
            if (!self.targetState || !Managed(self.requiredUnlockable) || !Run.instance)
            {
                orig(self);
                return;
            }
            if (ChallengeDone(self.requiredUnlockable))
                Object.Destroy(self.gameObject);
        }
    }
}
