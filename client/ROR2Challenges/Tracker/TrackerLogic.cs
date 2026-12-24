using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;

namespace ROR2Challenges.Tracker
{
    /// <summary>
    /// The seed's logic for the in-game tracker (slot data "tracker", from Logic.tracker_data in the
    /// apworld), evaluated against the moment instead of against what is in logic:
    ///   here (a location's own terms)  survivor = the one you're playing; env / place = the stage you're
    ///                                  on (place also needs its stages cleared, counted for real)
    ///   reach (stage N, loop, endings, "run" groups such as Can Win, and what a count adds up over a
    ///   run)                           what logic can reach with the items you have: env / place =
    ///                                  reachable, survivor = playable
    /// Items are the ones received; a location reference ("loc") keeps the mode it was met in. So
    /// Defeat Mithrix shows on Commencement only, while Win as Commando shows all run as Commando.
    /// </summary>
    internal sealed class TrackerLogic
    {
        internal sealed class Node
        {
            public string Kind;
            public string Text;
            public long Number;
            public Node[] Children = Array.Empty<Node>();
        }

        /// <summary>The moment the tracker is about.</summary>
        internal sealed class Moment
        {
            public HashSet<long> Items = new HashSet<long>();
            public string Body;         // the survivor's body ("EngiBody"), or null
            public string Environment;  // the environment's base scene ("lakes" on Viscous Falls), or null
            public int StagesCleared;

            /// <summary>No stage in particular (character select): env / place count where logic can
            /// reach them, as in reach mode; survivor still means the one asked about.</summary>
            public bool AnyEnvironment;
        }

        internal readonly Dictionary<string, Node> Locations = new Dictionary<string, Node>();
        private Dictionary<string, Node> _drones; // broken drone's spawn card -> buying it; null for older seeds
        private readonly Dictionary<string, Node> _refs = new Dictionary<string, Node>();
        private readonly Dictionary<string, Node> _endings = new Dictionary<string, Node>();
        private readonly Dictionary<string, Node> _environments = new Dictionary<string, Node>();
        private readonly Dictionary<string, int> _tiers = new Dictionary<string, int>();
        private readonly HashSet<string> _floating = new HashSet<string>();
        private readonly Dictionary<string, bool> _stageBound = new Dictionary<string, bool>();

        // Per evaluation.
        private Moment _moment;
        private HashSet<string> _reachable = new HashSet<string>();
        private readonly Dictionary<string, bool> _hereCache = new Dictionary<string, bool>();
        private readonly Dictionary<string, bool> _reachCache = new Dictionary<string, bool>();

        internal static TrackerLogic Parse(JObject data)
        {
            var logic = new TrackerLogic();
            foreach (var p in ((JObject)data["locations"]).Properties()) logic.Locations[p.Name] = ParseNode((JArray)p.Value);
            foreach (var p in ((JObject)data["refs"]).Properties()) logic._refs[p.Name] = ParseNode((JArray)p.Value);
            foreach (var p in ((JObject)data["endings"]).Properties()) logic._endings[p.Name] = ParseNode((JArray)p.Value);
            foreach (var p in ((JObject)data["environments"]).Properties()) logic._environments[p.Name] = ParseNode((JArray)p.Value);
            foreach (var p in ((JObject)data["tiers"]).Properties()) logic._tiers[p.Name] = p.Value.Value<int>();
            foreach (var scene in ((JArray)data["floating"]).Values<string>()) logic._floating.Add(scene);
            if (data["drones"] is JObject drones) logic._drones = drones.Properties().ToDictionary(p => p.Name, p => ParseNode((JArray)p.Value));
            return logic;
        }

        private static Node ParseNode(JArray array)
        {
            var node = new Node { Kind = array[0].Value<string>() };
            switch (node.Kind)
            {
                case "and":
                case "or":
                    node.Children = array.Skip(1).Select(c => ParseNode((JArray)c)).ToArray();
                    break;
                case "count":
                    node.Number = array[1].Value<long>();
                    node.Children = array.Skip(2).Select(c => ParseNode((JArray)c)).ToArray();
                    break;
                case "item":
                case "stage":
                    node.Number = array[1].Value<long>();
                    break;
                case "run":
                    node.Children = new[] { ParseNode((JArray)array[1]) };
                    break;
                case "survivor":
                    node.Text = array[1].Value<string>();
                    node.Number = array[2].Value<long>();
                    break;
                case "place":
                    node.Text = array[1].Value<string>();
                    node.Number = array[2].Value<long>();
                    break;
                case "env":
                case "loc":
                case "ending":
                    node.Text = array[1].Value<string>();
                    break;
            }
            return node;
        }

        /// <summary>The locations achievable at this moment (of those asked about).</summary>
        internal List<string> Achievable(Moment moment, IEnumerable<string> keys)
        {
            Begin(moment);
            return keys.Where(key => Locations.TryGetValue(key, out var node) && (key.StartsWith("code:") ? Code(key, node) : Here(node))).ToList();
        }

        /// <summary>
        /// An artifact code check goes on over several stages (tablet, generator), so every environment counts where
        /// logic can reach it; <see cref="Connection.ApConnection.OnThisVariant"/> knows the stages it's listed on. A known code
        /// no longer needs the survivor who could get to its tablet.
        /// </summary>
        private bool Code(string key, Node node)
        {
            if (Challenges.ArtifactCodes.Known(key)) return Reach(node);
            var anywhere = _moment.AnyEnvironment;
            _moment.AnyEnvironment = true;
            var doable = Here(node);
            _moment.AnyEnvironment = anywhere;
            return doable;
        }

        /// <summary>
        /// The drones (by broken drone spawn card) logic can buy somewhere in a run with these items:
        /// unlocked, and a stage it appears on in reach. Null for seeds from before this data.
        /// </summary>
        internal HashSet<string> ReachableDrones(HashSet<long> items)
        {
            if (_drones == null) return null;
            Begin(new Moment { Items = items });
            return new HashSet<string>(_drones.Where(p => Reach(p.Value)).Select(p => p.Key), StringComparer.Ordinal);
        }

        /// <summary>Whether a location depends on the stage you're on (a place or environment of its own).</summary>
        internal bool StageBound(string key)
        {
            if (_stageBound.TryGetValue(key, out var bound)) return bound;
            _stageBound[key] = false; // a reference cycle counts as not bound
            bound = Locations.TryGetValue(key, out var node) && StageBound(node);
            _stageBound[key] = bound;
            return bound;
        }

        private bool StageBound(Node node)
        {
            switch (node.Kind)
            {
                case "env":
                case "place":
                    return true;
                case "and":
                case "or":
                    return node.Children.Any(StageBound);
                case "loc":
                    if (_stageBound.TryGetValue("loc:" + node.Text, out var bound)) return bound;
                    _stageBound["loc:" + node.Text] = false;
                    bound = StageBound(Block(node.Text));
                    _stageBound["loc:" + node.Text] = bound;
                    return bound;
                default:
                    return false;
            }
        }

        private void Begin(Moment moment)
        {
            _moment = moment;
            // The environments logic can reach with these items: grow the set until nothing new gets in.
            _reachable = new HashSet<string>();
            bool grew;
            do
            {
                grew = false;
                _reachCache.Clear();
                foreach (var pair in _environments)
                {
                    if (_reachable.Contains(pair.Key) || !Reach(pair.Value)) continue;
                    _reachable.Add(pair.Key);
                    grew = true;
                }
            } while (grew);
            _reachCache.Clear();
            _hereCache.Clear();
        }

        /// <summary>"Reached Stage N": a normal-path tier-N environment can be stood on.</summary>
        private bool ReachedStage(long n) =>
            _reachable.Any(scene => !_floating.Contains(scene) && _tiers.TryGetValue(scene, out var tier) && tier == n);

        private bool Here(Node node)
        {
            switch (node.Kind)
            {
                case "true": return true;
                case "false": return false;
                case "and": return node.Children.All(Here);
                case "or": return node.Children.Any(Here);
                case "item": return _moment.Items.Contains(node.Number);
                case "survivor": return _moment.Body == node.Text;
                case "env": return _moment.AnyEnvironment ? Reach(node) : _moment.Environment == node.Text;
                case "place":
                    return _moment.AnyEnvironment ? Reach(node) : _moment.Environment == node.Text && _moment.StagesCleared >= node.Number;
                case "loc": return Cached(node.Text, _hereCache, () => Here(Block(node.Text)));
                default: return Reach(node); // stage, loop, ending, count: over the whole run
            }
        }

        private bool Reach(Node node)
        {
            switch (node.Kind)
            {
                case "true": return true;
                case "false": return false;
                case "and": return node.Children.All(Reach);
                case "or": return node.Children.Any(Reach);
                case "count": return node.Children.Count(Reach) >= node.Number;
                case "run": return Reach(node.Children[0]);
                case "item": return _moment.Items.Contains(node.Number);
                case "survivor": return node.Number == 0 || _moment.Items.Contains(node.Number);
                case "env": return _reachable.Contains(node.Text);
                case "place": return ReachPlace(node.Text, node.Number);
                case "stage": return ReachedStage(node.Number);
                case "loop": return ReachedStage(5);
                case "loc": return Cached(node.Text, _reachCache, () => Reach(Block(node.Text)));
                case "ending": return _endings.TryGetValue(node.Text, out var ending) && Cached("ending:" + node.Text, _reachCache, () => Reach(ending));
                default: return false;
            }
        }

        /// <summary>As the apworld's place_rule: N stages cleared needs a tier-(N+1) environment reached.</summary>
        private bool ReachPlace(string scene, long minStage)
        {
            if (!_reachable.Contains(scene)) return false;
            _tiers.TryGetValue(scene, out var tier);
            if (minStage <= 0 || (tier > 0 && minStage <= tier - 1)) return true;
            return ReachedStage(minStage <= 4 ? minStage + 1 : 5);
        }

        private static readonly Node False = new Node { Kind = "false" };

        private Node Block(string key) =>
            _refs.TryGetValue(key, out var block) || Locations.TryGetValue(key, out block) ? block : False;

        private static bool Cached(string key, Dictionary<string, bool> cache, Func<bool> eval)
        {
            if (cache.TryGetValue(key, out var result)) return result;
            cache[key] = false; // a reference cycle doesn't help itself
            result = eval();
            cache[key] = result;
            return result;
        }
    }
}
