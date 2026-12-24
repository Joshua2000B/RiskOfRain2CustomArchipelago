using System.Linq;
using RoR2;
using RoR2.UI;
using TMPro;
using UnityEngine;

namespace ROR2Challenges.UI
{
    /// <summary>Text in the world, in the look of the game's prices (above Lunar Seers and Newt Shop stands).</summary>
    internal static class WorldLabel
    {
        private const float FallbackFontSize = 7f;

        /// <summary>
        /// A copy of the game's price hologram (the cost text over chests and shrines), so the label has its font
        /// and look; its CostHologramContent is removed so the text stays ours. Size 1 is a price's size. Null
        /// before the game's fonts are loaded.
        /// </summary>
        internal static TextMeshPro Create(string name, Transform parent, float size)
        {
            var prefab = LegacyResourcesAPI.Load<GameObject>("Prefabs/CostHologramContent");
            GameObject go = null;
            TextMeshPro label = null;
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
                go = new GameObject();
                label = go.AddComponent<TextMeshPro>();
                label.font = HGTextMeshProUGUI.defaultLanguageFont;
                label.fontSize = FallbackFontSize;
                label.rectTransform.sizeDelta = new Vector2(12f, 3f);
            }
            go.name = name;
            go.transform.SetParent(parent, false); // goes with its scene
            var lossy = parent.lossyScale.x;
            go.transform.localScale = Vector3.one * (lossy > 0.0001f ? size / lossy : size);
            label.alignment = TextAlignmentOptions.Bottom;
            label.enableWordWrapping = false;
            label.overflowMode = TextOverflowModes.Overflow;
            label.richText = true;
            label.color = Color.white;
            return label;
        }

        /// <summary>The camera labels turn to, or null.</summary>
        internal static Transform Camera()
        {
            var rig = CameraRigController.readOnlyInstancesList.FirstOrDefault(r => r && r.sceneCam);
            return rig ? rig.sceneCam.transform : null;
        }

        internal static void Face(Transform label, Transform camera) =>
            label.rotation = Quaternion.LookRotation(label.position - camera.position, camera.up);
    }
}
