using System;
using System.Collections.Generic;
using System.Linq;
using RoR2;
using RoR2.Quests;
using RoR2.Quests.TrialQuests;
using ROR2Challenges.Progress;
using ROR2Challenges.Safety;
using UnityEngine.Networking;

namespace ROR2Challenges.Tracking
{
    /// <summary>
    /// First kill of each enemy body (anything not on the player team), wherever it happens; not only
    /// teleporter bosses. The killing blow must come from you or your minions (drones, turrets, ...):
    /// monsters killing each other, and deaths with no killer (falls, hazards), don't count (decided
    /// 2026-10-24). Server side; in single player that is us. Which bodies are checks, and which body
    /// ends a multi-phase fight, comes from the seed (slot data "kill_bodies").
    /// </summary>
    internal static class KillTracker
    {
        internal static event Action<string> BodyKilledFirstTime;

        /// <summary>First kill of an elite type (the seed's id, e.g. "Fire"); same kill credit as bodies.</summary>
        internal static event Action<string> EliteKilledFirstTime;

        /// <summary>Elite type -> its EliteDefs as "RoR2Content.Fire" (slot data "elites").</summary>
        private static Dictionary<string, List<string>> _eliteDefs = new Dictionary<string, List<string>>();
        private static Dictionary<string, BuffIndex[]> _eliteBuffs;

        /// <summary>From the slot data, on connect (the game's catalogs are ready by then).</summary>
        internal static void ConfigureElites(Dictionary<string, List<string>> eliteDefs)
        {
            _eliteDefs = eliteDefs ?? new Dictionary<string, List<string>>();
            _eliteBuffs = null;
            if (_eliteDefs.Count > 0) Log.Info($"Elite kills: {EliteBuffs().Count(pair => pair.Value.Length > 0)} of {_eliteDefs.Count} elite types found.");
        }

        internal static void Install()
        {
            GlobalEventManager.onCharacterDeathServer += OnCharacterDeath;
        }

        private static void OnCharacterDeath(DamageReport report)
        {
            if (!ProfileGuard.IsActive || !NetworkServer.active || report == null || report.victimTeamIndex == TeamIndex.Player) return;
            var local = LocalUserManager.GetFirstLocalUser()?.cachedMaster;
            if (!local || (report.attackerMaster != local && report.attackerOwnerMaster != local)) return;
            var bodyName = BodyCatalog.GetBodyName(report.victimBodyIndex);
            if (!string.IsNullOrEmpty(bodyName)) Record(bodyName);
            if (report.victimIsElite && report.victimBody)
            {
                foreach (var pair in EliteBuffs())
                    if (pair.Value.Any(buff => report.victimBody.HasBuff(buff))) RecordElite(pair.Key);
            }
        }

        private static Dictionary<string, BuffIndex[]> EliteBuffs()
        {
            if (_eliteBuffs != null) return _eliteBuffs;
            _eliteBuffs = new Dictionary<string, BuffIndex[]>(StringComparer.Ordinal);
            foreach (var pair in _eliteDefs)
            {
                _eliteBuffs[pair.Key] = pair.Value.Select(EliteBuff).Where(buff => buff != BuffIndex.None).Distinct().ToArray();
                if (_eliteBuffs[pair.Key].Length == 0) Log.Warning($"Elite kills: no buff found for {pair.Key}.");
            }
            return _eliteBuffs;
        }

        /// <summary>The elite buff of "RoR2Content.Fire" (a field of RoR2Content.Elites, DLC1Content.Elites, ...).</summary>
        private static BuffIndex EliteBuff(string reference)
        {
            var parts = reference.Split('.');
            var content = parts.Length == 2 ? typeof(RoR2Content).Assembly.GetType($"RoR2.{parts[0]}+Elites") : null;
            var def = content?.GetField(parts[1])?.GetValue(null) as EliteDef;
            var buff = def && def.eliteEquipmentDef ? def.eliteEquipmentDef.passiveBuffDef : null;
            if (!buff) Log.Warning($"Elite kills: unknown elite {reference}.");
            return buff ? buff.buffIndex : BuffIndex.None;
        }

        /// <summary>Records a first kill (also used by the ap_dev_kill command).</summary>
        internal static void Record(string bodyName)
        {
            var store = ProgressStore.For(ProfileGuard.ActiveProfile);
            if (!store.KilledBodies.Add(bodyName)) return;
            store.Save();
            Log.Info($"First kill of {bodyName}.");
            BodyKilledFirstTime?.Invoke(bodyName);
        }

        /// <summary>Records a first elite kill (also used by the ap_dev_elite command).</summary>
        internal static void RecordElite(string elite)
        {
            var store = ProgressStore.For(ProfileGuard.ActiveProfile);
            if (!store.KilledElites.Add(elite)) return;
            store.Save();
            Log.Info($"First kill of a {elite} elite.");
            EliteKilledFirstTime?.Invoke(elite);
        }
    }

    /// <summary>Records every scene entered during a run (exploration goal, visit checks).</summary>
    internal static class VisitTracker
    {
        internal static event Action<string> SceneVisitedFirstTime;

        internal static void Install()
        {
            Stage.onStageStartGlobal += OnStageStart;
        }

        private static void OnStageStart(Stage stage)
        {
            if (!ProfileGuard.IsActive || !Run.instance || !stage || !stage.sceneDef) return;
            Record(stage.sceneDef.cachedName);
        }

        /// <summary>Records a scene visit (also used by the ap_dev_visit command).</summary>
        internal static void Record(string scene)
        {
            var store = ProgressStore.For(ProfileGuard.ActiveProfile);
            if (!store.VisitedScenes.Add(scene)) return;
            store.Save();
            Log.Info($"First visit to {scene}.");
            SceneVisitedFirstTime?.Invoke(scene);
        }
    }

    /// <summary>
    /// Stages completed: the teleporter fully charged and its boss defeated (the game's charged event; a
    /// major catastrophe's comes after its extra boss), once per scene in any run. Stages without a teleporter
    /// that count (user, 2026-12-24): the Void Fields once all nine Cell Vents are done, the Void Locus once
    /// all its Deep Void Signals are, and a Winnowing once a trial there succeeds.
    /// </summary>
    internal static class StageCompleteTracker
    {
        internal static event Action<string> SceneCompletedFirstTime;

        internal static void Install()
        {
            TeleporterInteraction.onTeleporterChargedGlobal += _ => RecordHere();
            ArenaMissionController.onBeatArena += RecordHere;
            On.RoR2.VoidStageMissionController.OnBatteryActivated += VoidStage_OnBatteryActivated;
            On.RoR2.Quests.QuestRunner.EndQuest += QuestRunner_EndQuest;
        }

        private static void RecordHere()
        {
            if (!ProfileGuard.IsActive || !Run.instance || !Stage.instance || !Stage.instance.sceneDef) return;
            Record(Stage.instance.sceneDef.cachedName);
        }

        private static void VoidStage_OnBatteryActivated(On.RoR2.VoidStageMissionController.orig_OnBatteryActivated orig, VoidStageMissionController self)
        {
            orig(self);
            if (self.numBatteriesSpawned > 0 && self.numBatteriesActivated >= self.numBatteriesSpawned) RecordHere();
        }

        private static void QuestRunner_EndQuest(On.RoR2.Quests.QuestRunner.orig_EndQuest orig, QuestRunner self, bool completedSuccesfully)
        {
            // The Shrine of Compulsion's quests use the same runner.
            var trial = self.quest is BaseTrialQuest;
            orig(self, completedSuccesfully);
            if (trial && completedSuccesfully) RecordHere();
        }

        /// <summary>Records a completed stage (also used by the ap_dev_stage_complete command).</summary>
        internal static void Record(string scene)
        {
            var store = ProgressStore.For(ProfileGuard.ActiveProfile);
            if (!store.CompletedScenes.Add(scene)) return;
            store.Save();
            Log.Info($"First stage completion on {scene}.");
            SceneCompletedFirstTime?.Invoke(scene);
        }
    }

    /// <summary>Names for the log: survivors by their in-game name, endings by a readable name.</summary>
    internal static class DisplayNames
    {
        private static readonly Dictionary<string, string> Endings = new Dictionary<string, string>
        {
            ["MainEnding"] = "Escape Ending",
            ["ObliterationEnding"] = "Obliteration Ending",
            ["LimboEnding"] = "Fealty Ending",
            ["VoidEnding"] = "Void Ending",
            ["RebirthEndingDef"] = "Rebirth Ending",
            ["DecompileEnding"] = "Decompile Ending",
            ["CRSacrificeEndingGood"] = "Sacrifice Ending",
            ["PrismaticTrialEnding"] = "Prismatic Trial Ending",
        };

        internal static string Ending(string ending) => Endings.TryGetValue(ending, out var name) ? name : ending;

        /// <summary>"Treebot" -> "REX".</summary>
        internal static string Survivor(string survivor)
        {
            var def = SurvivorCatalog.allSurvivorDefs.FirstOrDefault(s => s && s.cachedName == survivor);
            return def ? Language.GetString(def.displayNameToken) : survivor;
        }
    }

    /// <summary>Records which survivor won with which ending (the "Win as X" checks and the goal).</summary>
    internal static class RunOutcomeTracker
    {
        internal static event Action<string, string> SurvivorWon;

        internal static void Install()
        {
            On.RoR2.Run.BeginGameOver += Run_BeginGameOver;
        }

        private static void Run_BeginGameOver(On.RoR2.Run.orig_BeginGameOver orig, Run self, GameEndingDef gameEndingDef)
        {
            // Read state before orig: the run may tear things down afterwards.
            var alreadyOver = self.isGameOverServer;
            string survivor = null;
            if (ProfileGuard.IsActive && !alreadyOver && gameEndingDef && gameEndingDef.isWin)
                survivor = CurrentSurvivorName();

            orig(self, gameEndingDef);

            if (survivor != null) RecordWin(survivor, gameEndingDef.cachedName);
        }

        internal static void RecordWin(string survivor, string ending)
        {
            if (!ProfileGuard.IsActive) return;
            var store = ProgressStore.For(ProfileGuard.ActiveProfile);
            store.SurvivorWins.Add(new ProgressStore.SurvivorWin { Survivor = survivor, Ending = ending, At = DateTime.UtcNow });
            store.Save();
            Notify.Chat($"Win recorded: <color=#7cff9a>{DisplayNames.Survivor(survivor)}</color> via {DisplayNames.Ending(ending)}");
            SurvivorWon?.Invoke(survivor, ending);
        }

        /// <summary>The survivor the local player is playing right now (after any Metamorphosis swaps).</summary>
        private static string CurrentSurvivorName()
        {
            var master = LocalUserManager.GetFirstLocalUser()?.cachedMaster;
            var body = master ? master.GetBody() : null;
            var bodyIndex = body ? body.bodyIndex : (master && master.bodyPrefab ? BodyCatalog.FindBodyIndex(master.bodyPrefab) : BodyIndex.None);
            var survivorIndex = SurvivorCatalog.GetSurvivorIndexFromBodyIndex(bodyIndex);
            var survivor = SurvivorCatalog.GetSurvivorDef(survivorIndex);
            return survivor ? survivor.cachedName : BodyCatalog.GetBodyName(bodyIndex);
        }
    }
}
