using System;
using System.Collections.Generic;
using System.Linq;
using RoR2;
using ROR2Challenges.Progress;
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
    /// Kills by your minions count as yours.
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
    }
#pragma warning restore CS0649

    /// <summary>Tracks the custom challenges (location keys "custom:&lt;id&gt;"). Server side; in single player that is us.</summary>
    internal static class CustomChallenges
    {
        /// <summary>Raised once per newly completed custom challenge (location key).</summary>
        internal static event Action<string> Completed;

        private static readonly Dictionary<string, int> RunCounts = new Dictionary<string, int>();
        private static readonly Dictionary<string, HashSet<string>> RunKinds = new Dictionary<string, HashSet<string>>();
        private static readonly Dictionary<BossGroup, Run.FixedTimeStamp> BossAppeared = new Dictionary<BossGroup, Run.FixedTimeStamp>();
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

        private static IEnumerable<KeyValuePair<string, CustomChallengeSpec>> Active(string type)
        {
            if (!ProfileGuard.IsActive) return Enumerable.Empty<KeyValuePair<string, CustomChallengeSpec>>();
            var store = ProgressStore.For(ProfileGuard.ActiveProfile);
            return store.CustomChallenges.Where(p => p.Value.Type == type && !store.CompletedCustom.Contains(p.Key)).ToList();
        }

        private static CharacterMaster LocalMaster => LocalUserManager.GetFirstLocalUser()?.cachedMaster;

        private static void Complete(string key, CustomChallengeSpec spec)
        {
            var store = ProgressStore.For(ProfileGuard.ActiveProfile);
            if (!store.CompletedCustom.Add(key)) return;
            store.Save();
            Notify.Chat($"Challenge complete: <color=#ffd34d>{spec.Name}</color>");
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
                RunCounts.TryGetValue(pair.Key, out var count);
                var progress = !done && (pair.Value.Type == "run_kills" || pair.Value.Type == "run_interactions") ? $" ({count}/{pair.Value.Count} this run)" : "";
                yield return $"{(done ? "[x]" : "[ ]")} {pair.Value.Name}: {pair.Value.Description}{progress}";
            }
        }
    }
}
