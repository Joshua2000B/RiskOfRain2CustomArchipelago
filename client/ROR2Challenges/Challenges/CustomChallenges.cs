using System;
using System.Collections.Generic;
using System.Linq;
using RoR2;
using ROR2Challenges.Progress;
using Newtonsoft.Json;
using ROR2Challenges.Safety;
using UnityEngine;
using UnityEngine.Networking;

namespace ROR2Challenges.Challenges
{
    /// <summary>
    /// One custom challenge from the seed (slot data "custom_challenges"), stored in the progress file so
    /// it keeps tracking while disconnected. Which fields matter depends on <see cref="Type"/>:
    ///   run_kills          Count kills in one run (Elite / Champion narrow it)
    ///   kill_burst         Count kills within Seconds
    ///   fast_boss          defeat the teleporter boss within Seconds of it appearing
    ///   run_interactions   Count interactions in one run with objects whose name contains any of Match
    ///                      (Distinct: Count different kinds, e.g. different shrines)
    ///   drones_at_once     Count mechanical allies (drones, turrets) alive at the same time
    /// Kills by your minions count as yours. The default skill challenges (M9) add the types kills, boss,
    /// state, event and interactions (<see cref="SkillTrackers"/>), and Survivor: they only count while
    /// playing that survivor.
    /// </summary>
#pragma warning disable CS0649 // Filled from JSON.
    internal sealed class CustomChallengeSpec
    {
        public string Name;
        public string Description;
        public string Type;
        public int Count;
        public float Seconds;
        public bool Elite;
        public bool Champion;
        public bool Distinct;
        public List<string> Match = new List<string>();

        // Default skill challenges (M9); see the "Tracker types" list in data/logic_overrides.yaml.
        public string Survivor;
        public string Scope = "run";
        public float Window;
        public bool Boss;
        public string Affix;
        public List<string> Monsters = new List<string>();
        public List<string> Attackers = new List<string>();
        [JsonProperty("min_distance")] public float MinDistance;
        [JsonProperty("max_distance")] public float MaxDistance;
        [JsonProperty("height_above")] public float HeightAbove;
        public bool Flying;
        [JsonProperty("self_airborne")] public bool SelfAirborne;
        public bool Burning;
        public bool Stunned;
        public bool Backstab;
        public bool Crit;
        public bool Dot;
        [JsonProperty("dot_types")] public List<string> DotTypes = new List<string>();
        [JsonProperty("weak_point")] public bool WeakPoint;
        [JsonProperty("one_hit")] public bool OneHit;
        [JsonProperty("minions_only")] public bool MinionsOnly;
        [JsonProperty("below_health")] public float BelowHealth;
        public bool Sprinting;
        [JsonProperty("distinct_types")] public bool DistinctTypes;
        public float Within;
        [JsonProperty("after_equipment")] public float AfterEquipment;
        public string Stat;
        public float Value;
        public string Item;
        public List<string> Bodies = new List<string>();
        public string Event;
        public float Distance;
        public float From;
        public List<string> Tokens = new List<string>();
    }
#pragma warning restore CS0649

    /// <summary>
    /// Tracks the custom challenges (location keys "custom:&lt;id&gt;", and "skillch:" for the default skill
    /// challenges, whose own types live in <see cref="SkillTrackers"/>). Server side; in single player that is us.
    /// </summary>
    internal static class CustomChallenges
    {
        /// <summary>Raised once per newly completed custom challenge (location key).</summary>
        internal static event Action<string> Completed;

        private static readonly Dictionary<string, int> RunCounts = new Dictionary<string, int>();
        private static readonly Dictionary<string, HashSet<string>> RunKinds = new Dictionary<string, HashSet<string>>();
        internal static readonly Dictionary<BossGroup, Run.FixedTimeStamp> BossAppeared = new Dictionary<BossGroup, Run.FixedTimeStamp>();
        private static readonly List<float> KillTimes = new List<float>();
        private static float _nextPoll;

        internal static void Install()
        {
            Run.onRunStartGlobal += _ => ResetRun();
            GlobalEventManager.onCharacterDeathServer += OnCharacterDeath;
            BossGroup.onBossGroupDefeatedServer += OnBossGroupDefeated;
            On.RoR2.Run.OnServerBossAdded += Run_OnServerBossAdded;
            Stage.onServerStageBegin += _ => BossAppeared.Clear();
            GlobalEventManager.OnInteractionsGlobal += OnInteraction;
            RoR2Application.onUpdate += Poll;
        }

        /// <summary>Stores the seed's custom challenges on the active profile.</summary>
        internal static void Configure(Dictionary<string, CustomChallengeSpec> specs)
        {
            var store = ProgressStore.For(ProfileGuard.ActiveProfile);
            store.CustomChallenges = specs;
            store.Save();
        }

        private static void ResetRun()
        {
            RunCounts.Clear();
            RunKinds.Clear();
            BossAppeared.Clear();
            KillTimes.Clear();
        }

        /// <summary>The seed's unfinished challenges of a type that count right now (survivor-specific ones only as that survivor).</summary>
        internal static IEnumerable<KeyValuePair<string, CustomChallengeSpec>> Active(string type)
        {
            if (!ProfileGuard.IsActive) return Enumerable.Empty<KeyValuePair<string, CustomChallengeSpec>>();
            var store = ProgressStore.For(ProfileGuard.ActiveProfile);
            var survivor = CurrentSurvivor;
            return store.CustomChallenges.Where(p => p.Value.Type == type && !store.CompletedCustom.Contains(p.Key)
                                                     && (p.Value.Survivor == null || p.Value.Survivor == survivor)).ToList();
        }

        internal static CharacterMaster LocalMaster => LocalUserManager.GetFirstLocalUser()?.cachedMaster;

        /// <summary>The survivor the local player is playing (SurvivorDef name), or null outside a run.</summary>
        private static string CurrentSurvivor
        {
            get
            {
                var master = LocalMaster;
                if (!master || !master.bodyPrefab) return null;
                var survivor = SurvivorCatalog.GetSurvivorDef(SurvivorCatalog.GetSurvivorIndexFromBodyIndex(BodyCatalog.FindBodyIndex(master.bodyPrefab)));
                return survivor ? survivor.cachedName : null;
            }
        }

        internal static void Complete(string key, CustomChallengeSpec spec)
        {
            var store = ProgressStore.For(ProfileGuard.ActiveProfile);
            if (!store.CompletedCustom.Add(key)) return;
            store.Save();
            Notify.Chat($"Challenge complete: <color=#ffd34d>{spec.Name}</color>");
            UI.ApPopups.Message(spec.Name, spec.Description ?? "");
            Completed?.Invoke(key);
        }

        /// <summary>Completes a custom challenge without playing (dev command). False if unknown or already done.</summary>
        internal static bool DevComplete(string key)
        {
            var store = ProgressStore.For(ProfileGuard.ActiveProfile);
            if (!store.CustomChallenges.TryGetValue(key, out var spec) || store.CompletedCustom.Contains(key)) return false;
            Complete(key, spec);
            return true;
        }

        private static int AddRunCount(string key, int amount = 1)
        {
            RunCounts.TryGetValue(key, out var count);
            count += amount;
            RunCounts[key] = count;
            return count;
        }

        private static void OnCharacterDeath(DamageReport report)
        {
            if (!ProfileGuard.IsActive || !NetworkServer.active || report == null || report.victimTeamIndex == TeamIndex.Player) return;
            var local = LocalMaster;
            if (!local || (report.attackerMaster != local && report.attackerOwnerMaster != local)) return;

            foreach (var pair in Active("run_kills"))
            {
                var spec = pair.Value;
                if (spec.Elite && !report.victimIsElite) continue;
                if (spec.Champion && !report.victimIsChampion) continue;
                if (AddRunCount(pair.Key) >= spec.Count) Complete(pair.Key, spec);
            }

            var bursts = Active("kill_burst").ToList();
            if (bursts.Count == 0) return;
            var now = Time.time;
            KillTimes.Add(now);
            var window = bursts.Max(p => p.Value.Seconds);
            KillTimes.RemoveAll(t => now - t > window);
            foreach (var pair in bursts)
            {
                if (KillTimes.Count(t => now - t <= pair.Value.Seconds) >= pair.Value.Count) Complete(pair.Key, pair.Value);
            }
        }

        /// <summary>Remembers when each boss group's first boss spawned (the group itself exists from stage start).</summary>
        private static void Run_OnServerBossAdded(On.RoR2.Run.orig_OnServerBossAdded orig, Run self, BossGroup bossGroup, CharacterMaster characterMaster)
        {
            orig(self, bossGroup, characterMaster);
            if (bossGroup && !BossAppeared.ContainsKey(bossGroup)) BossAppeared[bossGroup] = Run.FixedTimeStamp.now;
        }

        private static void OnBossGroupDefeated(BossGroup group)
        {
            if (!ProfileGuard.IsActive || !NetworkServer.active || !group) return;
            var teleporter = TeleporterInteraction.instance;
            if (!teleporter || teleporter.bossGroup != group || !BossAppeared.TryGetValue(group, out var appeared)) return;
            var local = LocalMaster;
            if (!local || !local.hasBody) return;
            var seconds = appeared.timeSince;
            foreach (var pair in Active("fast_boss"))
            {
                Log.Info($"Teleporter boss defeated {seconds:0.0}s after it appeared (custom challenge {pair.Key} needs {pair.Value.Seconds}s).");
                if (seconds <= pair.Value.Seconds) Complete(pair.Key, pair.Value);
            }
        }

        private static void OnInteraction(Interactor interactor, IInteractable interactable, GameObject target)
        {
            if (!ProfileGuard.IsActive || !NetworkServer.active || !interactor || !target) return;
            var local = LocalMaster;
            var body = local ? local.GetBody() : null;
            if (!body || interactor.gameObject != body.gameObject) return;
            foreach (var pair in Active("run_interactions"))
            {
                if (!pair.Value.Match.Any(m => target.name.IndexOf(m, StringComparison.OrdinalIgnoreCase) >= 0)) continue;
                int count;
                if (pair.Value.Distinct)
                {
                    if (!RunKinds.TryGetValue(pair.Key, out var kinds)) RunKinds[pair.Key] = kinds = new HashSet<string>();
                    kinds.Add(Kind(target.name));
                    count = RunCounts[pair.Key] = kinds.Count;
                }
                else
                    count = AddRunCount(pair.Key);
                if (count >= pair.Value.Count) Complete(pair.Key, pair.Value);
            }
        }

        /// <summary>
        /// The kind of an interactable from its object name, ignoring clone and themed variants:
        /// "ShrineChanceSandy Variant(Clone)" and "ShrineChance(Clone)" are both "shrinechance".
        /// </summary>
        private static string Kind(string objectName)
        {
            var name = objectName.ToLowerInvariant();
            name = System.Text.RegularExpressions.Regex.Replace(name, @"\(clone\)|variant|sandy|snowy|_stage\d+", "");
            return System.Text.RegularExpressions.Regex.Replace(name, "[^a-z]", "");
        }

        private static void Poll()
        {
            if (Time.unscaledTime < _nextPoll || !Run.instance || !ProfileGuard.IsActive) return;
            _nextPoll = Time.unscaledTime + 1f;
            var drones = Active("drones_at_once").ToList();
            if (drones.Count == 0) return;
            var local = LocalMaster;
            if (!local) return;
            var count = CharacterMaster.readOnlyInstancesList.Count(master =>
            {
                if (!master || master.minionOwnership.ownerMaster != local) return false;
                var body = master.GetBody();
                return body && body.healthComponent && body.healthComponent.alive
                       && (body.bodyFlags & CharacterBody.BodyFlags.Mechanical) != 0;
            });
            foreach (var pair in drones)
            {
                if (count >= pair.Value.Count) Complete(pair.Key, pair.Value);
            }
        }

        /// <summary>Progress lines for ap_challenges.</summary>
        internal static IEnumerable<string> Describe()
        {
            if (!ProfileGuard.IsActive) yield break;
            var store = ProgressStore.For(ProfileGuard.ActiveProfile);
            foreach (var pair in store.CustomChallenges.OrderBy(p => p.Value.Name))
            {
                var done = store.CompletedCustom.Contains(pair.Key);
                var progress = done ? "" : ProgressText(pair.Key, pair.Value);
                yield return $"{(done ? "[x]" : "[ ]")} {pair.Value.Name}: {pair.Value.Description}{progress}";
            }
        }

        /// <summary>Progress text, e.g. " (3/10 this run)", or "" when it doesn't count up.</summary>
        internal static string ProgressText(string key, CustomChallengeSpec spec)
        {
            if (spec.Type != "run_kills" && spec.Type != "run_interactions") return SkillTrackers.Progress(key, spec);
            RunCounts.TryGetValue(key, out var count);
            return $" ({count}/{spec.Count} this run)";
        }
    }
}
