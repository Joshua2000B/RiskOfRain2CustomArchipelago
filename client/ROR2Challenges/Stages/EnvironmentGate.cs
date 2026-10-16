using RoR2;
using ROR2Challenges.Progress;
using ROR2Challenges.Safety;

namespace ROR2Challenges.Stages
{
    /// <summary>
    /// Spike version of environment gating: blocks scenes listed in the dev blocklist (ap_dev_block).
    /// The real gate will invert this to "only received environments", and cover portals, seers,
    /// the artifact portal and fallbacks when nothing is available (see docs/design/client-mod.md).
    /// </summary>
    internal static class EnvironmentGate
    {
        internal static void Install()
        {
            On.RoR2.Run.CanPickStage += Run_CanPickStage;
        }

        internal static bool IsBlocked(SceneDef scene) =>
            ProfileGuard.IsActive && scene && ProgressStore.For(ProfileGuard.ActiveProfile).DevBlockedScenes.Contains(scene.cachedName);

        private static bool Run_CanPickStage(On.RoR2.Run.orig_CanPickStage orig, Run self, SceneDef sceneDef)
        {
            if (IsBlocked(sceneDef))
            {
                Log.Info($"Environment gate: blocked {sceneDef.cachedName}.");
                return false;
            }
            return orig(self, sceneDef);
        }
    }
}
