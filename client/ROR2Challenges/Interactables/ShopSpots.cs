using System.Collections.Generic;
using System.IO;
using System.Linq;
using BepInEx;
using Newtonsoft.Json;
using RoR2;
using ROR2Challenges.UI;
using TMPro;
using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.Networking;
using Path = System.IO.Path;

namespace ROR2Challenges.Interactables
{
    /// <summary>
    /// Dev (user, 2026-12-24): marks spots for the Newt Shop's stands by standing on them. Each spot gets a
    /// preview stand, and all of them go to a file whose numbers fit <see cref="NewtShop"/>'s places. The real
    /// stands don't move: the chosen spots are copied into the code by hand.
    /// </summary>
    internal static class ShopSpots
    {
        private const float PriceSize = 0.6f; // of a price

        private static readonly List<GameObject> Previews = new List<GameObject>();
        private static readonly List<TextMeshPro> Labels = new List<TextMeshPro>();

        internal static string FilePath => Path.Combine(Paths.ConfigPath, "ROR2Challenges", "shop_spots.json");

        private static Dictionary<string, List<ShopPlace>> Load() => File.Exists(FilePath)
            ? JsonConvert.DeserializeObject<Dictionary<string, List<ShopPlace>>>(File.ReadAllText(FilePath))
            : new Dictionary<string, List<ShopPlace>>();

        private static void Save(Dictionary<string, List<ShopPlace>> spots)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(FilePath));
            File.WriteAllText(FilePath, JsonConvert.SerializeObject(spots, Formatting.Indented));
        }

        /// <summary>Marks the floor under you; the stand's price side faces where you look.</summary>
        internal static string Mark()
        {
            var body = LocalUserManager.GetFirstLocalUser()?.cachedBody;
            var scene = Scene;
            if (!body || scene == null) return "You need to be in a run to mark a spot.";
            if (!NewtShop.FindFloor(body.footPosition, out var floor)) return "There is no floor under you, so nothing was marked.";
            var platform = NewtShop.Platform(scene);
            if (!platform && NewtShop.IsWinnowing(scene)) return "The final platform isn't here yet, so nothing was marked.";

            var look = body.inputBank.aimDirection;
            var spots = Load();
            if (!spots.TryGetValue(scene, out var here)) spots[scene] = here = new List<ShopPlace>();
            here.Add(ShopPlace.At(floor, Mathf.Atan2(-look.z, look.x) * Mathf.Rad2Deg, platform));
            Save(spots);
            Show(here, platform);
            return $"Marked spot {here.Count}. {Count(scene, here)}";
        }

        /// <summary>Takes a spot of this environment out again; the last one without a number.</summary>
        internal static string Unmark(int? number)
        {
            var scene = Scene;
            var spots = Load();
            if (scene == null || !spots.TryGetValue(scene, out var here)) return "No spots are marked here.";
            var index = (number ?? here.Count) - 1;
            if (index < 0 || index >= here.Count) return $"There is no spot {number} here. {Count(scene, here)}";
            here.RemoveAt(index);
            if (here.Count == 0) spots.Remove(scene);
            Save(spots);
            Show(here, NewtShop.Platform(scene));
            return $"Removed spot {index + 1}; the ones after it move up. {Count(scene, here)}";
        }

        /// <summary>Shows this environment's spots again, and lists all of them.</summary>
        internal static IEnumerable<string> ShowHere()
        {
            var scene = Scene;
            var spots = Load();
            if (scene != null && spots.TryGetValue(scene, out var here)) Show(here, NewtShop.Platform(scene));
            if (spots.Count == 0) yield return "No spots are marked yet.";
            foreach (var pair in spots)
            {
                yield return Count(pair.Key, pair.Value);
                for (var i = 0; i < pair.Value.Count; i++) yield return $"  {i + 1}: {pair.Value[i]}";
            }
        }

        private static string Scene => Run.instance && Stage.instance && Stage.instance.sceneDef ? Stage.instance.sceneDef.cachedName : null;

        private static string Count(string scene, List<ShopPlace> spots)
        {
            var def = SceneCatalog.GetSceneDefFromSceneName(scene);
            var stands = NewtShop.StandsOn(scene);
            return $"{(def ? Language.GetString(def.nameToken) : scene)}: {spots.Count} marked, for {stands} shop stand{(stands == 1 ? "" : "s")}.";
        }

        // ------------------------------------------------------------------ previews

        private static void Show(List<ShopPlace> spots, Transform platform)
        {
            foreach (var preview in Previews.Where(p => p)) Object.Destroy(preview);
            Previews.Clear();
            Labels.Clear();
            RoR2Application.onLateUpdate -= FaceCamera;
            RoR2Application.onLateUpdate += FaceCamera;
            var prefab = Addressables.LoadAssetAsync<GameObject>(NewtShop.StandAddress).WaitForCompletion();
            for (var i = 0; i < spots.Count; i++) Previews.Add(Preview(prefab, $"Spot {i + 1}", spots[i], platform));
        }

        /// <summary>Only the look of a stand: nothing to buy, nothing to bump into, and only on this computer.</summary>
        private static GameObject Preview(GameObject prefab, string name, ShopPlace place, Transform platform)
        {
            var asleep = new GameObject("NewtShopPreview"); // so none of the stand's own parts wake up
            asleep.SetActive(false);
            var go = Object.Instantiate(prefab, asleep.transform);
            go.transform.SetPositionAndRotation(place.Position(platform), place.Rotation(platform));
            go.transform.localScale = Vector3.one * NewtShop.StandSize;
            var price = go.GetComponent<RoR2.Hologram.HologramProjector>().hologramPivot;
            foreach (var part in go.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(part);
            // Network parts need the identity, so it goes last.
            foreach (var part in go.GetComponentsInChildren<MonoBehaviour>(true).OrderBy(p => p is NetworkIdentity ? 2 : p is NetworkBehaviour ? 0 : 1).ToList())
                Object.DestroyImmediate(part);
            AddLabel(go.transform, go.transform.position + Vector3.up * NewtShop.LabelHeight, name, NewtShop.LabelSize);
            AddLabel(go.transform, price.position, "Price", PriceSize);
            asleep.SetActive(true);
            return asleep;
        }

        private static void AddLabel(Transform stand, Vector3 position, string text, float size)
        {
            var label = WorldLabel.Create("NewtShopPreviewLabel", stand, size);
            if (!label) return;
            WorldLabel.Place(label, stand, position);
            label.text = text;
            Labels.Add(label);
        }

        private static void FaceCamera()
        {
            var camera = Labels.Count > 0 ? WorldLabel.Camera() : null;
            if (!camera) return;
            foreach (var label in Labels.Where(l => l)) WorldLabel.Face(label.transform, camera);
        }
    }
}
