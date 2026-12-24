using System;
using System.Collections.Generic;
using System.IO;
using BepInEx;
using Newtonsoft.Json;
using RoR2;
using Path = System.IO.Path;

namespace ROR2Challenges.Progress
{
    /// <summary>
    /// Sidecar save for one Archipelago profile. Challenge completions live here instead of in the
    /// profile's achievementsList, because UserProfile.OnLogin re-pushes that list to Steam.
    /// Once connected to Archipelago, the server becomes the authority and this file is a cache/outbox.
    /// </summary>
    internal sealed class ProgressStore
    {
        public string ProfileFileName;

        /// <summary>The Archipelago seed and slot this profile belongs to; null until the first connect.</summary>
        public string BoundSeed;
        public string BoundSlot;
        public string LastServer;

        /// <summary>How many received items have been applied; guards non-repeatable items (lunar coins).</summary>
        public int ItemsApplied;
        public HashSet<string> CompletedChallenges = new HashSet<string>(StringComparer.Ordinal);
        public HashSet<string> KilledBodies = new HashSet<string>(StringComparer.Ordinal);

        /// <summary>Elite types killed at least once (the seed's ids: "Fire", "Lunar", ...).</summary>
        public HashSet<string> KilledElites = new HashSet<string>(StringComparer.Ordinal);

        /// <summary>Stage-tier shuffle: scene -> assigned tier (empty when off).</summary>
        public Dictionary<string, int> StageTiers = new Dictionary<string, int>(StringComparer.Ordinal);

        /// <summary>Monster shuffle: which environment has whose bosses and monsters (empty when off).</summary>
        public Stages.MonsterShuffleSpec MonsterShuffle = new Stages.MonsterShuffleSpec();

        /// <summary>Next-stage choice mode (default / teleporter_seers / bazaar_seers), and scene -> environment.</summary>
        public string NextStageChoice = "default";
        public Dictionary<string, string> EnvironmentScenes = new Dictionary<string, string>(StringComparer.Ordinal);

        /// <summary>Stages that take the tier after the stage you came from (Conduit Canyon).</summary>
        public HashSet<string> FloatingStages = new HashSet<string>(StringComparer.Ordinal);

        /// <summary>Interactable shuffle: the seed's kinds (empty when off), the ones received, the ones used.</summary>
        public Dictionary<string, Interactables.InteractableKind> InteractableKinds = new Dictionary<string, Interactables.InteractableKind>(StringComparer.Ordinal);
        public HashSet<string> UnlockedInteractables = new HashSet<string>(StringComparer.Ordinal);
        public HashSet<string> UsedInteractables = new HashSet<string>(StringComparer.Ordinal);

        /// <summary>Scenes visited in any run on this profile (exploration goal, visit checks).</summary>
        public HashSet<string> VisitedScenes = new HashSet<string>(StringComparer.Ordinal);

        /// <summary>Scenes completed in any run on this profile: the teleporter event, or what stands for it (Stage Complete checks).</summary>
        public HashSet<string> CompletedScenes = new HashSet<string>(StringComparer.Ordinal);
        public List<SurvivorWin> SurvivorWins = new List<SurvivorWin>();

        /// <summary>A Newt Altar check in each environment: whether the seed has them, and the scenes done.</summary>
        public bool NewtAltarChecks;
        public HashSet<string> UsedNewtAltars = new HashSet<string>(StringComparer.Ordinal);

        /// <summary>
        /// Artifact code checks: the seed's codes by location key (empty when off), the scenes with a generator, which
        /// of a code's nine symbols have been seen (bits), and the codes entered.
        /// </summary>
        public Dictionary<string, Challenges.ArtifactCodeSpec> ArtifactCodes = new Dictionary<string, Challenges.ArtifactCodeSpec>(StringComparer.Ordinal);
        public List<string> CodeGenerators = new List<string>();
        public Dictionary<string, int> SeenCodeSlots = new Dictionary<string, int>(StringComparer.Ordinal);
        public HashSet<string> EnteredCodes = new HashSet<string>(StringComparer.Ordinal);

        /// <summary>Newt Shop checks: the seed's stands by location key (empty when off), the key items they take, what they sell, and the ones bought.</summary>
        public Dictionary<string, Interactables.ShopStand> ShopStands = new Dictionary<string, Interactables.ShopStand>(StringComparer.Ordinal);
        public List<string> KeyItems = new List<string>();
        public Dictionary<string, Interactables.ShopWare> ShopWares = new Dictionary<string, Interactables.ShopWare>(StringComparer.Ordinal);
        public HashSet<string> BoughtStands = new HashSet<string>(StringComparer.Ordinal);

        /// <summary>The seed's custom challenges (location key -> definition) and which are done.</summary>
        public Dictionary<string, Challenges.CustomChallengeSpec> CustomChallenges = new Dictionary<string, Challenges.CustomChallengeSpec>(StringComparer.Ordinal);
        public HashSet<string> CompletedCustom = new HashSet<string>(StringComparer.Ordinal);

        /// <summary>Lifetime totals some custom challenges count across runs (e.g. "blight_total").</summary>
        public Dictionary<string, float> ChallengeCounters = new Dictionary<string, float>(StringComparer.Ordinal);

        /// <summary>
        /// Survivors that normally start unlocked but are Archipelago items in this seed (random starter
        /// mode), and the ones received so far.
        /// </summary>
        public HashSet<string> GatedSurvivors = new HashSet<string>(StringComparer.Ordinal);
        public HashSet<string> UnlockedSurvivors = new HashSet<string>(StringComparer.Ordinal);

        /// <summary>
        /// Default skill lock/shuffle: item key -> the skill variants it unlocks (empty when off), and the
        /// items received so far.
        /// </summary>
        public Dictionary<string, List<Unlocks.SkillVariantRef>> DefaultSkills = new Dictionary<string, List<Unlocks.SkillVariantRef>>(StringComparer.Ordinal);
        public HashSet<string> UnlockedDefaultSkills = new HashSet<string>(StringComparer.Ordinal);

        /// <summary>Skill family -> the variant it starts on (loadouts prefer it once it is unlocked).</summary>
        public Dictionary<string, int> DefaultSkillStarts = new Dictionary<string, int>(StringComparer.Ordinal);
        public bool StartLoadoutApplied;

        /// <summary>Difficulty options: the lobby's default, Eclipse levels in normal runs, a forced difficulty (null: none).</summary>
        public string DifficultyDefault;
        public bool DifficultyEclipse;
        public string DifficultyForced;

        /// <summary>Traps received but not fired yet (they fire early in a stage).</summary>
        public List<Traps.PendingTrap> PendingTraps = new List<Traps.PendingTrap>();

        /// <summary>Filler gifts received but not handed out yet (they arrive in a run).</summary>
        public List<Gifts.PendingGift> PendingGifts = new List<Gifts.PendingGift>();

        /// <summary>
        /// Every filler gift received from the seed so far, by id: each run starts with all of them
        /// (rebuilt from the server's item list on every replay). DevGiftTotals: the same from ap_dev_gift.
        /// </summary>
        public Dictionary<string, int> GiftTotals = new Dictionary<string, int>(StringComparer.Ordinal);
        public Dictionary<string, int> DevGiftTotals = new Dictionary<string, int>(StringComparer.Ordinal);

        /// <summary>
        /// The drones a Drone Buddy can be (broken drone spawn cards): unlocked and in reach with the items
        /// received so far. Kept for runs without a connection; null for seeds from before this data.
        /// </summary>
        public HashSet<string> GiftDrones;

        /// <summary>Music randomization: mode (off / per_seed / every_stage), slots with their songs, and the pools.</summary>
        public string MusicMode = "off";
        public List<Music.MusicSlot> MusicSlots = new List<Music.MusicSlot>();
        public Dictionary<string, List<string>> MusicPools = new Dictionary<string, List<string>>(StringComparer.Ordinal);

        /// <summary>Scenes this seed gates (environment shuffle) and the ones received so far.</summary>
        public HashSet<string> GatedScenes = new HashSet<string>(StringComparer.Ordinal);
        public HashSet<string> UnlockedScenes = new HashSet<string>(StringComparer.Ordinal);

        // Item randomization (M13): game items/equipment the seed locks (slot data "item_pool"), and the
        // ones unlocked so far.
        public HashSet<string> GatedItems = new HashSet<string>(StringComparer.Ordinal);
        public HashSet<string> UnlockedItems = new HashSet<string>(StringComparer.Ordinal);

        /// <summary>Dev-only stage blocklist used to test environment gating before Archipelago items exist.</summary>
        public HashSet<string> DevBlockedScenes = new HashSet<string>(StringComparer.Ordinal);

        internal sealed class SurvivorWin
        {
            public string Survivor;
            public string Ending;
            public DateTime At;
        }

        private static readonly Dictionary<string, ProgressStore> Cache = new Dictionary<string, ProgressStore>(StringComparer.OrdinalIgnoreCase);

        private static string Directory => Path.Combine(Paths.ConfigPath, "ROR2Challenges", "progress");
        private string FilePath => Path.Combine(Directory, ProfileFileName + ".json");

        internal static ProgressStore For(UserProfile profile)
        {
            if (Cache.TryGetValue(profile.fileName, out var store)) return store;
            store = Load(profile.fileName);
            Cache[profile.fileName] = store;
            return store;
        }

        private static ProgressStore Load(string profileFileName)
        {
            var path = Path.Combine(Directory, profileFileName + ".json");
            if (File.Exists(path))
            {
                try
                {
                    var loaded = JsonConvert.DeserializeObject<ProgressStore>(File.ReadAllText(path));
                    if (loaded != null)
                    {
                        loaded.ProfileFileName = profileFileName;
                        return loaded;
                    }
                }
                catch (Exception e)
                {
                    // Keep the unreadable file for inspection rather than silently overwriting it.
                    var aside = path + $".unreadable-{DateTime.Now:yyyyMMdd-HHmmss}";
                    File.Copy(path, aside);
                    Log.Error($"Progress file {path} could not be read and was copied to {aside}: {e.Message}");
                }
            }
            return new ProgressStore { ProfileFileName = profileFileName };
        }

        internal bool IsEmpty =>
            BoundSeed == null && CompletedChallenges.Count == 0 && CompletedCustom.Count == 0 && KilledBodies.Count == 0 && KilledElites.Count == 0 && SurvivorWins.Count == 0
            && VisitedScenes.Count == 0 && CompletedScenes.Count == 0 && UsedInteractables.Count == 0 && UsedNewtAltars.Count == 0
            && SeenCodeSlots.Count == 0 && EnteredCodes.Count == 0 && BoughtStands.Count == 0;

        /// <summary>Forget all Archipelago progress and the seed binding (dev reset).</summary>
        internal void Clear()
        {
            BoundSeed = null;
            BoundSlot = null;
            LastServer = null;
            ItemsApplied = 0;
            CompletedChallenges.Clear();
            KilledBodies.Clear();
            KilledElites.Clear();
            VisitedScenes.Clear();
            CompletedScenes.Clear();
            NewtAltarChecks = false;
            UsedNewtAltars.Clear();
            ArtifactCodes.Clear();
            CodeGenerators.Clear();
            SeenCodeSlots.Clear();
            EnteredCodes.Clear();
            ShopStands.Clear();
            KeyItems.Clear();
            ShopWares.Clear();
            BoughtStands.Clear();
            InteractableKinds.Clear();
            StageTiers.Clear();
            MonsterShuffle = new Stages.MonsterShuffleSpec();
            UnlockedInteractables.Clear();
            UsedInteractables.Clear();
            SurvivorWins.Clear();
            CustomChallenges.Clear();
            CompletedCustom.Clear();
            ChallengeCounters.Clear();
            GatedSurvivors.Clear();
            UnlockedSurvivors.Clear();
            DefaultSkills.Clear();
            PendingTraps.Clear();
            PendingGifts.Clear();
            GiftTotals.Clear();
            DevGiftTotals.Clear();
            DifficultyDefault = null;
            DifficultyEclipse = false;
            DifficultyForced = null;
            MusicMode = "off";
            MusicSlots.Clear();
            MusicPools.Clear();
            UnlockedDefaultSkills.Clear();
            DefaultSkillStarts.Clear();
            StartLoadoutApplied = false;
            DevBlockedScenes.Clear();
            GatedScenes.Clear();
            UnlockedScenes.Clear();
            GatedItems.Clear();
            UnlockedItems.Clear();
            Save();
        }

        internal void Save()
        {
            try
            {
                System.IO.Directory.CreateDirectory(Directory);
                var temp = FilePath + ".tmp";
                File.WriteAllText(temp, JsonConvert.SerializeObject(this, Formatting.Indented));
                if (File.Exists(FilePath)) File.Delete(FilePath);
                File.Move(temp, FilePath);
            }
            catch (Exception e)
            {
                Log.Error($"Could not save progress file {FilePath}: {e}");
            }
        }
    }
}
