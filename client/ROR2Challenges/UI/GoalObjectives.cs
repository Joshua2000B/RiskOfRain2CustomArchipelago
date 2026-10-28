using System.Collections.Generic;
using System.Linq;
using RoR2;
using RoR2.UI;
using ROR2Challenges.Connection;
using ROR2Challenges.Safety;
using UnityEngine;

namespace ROR2Challenges.UI
{
    /// <summary>
    /// Goal progress in the HUD's objective panel (M12), one line per enabled goal part, below the
    /// game's own objectives, checked off when done. During the Solus Wing's last phase ("YOU WILL NOT
    /// LEAVE ALIVE") ours glitch the same way. Only while connected, since the progress comes from
    /// the server's checked locations.
    /// </summary>
    internal static class GoalObjectives
    {
        private const float RefreshEvery = 0.5f;

        private static readonly Dictionary<string, GoalPartSource> Sources = new Dictionary<string, GoalPartSource>();
        private static List<(string Part, int Done, int Needed)> _progress;
        private static float _refreshAt;

        /// <summary>Dev: glitch our lines as if the Solus Wing's last phase were on (ap_dev_glitch).</summary>
        internal static bool ForceGlitch;

        internal static void Install()
        {
            ObjectivePanelController.collectObjectiveSources += Collect;
        }

        private static List<(string Part, int Done, int Needed)> Progress()
        {
            if (Time.unscaledTime >= _refreshAt)
            {
                _progress = ProfileGuard.IsActive ? ApConnection.GoalProgress() : null;
                _refreshAt = Time.unscaledTime + RefreshEvery;
            }
            return _progress;
        }

        internal static (int Done, int Needed) Part(string part)
        {
            var found = Progress()?.FirstOrDefault(p => p.Part == part);
            return found.HasValue && found.Value.Part != null ? (found.Value.Done, found.Value.Needed) : (0, 0);
        }

        /// <summary>
        /// The Solus Wing's last phase, by the same test the objective panel uses for its glitched
        /// "YOU WILL NOT LEAVE ALIVE" line; or any glitched generic objective.
        /// </summary>
        internal static bool Glitched
        {
            get
            {
                if (ForceGlitch) return true;
                var haunt = SolutionalHauntReferences.singletonInstance;
                var squad = haunt && haunt.solusWingBossGroup ? haunt.solusWingBossGroup.combatSquad : null;
                if (squad && squad.memberCount > 0 && haunt.desperationManager && haunt.desperationManager.isInDesperation) return true;
                return InstanceTracker.GetInstancesList<GenericObjectiveProvider>().Any(p => p && p.isActiveAndEnabled && p.isGlitched);
            }
        }

        private static void Collect(CharacterMaster viewer, List<ObjectivePanelController.ObjectiveSourceDescriptor> dest)
        {
            var parts = Progress();
            if (parts == null) return;
            foreach (var part in parts)
                dest.Add(new ObjectivePanelController.ObjectiveSourceDescriptor
                {
                    master = viewer,
                    objectiveType = typeof(GoalObjectiveTracker),
                    source = SourceFor(part.Part)
                });
        }

        /// <summary>The panel tells objectives apart by their source object, so each goal part gets one.</summary>
        private static GoalPartSource SourceFor(string part)
        {
            if (Sources.TryGetValue(part, out var source) && source) return source;
            var go = new GameObject($"ArchipelagoGoal ({part})");
            Object.DontDestroyOnLoad(go);
            source = go.AddComponent<GoalPartSource>();
            source.Part = part;
            Sources[part] = source;
            return source;
        }
    }

    internal sealed class GoalPartSource : MonoBehaviour
    {
        public string Part;
    }

    internal sealed class GoalObjectiveTracker : ObjectivePanelController.ObjectiveTracker
    {
        private const string Prefix = "<color=#c47cff>Goal:</color> ";
        private static readonly char[] GlitchChars = { '!', '@', '#', '$', '%', '^', '&', '*', '/' };

        private string _plain;
        private float _nextGlitch;

        private string PartName => (sourceDescriptor.source as GoalPartSource)?.Part;

        public override bool shouldConsiderComplete
        {
            get
            {
                var (done, needed) = GoalObjectives.Part(PartName);
                return needed > 0 && done >= needed;
            }
        }

        private string Plain()
        {
            var (done, needed) = GoalObjectives.Part(PartName);
            done = Mathf.Min(done, needed);
            switch (PartName)
            {
                case "survivor wins": return $"Win as different survivors ({done}/{needed})";
                case "final bosses": return $"Defeat different final bosses ({done}/{needed})";
                case "environments visited": return $"Visit every environment ({done}/{needed})";
                default: return $"{PartName} ({done}/{needed})";
            }
        }

        public override string GenerateString()
        {
            _plain = Plain();
            return Prefix + (GoalObjectives.Glitched ? Glitch(_plain) : _plain);
        }

        public override bool IsDirty()
        {
            if (cachedString == null || Plain() != _plain) return true;
            if (!GoalObjectives.Glitched) return cachedString != Prefix + _plain;
            // Re-glitch now and then, as the game's own glitched objective does.
            if (Time.time < _nextGlitch) return false;
            _nextGlitch = Time.time + Random.Range(0.06f, 0.3f);
            return true;
        }

        private static string Glitch(string text)
        {
            var chars = text.ToCharArray();
            for (var i = 0; i < chars.Length; i++)
                if (!char.IsWhiteSpace(chars[i]) && Random.value < 0.15f)
                    chars[i] = GlitchChars[Random.Range(0, GlitchChars.Length)];
            return new string(chars);
        }

        public override void UpdateStrip()
        {
            base.UpdateStrip();
            // Below the game's own objectives, also those that appear later (the boss, the portal).
            if (stripObject) stripObject.transform.SetAsLastSibling();
        }
    }
}
