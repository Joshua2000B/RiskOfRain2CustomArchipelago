using System;
using System.Collections.Generic;
using System.Linq;
using RoR2;
using ROR2Challenges.Progress;
using ROR2Challenges.Safety;
using ROR2Challenges.UI;
using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.Networking;

namespace ROR2Challenges.Challenges
{
    /// <summary>One artifact code check: its code (nine of C, T, D, S, row by row) and the scenes with its tablet.</summary>
    internal sealed class ArtifactCodeSpec
    {
        public string Code;
        public List<string> Scenes = new List<string>();

        /// <summary>A broken tablet: the left half in the first scene, the right half in the second.</summary>
        public bool Halves;
    }

    /// <summary>
    /// Artifact code checks (user, 2026-12-24): each code tablet shows a code of the seed instead of an
    /// artifact's. Entering it at the Compound Generator is the check; the generator then acts as with any
    /// unknown code (no portal, ready again), and the tablet goes back to its original code. The game's own codes
    /// work as always. The codes you've seen are remembered for the tracker: a tablet counts as seen once all of
    /// its symbols are on screen, big enough to read and with nothing in the way. Broken tablets count per piece.
    /// </summary>
    internal static class ArtifactCodes
    {
        private const int AllSlots = 0x1FF;

        // The broken tablets (Abandoned Aqueduct; Siren's Call and Void Fields) break along the same line: one
        // piece has the symbols 4, 7 and 8, the other the rest. The tablets store all nine either way.
        private const int LowerLeftPiece = 1 << 3 | 1 << 6 | 1 << 7;
        private const int UpperRightPiece = AllSlots & ~LowerLeftPiece;

        private const float LookEvery = 0.25f;

        /// <summary>Tablet height on screen, as a share of the screen's, from which its symbols are readable.</summary>
        private const float ReadableHeight = 0.06f;

        /// <summary>The same for a huge tablet: Titanic Plains' is 24 metres high, 500 from the closest cliff (0.041 there).</summary>
        private const float HugeReadableHeight = 0.038f;
        private const float HugeSpacing = 4f; // between its symbols; the others have 0.8

        /// <summary>The generator's sequence byte i is the button at this place (1 to 9, row by row); both generators.</summary>
        private static readonly int[] DialOrder = { 3, 6, 9, 2, 8, 5, 1, 4, 7 };

        private static readonly Dictionary<char, string> Compounds = new Dictionary<char, string>
        {
            ['C'] = "acdCircle", ['T'] = "acdTriangle", ['D'] = "acdDiamond", ['S'] = "acdSquare",
        };

        private sealed class Tablet
        {
            public ArtifactFormulaDisplay Display;
            public string Key;
            public int Slots; // the ones it has: a broken tablet only shows some
            public ArtifactCompoundDef[] Original;
        }

        private static readonly List<Tablet> Tablets = new List<Tablet>();
        private static float _nextLook;

        /// <summary>A code was entered at a generator for the first time (location key).</summary>
        internal static event Action<string> Entered;

        /// <summary>Goes up whenever a code is seen or entered (the tracker's counts depend on it).</summary>
        internal static int Version { get; private set; }

        private static ProgressStore Store => ProfileGuard.IsActive ? ProgressStore.For(ProfileGuard.ActiveProfile) : null;

        internal static void Install()
        {
            On.RoR2.ArtifactFormulaDisplay.Start += ArtifactFormulaDisplay_Start;
            On.RoR2.PortalDialerController.PerformActionServer += PortalDialerController_PerformActionServer;
            RoR2Application.onUpdate += Look;
        }

        /// <summary>From the slot data on connect (kept for offline runs); empty when the option is off.</summary>
        internal static void Configure(Dictionary<string, ArtifactCodeSpec> codes, List<string> generators)
        {
            var store = Store;
            if (store == null) return;
            store.ArtifactCodes = codes;
            store.CodeGenerators = generators;
            store.Save();
            Version++;
        }

        // ------------------------------------------------------------------ tablets

        private static void ArtifactFormulaDisplay_Start(On.RoR2.ArtifactFormulaDisplay.orig_Start orig, ArtifactFormulaDisplay self)
        {
            var store = Run.instance ? Store : null;
            var infos = self.artifactCompoundDisplayInfos;
            // The scene it belongs to, so the logbook's and the menu's tablets stay as they are.
            var scene = self.gameObject.scene.name;
            var key = store?.ArtifactCodes.FirstOrDefault(p => p.Value.Scenes.Contains(scene)).Key;
            if (key != null && !store.EnteredCodes.Contains(key) && infos.Length == 9)
            {
                var spec = store.ArtifactCodes[key];
                var tablet = new Tablet { Display = self, Key = key, Slots = SlotsOf(self.name), Original = infos.Select(i => i.artifactCompoundDef).ToArray() };
                for (var i = 0; i < infos.Length; i++)
                    infos[i].artifactCompoundDef = Addressables.LoadAssetAsync<ArtifactCompoundDef>($"RoR2/Base/ArtifactCompounds/{Compounds[spec.Code[i]]}.asset").WaitForCompletion();
                Tablets.RemoveAll(t => !t.Display);
                Tablets.Add(tablet);
                Log.Info($"Artifact codes: a tablet on {scene} shows the code of {key}.");
            }
            orig(self);
        }

        /// <summary>The symbols a tablet has, by its name in the game's scenes.</summary>
        private static int SlotsOf(string displayName) =>
            displayName.Contains("Bottom Half") || displayName.EndsWith("CarvedLeft") ? LowerLeftPiece
            : displayName.Contains("Top Half") || displayName.EndsWith("CarvedRight") ? UpperRightPiece
            : AllSlots;

        /// <summary>The symbols of a check that a scene has: all, unless its pieces are in two scenes.</summary>
        private static int HalfOf(ArtifactCodeSpec spec, string scene) =>
            !spec.Halves ? AllSlots : spec.Scenes.IndexOf(scene) == 0 ? LowerLeftPiece : UpperRightPiece;

        /// <summary>Marks the tablets you can read right now as seen.</summary>
        private static void Look()
        {
            if (Tablets.Count == 0 || Time.unscaledTime < _nextLook) return;
            _nextLook = Time.unscaledTime + LookEvery;
            Tablets.RemoveAll(t => !t.Display);
            var store = Store;
            if (store == null || !Run.instance) return;
            foreach (var tablet in Tablets)
            {
                var seen = SeenSlots(tablet.Key);
                if ((seen & tablet.Slots) == tablet.Slots || !CameraRigController.readOnlyInstancesList.Any(rig => rig && CanRead(tablet, rig.sceneCam))) continue;
                store.SeenCodeSlots[tablet.Key] = seen | tablet.Slots;
                store.Save();
                Version++;
                Log.Info($"Artifact codes: {tablet.Key} seen ({Text(tablet.Key)}).");
                Notify.Chat($"Artifact code noted: <color=#c27eff>{TrackerPanel.Name(tablet.Key).Replace("Artifact Code: ", "")}</color>");
            }
        }

        private static bool CanRead(Tablet tablet, Camera camera)
        {
            if (!camera || !camera.isActiveAndEnabled || !tablet.Display.isActiveAndEnabled) return false;
            var eye = camera.transform.position;
            var infos = tablet.Display.artifactCompoundDisplayInfos;
            var spacing = Vector3.Distance(infos[0].decal.transform.position, infos[1].decal.transform.position);
            float low = float.MaxValue, high = float.MinValue, near = float.MaxValue;
            for (var i = 0; i < infos.Length; i++)
            {
                if ((tablet.Slots & 1 << i) == 0) continue;
                var symbol = infos[i].decal.transform.position;
                var view = camera.WorldToViewportPoint(symbol);
                if (view.z <= 0f || view.x < 0.02f || view.x > 0.98f || view.y < 0.02f || view.y > 0.98f) return false;
                low = Mathf.Min(low, view.y);
                high = Mathf.Max(high, view.y);
                near = Mathf.Min(near, view.z);
                // The symbol lies on the tablet's own surface, so stopping just before it is fine.
                if (IsHidden(eye, symbol, spacing * 0.6f)) return false;
            }
            // A whole tablet is about three spacings high.
            var height = spacing * 3f / (2f * near * Mathf.Tan(camera.fieldOfView * 0.5f * Mathf.Deg2Rad));
            return height >= (spacing > HugeSpacing ? HugeReadableHeight : ReadableHeight);
        }

        /// <summary>Whether something you can't see through is between the eye and a point, not counting what is close to the point.</summary>
        private static bool IsHidden(Vector3 eye, Vector3 point, float close)
        {
            var way = point - eye;
            return Physics.RaycastAll(eye, way, way.magnitude, LayerIndex.world.mask, QueryTriggerInteraction.Ignore)
                .Any(hit => Vector3.Distance(hit.point, point) > close && !IsSeeThrough(hit.collider));
        }

        /// <summary>Water, which the glass-like wall around the Bazaar's tablet is made of too.</summary>
        private static bool IsSeeThrough(Collider collider)
        {
            var renderer = collider.GetComponent<Renderer>();
            var material = renderer ? renderer.sharedMaterial : null;
            return material && material.shader.name.StartsWith("CalmWater");
        }

        // ------------------------------------------------------------------ the generator

        private static bool PortalDialerController_PerformActionServer(On.RoR2.PortalDialerController.orig_PerformActionServer orig, PortalDialerController self, byte[] sequence)
        {
            var store = Store;
            if (store != null && NetworkServer.active && sequence.Length == 9)
            {
                var key = store.ArtifactCodes.FirstOrDefault(p => Sequence(p.Value.Code).SequenceEqual(sequence)).Key;
                if (key != null && Enter(key)) return false; // no portal; the generator is ready for the next code
            }
            return orig(self, sequence);
        }

        /// <summary>The generator's bytes for a code.</summary>
        internal static byte[] Sequence(string code)
        {
            var values = new Dictionary<char, byte> { ['C'] = 1, ['T'] = 3, ['D'] = 5, ['S'] = 7 }; // ArtifactCompoundDef.value
            return DialOrder.Select(place => values[code[place - 1]]).ToArray();
        }

        /// <summary>Records an entered code; false if it was before.</summary>
        internal static bool Enter(string key)
        {
            var store = Store;
            if (store == null || !store.EnteredCodes.Add(key)) return false;
            store.Save();
            Version++;
            Log.Info($"Artifact codes: entered {key}.");
            Notify.Chat($"Artifact code accepted: <color=#c27eff>{TrackerPanel.Name(key).Replace("Artifact Code: ", "")}</color>");
            foreach (var tablet in Tablets.Where(t => t.Display && t.Key == key))
            {
                var infos = tablet.Display.artifactCompoundDisplayInfos;
                for (var i = 0; i < infos.Length; i++) infos[i].decal.Material = tablet.Original[i].decalMaterial;
            }
            Tablets.RemoveAll(t => t.Key == key);
            Entered?.Invoke(key);
            return true;
        }

        // ------------------------------------------------------------------ for the tracker

        private static int SeenSlots(string key) => Store is ProgressStore store && store.SeenCodeSlots.TryGetValue(key, out var slots) ? slots : 0;

        /// <summary>Whether the whole code has been seen.</summary>
        internal static bool Known(string key) => SeenSlots(key) == AllSlots;

        /// <summary>Whether a scene is where this check goes on: a tablet not read yet, or a generator for a known code.</summary>
        internal static bool OnScene(string key, string scene)
        {
            var store = Store;
            if (store == null || scene == null || !store.ArtifactCodes.TryGetValue(key, out var spec)) return false;
            if (Known(key)) return store.CodeGenerators.Contains(scene);
            var here = HalfOf(spec, scene);
            return spec.Scenes.Contains(scene) && (SeenSlots(key) & here) != here;
        }

        /// <summary>The codes seen, at least in part, and not entered yet.</summary>
        internal static List<string> Noted() =>
            Store is ProgressStore store
                ? store.ArtifactCodes.Keys.Where(key => SeenSlots(key) != 0 && !store.EnteredCodes.Contains(key)).ToList()
                : new List<string>();

        /// <summary>A code as symbols, row by row; "?" for the part not seen.</summary>
        internal static string[] Rows(string key)
        {
            var spec = Store?.ArtifactCodes[key];
            var seen = SeenSlots(key);
            var symbols = new Dictionary<char, string> { ['C'] = "●", ['T'] = "▲", ['D'] = "◆", ['S'] = "■" };
            string Symbol(int i) => (seen & 1 << i) != 0 ? symbols[spec.Code[i]] : "?";
            return Enumerable.Range(0, 3).Select(row => string.Join(" ", Enumerable.Range(row * 3, 3).Select(Symbol))).ToArray();
        }

        private static string Text(string key) => string.Join(" / ", Rows(key));

        /// <summary>What to do for the check, for the tracker.</summary>
        internal static string Description(string key) =>
            Known(key) ? $"Enter it at the Compound Generator:  {Text(key)}" : "Find the tablet with the code on this stage.";

        // ------------------------------------------------------------------ dev

        /// <summary>Dev: the seed's codes, and the tablets on this stage.</summary>
        internal static IEnumerable<string> Describe()
        {
            var store = Store;
            if (store == null) yield break;
            foreach (var pair in store.ArtifactCodes)
                yield return $"{pair.Key}: {pair.Value.Code} on {string.Join(", ", pair.Value.Scenes)}; seen {Convert.ToString(SeenSlots(pair.Key), 2)}{(store.EnteredCodes.Contains(pair.Key) ? ", entered" : "")}";
            foreach (var tablet in Tablets.Where(t => t.Display))
                yield return $"here: {tablet.Display.name} ({tablet.Key}) at {tablet.Display.transform.position}";
        }

        internal static void DevSee(string key)
        {
            var store = Store;
            if (store == null || !store.ArtifactCodes.ContainsKey(key)) return;
            store.SeenCodeSlots[key] = AllSlots;
            store.Save();
            Version++;
        }
    }
}
