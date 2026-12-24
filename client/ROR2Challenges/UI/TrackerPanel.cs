using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using RoR2;
using RoR2.UI;
using ROR2Challenges.Challenges;
using ROR2Challenges.Connection;
using ROR2Challenges.Safety;
using ROR2Challenges.Tracker;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ROR2Challenges.UI
{
    /// <summary>
    /// The in-game tracker (M12): while the scoreboard is open (TAB), a panel at the left edge lists the
    /// unchecked locations you can do at this moment (<see cref="TrackerLogic"/>), in two sections:
    /// "This stage" (kills, interactables and challenges tied to the environment you're on) and "This
    /// run" (everything else, for the survivor you're playing). Challenges show their description and,
    /// where something counts up, their progress (<see cref="ChallengeProgress"/>). Visits are left out:
    /// arriving is the check. Mouse wheel scrolls; the position stays between openings. ap_tracker prints
    /// the same list to the console.
    /// </summary>
    internal static class TrackerPanel
    {
        private const float Width = 470f;
        private const float Height = 620f;
        private const float ScrollStep = 60f;
        private const float RefreshEvery = 1f;

        private static TrackerLogic _logic;
        private static bool _configured;
        private static Dictionary<string, string> _environmentScenes = new Dictionary<string, string>();
        private static readonly Dictionary<long, string> Names = new Dictionary<long, string>();

        private static GameObject _root;
        private static RectTransform _viewport;
        private static TextMeshProUGUI _text;
        private static float _scroll;
        private static float _nextRefresh;
        private static bool _shown;

        /// <summary>The seed's tracker logic (null before connecting, or for seeds from before the tracker).</summary>
        internal static TrackerLogic Logic => ApConnection.IsConnected ? _logic : null;

        /// <summary>Whether this seed is too old for the tracker (connected, but no tracker logic).</summary>
        internal static bool OldSeed => _configured && _logic == null;

        /// <summary>The environment's base scene ("lakes" for Viscous Falls).</summary>
        internal static string BaseScene(string scene) =>
            scene != null && _environmentScenes.TryGetValue(scene, out var env) ? env : scene;

        /// <summary>Dev: keep the panel open without holding TAB (screenshots in unattended tests).</summary>
        internal static bool Pinned;

        internal static void Install()
        {
            RoR2Application.onUpdate += Update;
        }

        /// <summary>From the slot data on connect; logic is null for seeds from before the tracker.</summary>
        internal static void Configure(TrackerLogic logic, Dictionary<string, string> environmentScenes)
        {
            _logic = logic;
            _configured = true;
            _environmentScenes = environmentScenes ?? new Dictionary<string, string>();
            Names.Clear();
            _nextRefresh = 0f;
        }

        private static void Update()
        {
            var show = ProfileGuard.IsActive && Run.instance && (Pinned || ScoreboardOpen());
            if (show && _root == null && !Build()) return;
            if (_root == null) return;
            if (show != _shown)
            {
                _shown = show;
                _root.SetActive(show);
                _nextRefresh = 0f; // keeps its scroll position (clamped when the list gets shorter)
            }
            if (!show) return;
            var refreshed = Time.unscaledTime >= _nextRefresh;
            if (refreshed)
            {
                _nextRefresh = Time.unscaledTime + RefreshEvery;
                _text.text = Render();
            }
            var step = -Input.mouseScrollDelta.y * ScrollStep;
            if (step != 0f || refreshed) Scroll(step);
        }

        private static bool ScoreboardOpen() =>
            HUD.readOnlyInstanceList.Any(hud => hud && hud.scoreboardPanel && hud.scoreboardPanel.activeSelf);

        private static void Scroll(float step)
        {
            LayoutRebuilder.ForceRebuildLayoutImmediate(_text.rectTransform);
            var max = Mathf.Max(0f, _text.preferredHeight - _viewport.rect.height);
            _scroll = Mathf.Clamp(_scroll + step, 0f, max);
            _text.rectTransform.anchoredPosition = new Vector2(0f, _scroll);
        }

        /// <summary>The list as plain text lines (ap_tracker).</summary>
        internal static IEnumerable<string> Describe() =>
            Regex.Replace(Render(), "<[^>]+>", "").Split('\n').Where(line => line.Trim().Length > 0);

        private static string Render()
        {
            var text = new StringBuilder("<color=#c47cff>Archipelago</color>  <color=#a0a0a0>what you can check right now</color>\n");
            if (!ApConnection.IsConnected) return text.Append("\nNot connected.").ToString();
            if (_configured && _logic == null)
                return text.Append("\nThis seed was generated before the tracker existed; generate a new one to use it.").ToString();
            if (_logic == null) return text.ToString();

            var scene = SceneCatalog.mostRecentSceneDef;
            var body = Tracking.LocalSurvivor.BodyName;
            var moment = new TrackerLogic.Moment
            {
                Items = ApConnection.ReceivedItemIds(),
                Body = body,
                Environment = scene ? BaseScene(scene.cachedName) : null,
                StagesCleared = Run.instance ? Run.instance.stageClearCount : 0,
            };
            var achievable = _logic.Achievable(moment, CheckCounts.OpenKeys());

            var stage = achievable.Where(key => _logic.StageBound(key) && ApConnection.OnThisVariant(key, scene ? scene.cachedName : null)).ToList();
            var run = achievable.Where(key => !_logic.StageBound(key)).ToList();
            var sceneName = scene ? Language.GetString(scene.nameToken) : "?";
            Section(text, "This stage", sceneName, stage);
            Codes(text);
            Section(text, "This run", body != null ? "as " + SurvivorName(body) : null, run);
            return text.ToString();
        }

        /// <summary>The artifact codes seen so far and not entered yet, as the tablets show them.</summary>
        private static void Codes(StringBuilder text)
        {
            var noted = ArtifactCodes.Noted();
            if (noted.Count == 0) return;
            text.Append($"\n<b>Artifact codes seen</b>  <color=#707070>({noted.Count})</color>\n");
            foreach (var key in noted.OrderBy(Name))
            {
                text.Append("  •<indent=1.1em>").Append(Name(key).Replace("Artifact Code: ", "")).Append("</indent>\n");
                foreach (var row in ArtifactCodes.Rows(key)) text.Append($"<indent=2em><color=#c27eff>{row}</color></indent>\n");
            }
        }

        internal static void Section(StringBuilder text, string title, string detail, List<string> keys)
        {
            text.Append($"\n<b>{title}</b>");
            if (!string.IsNullOrEmpty(detail)) text.Append($"  <color=#a0a0a0>{detail}</color>");
            text.Append($"  <color=#707070>({keys.Count})</color>\n");
            if (keys.Count == 0)
            {
                text.Append("<color=#808080>   nothing to check</color>\n");
                return;
            }
            foreach (var key in keys.OrderBy(Rank).ThenBy(Name))
            {
                // <indent> holds for wrapped lines too.
                text.Append("  •<indent=1.1em>").Append(Name(key));
                var count = ChallengeProgress.Count(key);
                if (!string.IsNullOrEmpty(count)) text.Append($"  <color=#ffd34d>{count}</color>");
                text.Append("</indent>\n");
                var description = ChallengeProgress.Description(key);
                if (!string.IsNullOrEmpty(description))
                    text.Append($"<indent=1.1em><size=15><color=#a8a8a8>{description}</color></size></indent>\n");
            }
        }

        /// <summary>Challenges, wins and codes to enter here first, then kills, elites and interactables.</summary>
        private static int Rank(string key)
        {
            if (key.StartsWith("kill:")) return 1;
            if (key.StartsWith("elite:")) return 2;
            if (key.StartsWith("code:")) return ArtifactCodes.Known(key) ? 0 : 3;
            if (key.StartsWith("use:") || key.StartsWith("newt:") || key.StartsWith("shop:")) return 3;
            return 0;
        }

        internal static string Name(string key)
        {
            if (!ApConnection.LocationIds.TryGetValue(key, out var id)) return key;
            if (!Names.TryGetValue(id, out var name))
            {
                name = ApConnection.LocationName(id);
                if (string.IsNullOrEmpty(name)) return key;
                Names[id] = name;
            }
            return name;
        }

        internal static string SurvivorName(string bodyName)
        {
            var survivor = SurvivorCatalog.GetSurvivorDef(SurvivorCatalog.GetSurvivorIndexFromBodyIndex(BodyCatalog.FindBodyIndex(bodyName)));
            return survivor ? Language.GetString(survivor.displayNameToken) : bodyName;
        }

        private static bool Build()
        {
            if (!HGTextMeshProUGUI.defaultLanguageFont) return false;

            _root = new GameObject("ArchipelagoTracker");
            Object.DontDestroyOnLoad(_root);
            var canvas = _root.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 90;
            var scaler = _root.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 1f;

            var panel = new GameObject("Panel", typeof(RectTransform), typeof(Image));
            panel.transform.SetParent(_root.transform, false);
            var panelRect = (RectTransform)panel.transform;
            panelRect.anchorMin = panelRect.anchorMax = new Vector2(0f, 0.5f);
            panelRect.pivot = new Vector2(0f, 0.5f);
            panelRect.sizeDelta = new Vector2(Width, Height);
            panelRect.anchoredPosition = new Vector2(24f, 20f);
            var background = panel.GetComponent<Image>();
            background.color = new Color(0.05f, 0.05f, 0.07f, 0.85f);
            background.raycastTarget = false;

            var viewport = new GameObject("Viewport", typeof(RectTransform), typeof(RectMask2D));
            viewport.transform.SetParent(panelRect, false);
            _viewport = (RectTransform)viewport.transform;
            _viewport.anchorMin = Vector2.zero;
            _viewport.anchorMax = Vector2.one;
            _viewport.offsetMin = new Vector2(14f, 10f);
            _viewport.offsetMax = new Vector2(-14f, -10f);

            var go = new GameObject("Text", typeof(RectTransform));
            go.transform.SetParent(_viewport, false);
            _text = go.AddComponent<HGTextMeshProUGUI>();
            _text.fontSize = 18f;
            _text.richText = true;
            _text.enableWordWrapping = true;
            _text.raycastTarget = false;
            _text.color = new Color(0.92f, 0.92f, 0.9f);
            var rect = _text.rectTransform;
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(1f, 1f);
            rect.pivot = new Vector2(0.5f, 1f);
            rect.sizeDelta = Vector2.zero;
            go.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            _root.SetActive(false);
            _shown = false;
            return true;
        }
    }
}
