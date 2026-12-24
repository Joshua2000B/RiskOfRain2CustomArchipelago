using System.Collections.Generic;
using System.Linq;
using ROR2Challenges.Connection;
using ROR2Challenges.UI;

namespace ROR2Challenges.Tracker
{
    /// <summary>
    /// Check counts for choosing what to play, from the same logic as the TAB tracker
    /// (<see cref="TrackerLogic"/>): per survivor on the character select screen (<see cref="SurvivorChecksTab"/>),
    /// and per stage above the Lunar Seers (<see cref="SeerLabels"/>).
    /// </summary>
    internal static class CheckCounts
    {
        internal sealed class SurvivorChecks
        {
            /// <summary>Checks this survivor can do that no survivor in particular could (wins, survivor challenges, ...).</summary>
            public List<string> AsSurvivor = new List<string>();

            /// <summary>Checks in logic for any survivor.</summary>
            public List<string> AnySurvivor = new List<string>();
        }

        private static string _stamp;
        private static HashSet<long> _items = new HashSet<long>();
        private static HashSet<long> _done = new HashSet<long>();
        private static List<string> _open = new List<string>();
        private static List<string> _anySurvivor;
        private static readonly Dictionary<string, SurvivorChecks> Survivors = new Dictionary<string, SurvivorChecks>();
        private static readonly Dictionary<string, List<string>> Stages = new Dictionary<string, List<string>>();

        /// <summary>Unchecked locations the tracker lists (visits left out: arriving is the check).</summary>
        internal static IEnumerable<string> OpenKeys()
        {
            var done = ApConnection.CheckedLocationIds();
            return ApConnection.LocationIds.Where(p => !p.Key.StartsWith("visit:") && !done.Contains(p.Value)).Select(p => p.Key);
        }

        /// <summary>Starts over when items arrive or checks are done (results are kept until then).</summary>
        private static TrackerLogic Begin()
        {
            var logic = TrackerPanel.Logic;
            if (logic == null) return null;
            var items = ApConnection.ReceivedItemIds();
            var done = ApConnection.CheckedLocationIds();
            var stamp = $"{items.Count}/{done.Count}/{logic.GetHashCode()}/{Challenges.ArtifactCodes.Version}";
            if (stamp == _stamp) return logic;
            _stamp = stamp;
            _items = items;
            _done = done;
            _open = ApConnection.LocationIds.Where(p => !p.Key.StartsWith("visit:") && !done.Contains(p.Value)).Select(p => p.Key).ToList();
            _anySurvivor = null;
            Survivors.Clear();
            Stages.Clear();
            return logic;
        }

        /// <summary>What a survivor can check this run, wherever logic can take you; null without tracker logic.</summary>
        internal static SurvivorChecks ForSurvivor(string body)
        {
            var logic = Begin();
            if (logic == null || body == null) return null;
            if (Survivors.TryGetValue(body, out var checks)) return checks;
            if (_anySurvivor == null)
                _anySurvivor = logic.Achievable(new TrackerLogic.Moment { Items = _items, AnyEnvironment = true }, _open);
            var any = new HashSet<string>(_anySurvivor);
            var mine = logic.Achievable(new TrackerLogic.Moment { Items = _items, Body = body, AnyEnvironment = true }, _open);
            checks = new SurvivorChecks { AsSurvivor = mine.Where(key => !any.Contains(key)).ToList(), AnySurvivor = _anySurvivor };
            Survivors[body] = checks;
            return checks;
        }

        /// <summary>
        /// What you could check on arriving at a scene with that many stages cleared, as that survivor: the
        /// tracker's "This stage" list there, plus the scene's visit if it's still open. Null without tracker logic.
        /// </summary>
        internal static List<string> ForStage(string scene, int stagesCleared, string body)
        {
            var logic = Begin();
            if (logic == null || scene == null) return null;
            var cacheKey = $"{scene}/{stagesCleared}/{body}";
            if (Stages.TryGetValue(cacheKey, out var keys)) return keys;
            var moment = new TrackerLogic.Moment
            {
                Items = _items, Body = body, Environment = TrackerPanel.BaseScene(scene), StagesCleared = stagesCleared,
            };
            keys = logic.Achievable(moment, _open).Where(key => logic.StageBound(key) && ApConnection.OnThisVariant(key, scene)).ToList();
            var visit = ApConnection.VisitKey(scene);
            if (visit != null && !_done.Contains(ApConnection.LocationIds[visit])) keys.Add(visit);
            Stages[cacheKey] = keys;
            return keys;
        }
    }
}
