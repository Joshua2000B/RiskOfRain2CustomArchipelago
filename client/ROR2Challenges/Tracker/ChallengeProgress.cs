using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using RoR2;
using RoR2.Achievements;
using ROR2Challenges.Challenges;
using ROR2Challenges.Progress;
using ROR2Challenges.Safety;
using UnityEngine;

namespace ROR2Challenges.Tracker
{
    /// <summary>
    /// What the tracker shows next to a check: the challenge's description and, where something counts
    /// up, how far along it is ("7/20", "3/10 this run").
    ///   Game challenges: only the ones the game reports progress for (lifetime stat milestones such as
    ///   I Love Dying!, Logbook entries, ...); the count is the game's progress times its requirement.
    ///   The mod's own challenges (custom:, skillch:): their trackers' counts.
    /// </summary>
    internal static class ChallengeProgress
    {
        private static readonly FieldInfo AchievementsList =
            typeof(UserAchievementManager).GetField("achievementsList", BindingFlags.Instance | BindingFlags.NonPublic);

        internal static string Description(string key)
        {
            if (key.StartsWith("ach:"))
            {
                var def = AchievementManager.GetAchievementDef(key.Substring(4));
                return def != null ? Language.GetString(def.descriptionToken) : null;
            }
            if (key.StartsWith("code:")) return ArtifactCodes.Description(key);
            if (key.StartsWith("shop:")) return Interactables.NewtShop.Description(key);
            if (key == "complete:env:arena") return "Finish all nine Cell Vents.";
            if (key == "complete:env:voidstage") return "Finish all four Deep Void Signals.";
            if (Winnowings.Contains(key)) return "Finish a trial here.";
            var spec = CustomSpec(key);
            return spec?.Description;
        }

        /// <summary>The Stage Complete checks of the Winnowings.</summary>
        private static readonly string[] Winnowings = { "complete:scene:soul1", "complete:scene:sad1", "complete:scene:surv2" };

        /// <summary>"7/20", "3/10 this run", or null when nothing counts up.</summary>
        internal static string Count(string key)
        {
            if (key.StartsWith("ach:")) return AchievementCount(key.Substring(4));
            var spec = CustomSpec(key);
            if (spec == null) return null;
            var text = CustomChallenges.ProgressText(key, spec).Trim();
            return text.Length > 2 ? text.Substring(1, text.Length - 2) : null; // without its parentheses
        }

        private static CustomChallengeSpec CustomSpec(string key)
        {
            if (!key.StartsWith("custom:") && !key.StartsWith("skillch:") || ProfileGuard.ActiveProfile == null) return null;
            return ProgressStore.For(ProfileGuard.ActiveProfile).CustomChallenges.TryGetValue(key, out var spec) ? spec : null;
        }

        private static string AchievementCount(string identifier)
        {
            var user = LocalUserManager.GetFirstLocalUser();
            var def = AchievementManager.GetAchievementDef(identifier);
            if (user == null || def == null || AchievementsList == null) return null;
            var manager = AchievementManager.GetUserAchievementManager(user);
            var achievement = (AchievementsList.GetValue(manager) as IEnumerable)?.OfType<BaseAchievement>()
                .FirstOrDefault(a => a.achievementDef == def);
            if (achievement == null) return null;
            var type = achievement.GetType();
            var reports = type.GetMethod(nameof(BaseAchievement.ProgressForAchievement))?.DeclaringType != typeof(BaseAchievement);
            if (!reports) return null;
            float progress;
            try
            {
                progress = Mathf.Clamp01(achievement.ProgressForAchievement());
            }
            catch (Exception)
            {
                return null;
            }
            var requirement = Requirement(achievement, type);
            if (requirement <= 0) return $"{progress * 100f:0}%";
            return $"{Mathf.RoundToInt(progress * requirement)}/{requirement}";
        }

        /// <summary>
        /// The count the achievement needs: statRequirement (stat milestones) or its "requirement" field
        /// (a constant in most), found by reflection; 0 if it has neither.
        /// </summary>
        private static long Requirement(BaseAchievement achievement, Type type)
        {
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
            try
            {
                for (var t = type; t != null && t != typeof(BaseAchievement); t = t.BaseType)
                {
                    var property = t.GetProperty("statRequirement", flags);
                    if (property != null) return Convert.ToInt64(property.GetValue(achievement));
                    var field = t.GetField("requirement", flags);
                    if (field != null) return Convert.ToInt64(field.IsLiteral ? field.GetRawConstantValue() : field.GetValue(achievement));
                }
            }
            catch (Exception)
            {
                // Not a number after all: show a percentage.
            }
            return 0;
        }
    }
}
