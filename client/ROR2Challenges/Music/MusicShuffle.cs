using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json;
using RoR2;
using ROR2Challenges.Progress;
using ROR2Challenges.Safety;

namespace ROR2Challenges.Music
{
    /// <summary>One music slot from slot data "music": a scene's stage or boss song, or a special event's.</summary>
#pragma warning disable CS0649 // Filled from JSON.
    internal sealed class MusicSlot
    {
        public string Id;
        public string Kind;
        public List<string> Scenes = new List<string>();
        public string Track;
        [JsonProperty("except_scenes")] public List<string> ExceptScenes = new List<string>();
        public string Assigned;
    }
#pragma warning restore CS0649

    /// <summary>
    /// Music randomization (M10a): swaps the track the music controller picks. The game plays a scene's
    /// stage track, then its boss track once the teleporter starts; special fights add higher-priority
    /// track overrides. This runs after all of that and only replaces a scene's own stage or boss
    /// track (or an extra slot's track, such as the Soul-binding trial), so the special fights' music
    /// and everything in menus stay as they are. Cosmetic and client side; only in runs on the
    /// Archipelago profile.
    /// </summary>
    internal static class MusicShuffle
    {
        private static readonly Random Rng = new Random();
        private static readonly Dictionary<string, MusicTrackDef> TracksByName = new Dictionary<string, MusicTrackDef>(StringComparer.Ordinal);
        /// <summary>every_stage mode: the songs rolled for the current stage (slot id -> track).</summary>
        private static readonly Dictionary<string, string> Rolled = new Dictionary<string, string>(StringComparer.Ordinal);
        private static Run _rolledRun;
        /// <summary>Counts scene loads, so each stage visit rolls once (the stage counter can hold still).</summary>
        private static int _sceneLoads, _rolledLoad;
        private static SceneDef _rolledScene;
        private static MusicSlot _lastSlot;
        private static MusicTrackDef _lastTrack;

        internal static void Install()
        {
            On.RoR2.MusicController.PickCurrentTrack += MusicController_PickCurrentTrack;
            SceneCatalog.onMostRecentSceneDefChanged += _ => _sceneLoads++;
        }

        private static ProgressStore Store => ProfileGuard.IsActive ? ProgressStore.For(ProfileGuard.ActiveProfile) : null;

        /// <summary>Stores the seed's music settings (mode "off" or empty when off).</summary>
        internal static void Configure(string mode, List<MusicSlot> slots, Dictionary<string, List<string>> pools)
        {
            var store = Store;
            if (store == null) return;
            store.MusicMode = mode ?? "off";
            store.MusicSlots = slots ?? new List<MusicSlot>();
            store.MusicPools = pools ?? new Dictionary<string, List<string>>();
            store.Save();
            _rolledRun = null;
        }

        private static void MusicController_PickCurrentTrack(On.RoR2.MusicController.orig_PickCurrentTrack orig, MusicController self, ref MusicTrackDef newTrack)
        {
            orig(self, ref newTrack);
            var store = Store;
            if (store == null || store.MusicMode == "off" || store.MusicSlots.Count == 0 || !Run.instance || !newTrack) return;
            var scene = SceneCatalog.mostRecentSceneDef;
            if (!scene) return;

            var slot = SlotFor(store, scene, newTrack);
            if (slot == null) return;
            var replacement = Track(store.MusicMode == "every_stage" ? RollFor(store, scene, slot) : slot.Assigned);
            if (!replacement) return;
            if (_lastSlot != slot || _lastTrack != replacement)
            {
                _lastSlot = slot;
                _lastTrack = replacement;
                Log.Info($"Music: {slot.Id} plays {replacement.cachedName} instead of {newTrack.cachedName}.");
            }
            newTrack = replacement;
        }

        /// <summary>The slot whose song is playing: the scene's own stage or boss track, or an extra slot's track.</summary>
        private static MusicSlot SlotFor(ProgressStore store, SceneDef scene, MusicTrackDef track)
        {
            var name = scene.cachedName;
            string kind = null;
            if (track == scene.mainTrack) kind = "stage";
            else if (track == scene.bossTrack) kind = "boss";
            if (kind != null)
            {
                var own = store.MusicSlots.FirstOrDefault(s => s.Kind == kind && s.Scenes.Contains(name));
                if (own != null) return own;
            }
            return store.MusicSlots.FirstOrDefault(s => s.Scenes.Count == 0 && s.Track == track.cachedName && !s.ExceptScenes.Contains(name));
        }

        /// <summary>every_stage mode: a new random song per slot each time a stage starts.</summary>
        private static string RollFor(ProgressStore store, SceneDef scene, MusicSlot slot)
        {
            // One roll per stage visit: the same scene later in the run rolls again.
            var run = Run.instance;
            if (_rolledRun != run || _rolledLoad != _sceneLoads || _rolledScene != scene)
            {
                Rolled.Clear();
                _rolledRun = run;
                _rolledLoad = _sceneLoads;
                _rolledScene = scene;
            }
            if (Rolled.TryGetValue(slot.Id, out var track)) return track;
            if (!store.MusicPools.TryGetValue(slot.Kind, out var pool) || pool.Count == 0) return slot.Assigned;
            track = pool[Rng.Next(pool.Count)];
            Rolled[slot.Id] = track;
            return track;
        }

        private static MusicTrackDef Track(string name)
        {
            if (string.IsNullOrEmpty(name)) return null;
            if (!TracksByName.TryGetValue(name, out var def))
            {
                def = MusicTrackCatalog.FindMusicTrackDef(name);
                if (!def) Log.Warning($"Music: unknown track {name}.");
                TracksByName[name] = def;
            }
            return def;
        }

        /// <summary>Lines for ap_music: each slot's original and current song.</summary>
        internal static IEnumerable<string> Describe()
        {
            var store = Store;
            if (store == null || store.MusicMode == "off") yield break;
            yield return $"  mode: {store.MusicMode}";
            foreach (var slot in store.MusicSlots)
            {
                var current = store.MusicMode != "every_stage" ? slot.Assigned
                    : Rolled.TryGetValue(slot.Id, out var rolled) ? rolled + " (this stage)" : "(rolled when it plays)";
                yield return $"  {slot.Id}: {slot.Track} -> {current}";
            }
        }
    }
}
