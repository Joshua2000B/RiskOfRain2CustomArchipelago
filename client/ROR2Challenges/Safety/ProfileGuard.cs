using System;
using RoR2;

namespace ROR2Challenges.Safety
{
    /// <summary>
    /// The single gate every feature must pass through. The mod only ever acts while exactly one local
    /// user is signed in, that user's profile is named exactly "Archipelago", and this session's profile
    /// backup succeeded. On every other profile the mod is inert.
    /// </summary>
    internal static class ProfileGuard
    {
        internal const string RequiredProfileName = "Archipelago";

        /// <summary>The signed-in Archipelago profile, or null when the mod must stay inert.</summary>
        internal static UserProfile ActiveProfile { get; private set; }

        internal static bool IsActive => ActiveProfile != null;

        /// <summary>Raised on the main thread when the mod may start acting on <see cref="ActiveProfile"/>.</summary>
        internal static event Action<UserProfile> Activated;

        /// <summary>Raised on the main thread when the mod must stop acting (sign-out or profile switch).</summary>
        internal static event Action<UserProfile> Deactivated;

        internal static bool IsArchipelagoProfile(UserProfile profile) =>
            profile != null && string.Equals(profile.name, RequiredProfileName, StringComparison.Ordinal);

        /// <summary>True when the given profile is the active, safety-checked Archipelago profile.</summary>
        internal static bool IsActiveProfile(UserProfile profile) =>
            profile != null && ReferenceEquals(profile, ActiveProfile);

        /// <summary>
        /// Whether profile-level hooks may act on this profile. Unlike <see cref="IsActiveProfile"/>, this
        /// does not depend on sign-in event order: the game installs achievement trackers in its own
        /// sign-in handler, which can run before ours.
        /// </summary>
        internal static bool ShouldManage(UserProfile profile) =>
            IsArchipelagoProfile(profile)
            && ProfileBackup.Succeeded
            && LocalUserManager.readOnlyLocalUsersList.Count <= 1;

        internal static void Init()
        {
            LocalUserManager.onUserSignIn += OnUserSignIn;
            LocalUserManager.onUserSignOut += OnUserSignOut;
        }

        private static void OnUserSignIn(LocalUser localUser)
        {
            Reevaluate();
        }

        private static void OnUserSignOut(LocalUser localUser)
        {
            if (localUser?.userProfile != null && ReferenceEquals(localUser.userProfile, ActiveProfile))
                Deactivate("profile signed out");
            Reevaluate();
        }

        private static void Reevaluate()
        {
            var users = LocalUserManager.readOnlyLocalUsersList;
            if (users.Count != 1)
            {
                if (IsActive) Deactivate($"{users.Count} local users signed in");
                if (users.Count > 1) Log.Info("More than one local user is signed in; the mod stays inert.");
                return;
            }

            var profile = users[0].userProfile;
            if (!IsArchipelagoProfile(profile))
            {
                if (IsActive) Deactivate("a different profile is signed in");
                Log.Info($"Signed-in profile is not named \"{RequiredProfileName}\"; the mod stays inert.");
                return;
            }

            if (!ProfileBackup.Succeeded)
            {
                Log.Error($"Profile \"{RequiredProfileName}\" signed in, but this session's profile backup did not succeed. The mod stays inert.");
                return;
            }

            if (ReferenceEquals(profile, ActiveProfile)) return;
            ActiveProfile = profile;
            Log.Message($"Archipelago profile active ({profile.fileName}).");
            Activated?.Invoke(profile);
        }

        private static void Deactivate(string reason)
        {
            var previous = ActiveProfile;
            ActiveProfile = null;
            Log.Message($"Archipelago profile inactive: {reason}.");
            Deactivated?.Invoke(previous);
        }
    }
}
