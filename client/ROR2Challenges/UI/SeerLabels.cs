using System.Collections.Generic;
using System.Linq;
using RoR2;
using RoR2.UI;
using ROR2Challenges.Safety;
using ROR2Challenges.Tracker;
using TMPro;
using UnityEngine;

namespace ROR2Challenges.UI
{
    /// <summary>
    /// Above every Lunar Seer (the Bazaar's, and the teleporter seers of next_stage_choice), how many
    /// checks are waiting on the stage it points to: the TAB tracker's "This stage" list for that
    /// environment, as the survivor you're playing, with the stages cleared you would arrive with
    /// (<see cref="Stages.StageCounter.ClearsOnArrival"/>), plus the environment's visit if it's still
    /// open (<see cref="CheckCounts.ForStage"/>). ap_checks prints the same.
    /// </summary>
    internal static class SeerLabels
    {
        private const float RefreshEvery = 1f;
        private const float Above = 0.7f;   // metres above the portal
        private const float SizeFactor = 1.4f; // a little bigger than a price: it's read from further away
        private const float FallbackFontSize = 7f;

        private static readonly Dictionary<SeerStationController, TextMeshPro> Labels = new Dictionary<SeerStationController, TextMeshPro>();

        /// <summary>Every seer that has started (the Bazaar's and spawned ones), instead of searching the scene each second.</summary>
        private static readonly List<SeerStationController> Seers = new List<SeerStationController>();
        private static float _nextRefresh;

        internal static void Install()
        {
            RoR2Application.onUpdate += Update;
            RoR2Application.onLateUpdate += FaceCamera;
            On.RoR2.SeerStationController.OnStartClient += (orig, self) =>
            {
                orig(self);
                if (self && !Seers.Contains(self)) Seers.Add(self);
            };
        }

        private static void Update()
        {
            if (Time.unscaledTime < _nextRefresh) return;
            _nextRefresh = Time.unscaledTime + RefreshEvery;
            foreach (var dead in Labels.Keys.Where(seer => !seer).ToList())
            {
                if (Labels[dead]) Object.Destroy(Labels[dead].gameObject);
                Labels.Remove(dead);
            }
            var active = ProfileGuard.IsActive && Run.instance && TrackerPanel.Logic != null;
            if (!active)
            {
                foreach (var label in Labels.Values.Where(l => l)) label.gameObject.SetActive(false);
                return;
            }
            foreach (var (seer, scene, keys) in Describe())
            {
                var label = LabelFor(seer);
                if (!label) continue;
                label.gameObject.SetActive(scene != null && keys != null);
                if (scene == null || keys == null) continue;
                label.text = Text(scene, keys.Count);
                label.transform.position = Anchor(seer);
            }
        }

        /// <summary>Each seer in the scene, the scene it offers and its checks (keys null without tracker logic).</summary>
        internal static IEnumerable<(SeerStationController seer, SceneDef scene, List<string> keys)> Describe()
        {
            var master = Challenges.CustomChallenges.LocalMaster;
            var body = master && master.bodyPrefab ? master.bodyPrefab.name : null;
            Seers.RemoveAll(seer => !seer);
            foreach (var seer in Seers.ToList())
            {
                if (!seer || !seer.isActiveAndEnabled) continue;
                var index = seer.ReturnTargetSceneDefIndex();
                var scene = index >= 0 && index < SceneCatalog.sceneDefCount ? SceneCatalog.GetSceneDef((SceneIndex)index) : null;
                yield return (seer, scene,
                    scene ? CheckCounts.ForStage(scene.cachedName, Stages.StageCounter.ClearsOnArrival(scene), body) : null);
            }
        }

        private static string Text(SceneDef scene, int count)
        {
            var number = count == 0
                ? "<color=#9a9a9a>no checks</color>"
                : $"<color=#c47cff><b>{count}</b> check{(count == 1 ? "" : "s")}</color>";
            return $"{number}\n<size=60%><color=#d8d8d8>{Language.GetString(scene.nameToken)}</color></size>";
        }

        /// <summary>
        /// A copy of the game's price hologram (the cost text over chests and shrines), so the label has
        /// its font and look; its CostHologramContent is removed so the text stays ours.
        /// </summary>
        private static TextMeshPro LabelFor(SeerStationController seer)
        {
            if (Labels.TryGetValue(seer, out var label) && label) return label;
            var prefab = LegacyResourcesAPI.Load<GameObject>("Prefabs/CostHologramContent");
            GameObject go = null;
            if (prefab)
            {
                go = Object.Instantiate(prefab);
                var content = go.GetComponent<CostHologramContent>();
                label = content ? content.targetTextMesh : go.GetComponentInChildren<TextMeshPro>();
                if (content) Object.Destroy(content);
                if (!label)
                {
                    Object.Destroy(go);
                    go = null;
                }
            }
            if (!go)
            {
                if (!HGTextMeshProUGUI.defaultLanguageFont) return null;
                go = new GameObject("ArchipelagoSeerLabel");
                label = go.AddComponent<TextMeshPro>();
                label.font = HGTextMeshProUGUI.defaultLanguageFont;
                label.fontSize = FallbackFontSize;
                label.rectTransform.sizeDelta = new Vector2(12f, 3f);
            }
            go.name = "ArchipelagoSeerLabel";
            // The scale a price hologram gets from its projector's pivot (the prefab itself is at 0).
            var pivot = Pivot(seer);
            var size = pivot ? pivot.lossyScale.x : 1f;
            go.transform.SetParent(seer.transform, false); // goes with the seer's scene
            var lossy = seer.transform.lossyScale.x;
            go.transform.localScale = Vector3.one * SizeFactor * (lossy > 0.0001f ? size / lossy : size);
            label.alignment = TextAlignmentOptions.Bottom;
            label.enableWordWrapping = false;
            label.overflowMode = TextOverflowModes.Overflow;
            label.richText = true;
            label.color = Color.white;
            Labels[seer] = label;
            Log.Info($"Seer label: {(prefab ? "price hologram" : "fallback")} style, font {label.font?.name}, size {label.fontSize}, scale {go.transform.lossyScale.x:0.###}.");
            return label;
        }

        private static Transform Pivot(SeerStationController seer)
        {
            var projector = seer.GetComponentInChildren<RoR2.Hologram.HologramProjector>();
            return projector && projector.hologramPivot ? projector.hologramPivot : null;
        }

        /// <summary>Where the label goes: above the seer's portal, else above its hologram pivot (where a price shows).</summary>
        private static Vector3 Anchor(SeerStationController seer)
        {
            if (seer.targetRenderer)
            {
                var portal = seer.targetRenderer.bounds;
                return new Vector3(portal.center.x, portal.max.y, portal.center.z) + Vector3.up * Above;
            }
            var pivot = Pivot(seer);
            if (pivot) return pivot.position + Vector3.up * 4f;
            var top = TopOf(seer);
            return new Vector3(top.x, Mathf.Min(top.y, seer.transform.position.y + 4f), top.z) + Vector3.up * Above;
        }

        /// <summary>Dev (ap_checks): where each label is.</summary>
        internal static string DescribeLabel(SeerStationController seer)
        {
            var pivot = Pivot(seer);
            var top = TopOf(seer);
            if (!Labels.TryGetValue(seer, out var label) || !label) return $"no label; seer at {seer.transform.position}, top {top.y:0.0}, pivot {(pivot ? pivot.position.ToString() : "none")}";
            return $"label {(label.gameObject.activeInHierarchy ? "shown" : "hidden")} at {label.transform.position}, world scale {label.transform.lossyScale.x:0.###}, " +
                   $"font size {label.fontSize}, alpha {label.color.a}; seer at {seer.transform.position}, top {top.y:0.0}, pivot {(pivot ? pivot.position.ToString() : "none")}";
        }

        private static Vector3 TopOf(SeerStationController seer)
        {
            var renderers = seer.GetComponentsInChildren<Renderer>().Where(r => r && r.enabled && !(r is ParticleSystemRenderer)).ToList();
            if (renderers.Count == 0) return seer.transform.position + Vector3.up * 2f;
            var bounds = renderers[0].bounds;
            foreach (var r in renderers.Skip(1)) bounds.Encapsulate(r.bounds);
            return new Vector3(seer.transform.position.x, bounds.max.y, seer.transform.position.z);
        }

        /// <summary>Labels turn to face the camera.</summary>
        private static void FaceCamera()
        {
            if (Labels.Count == 0) return;
            var rig = CameraRigController.readOnlyInstancesList.FirstOrDefault(r => r && r.sceneCam);
            if (!rig) return;
            var camera = rig.sceneCam.transform;
            foreach (var label in Labels.Values)
            {
                if (!label || !label.gameObject.activeSelf) continue;
                label.transform.rotation = Quaternion.LookRotation(label.transform.position - camera.position, camera.up);
            }
        }
    }
}
