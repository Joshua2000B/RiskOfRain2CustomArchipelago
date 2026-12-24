using System.Collections.Generic;
using BepInEx.Configuration;
using RoR2.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ROR2Challenges.UI
{
    /// <summary>
    /// The Archipelago log (M12): a panel at the right edge of the screen, in the menus and in runs.
    /// Closed, it shows the newest lines for a few seconds, like the chat does; opened (F6 by default,
    /// or ap_log), it shows the whole history (the last 300 lines) and scrolls with the mouse wheel or
    /// Page Up/Down. Lines are TextMeshPro rich text.
    /// </summary>
    internal static class ApLog
    {
        private const int MaxLines = 300;
        private const float ShowFor = 10f;
        private const float FadeFor = 2f;
        private const float Width = 560f;
        private const float Height = 340f;
        private const float ScrollStep = 60f;

        private sealed class Line
        {
            public float At;
            public TextMeshProUGUI Text;
        }

        private static readonly List<Line> Lines = new List<Line>();
        private static readonly List<string> Early = new List<string>(); // added before the panel exists

        private static ConfigEntry<KeyboardShortcut> _toggleKey;
        private static GameObject _root;
        private static Image _background;
        private static Image _feedBackground;
        private static RectTransform _viewport;
        private static RectTransform _content;
        private static TextMeshProUGUI _header;
        private static bool _open;
        private static float _scroll;

        internal static bool IsOpen => _open;
        internal static string KeyName => _toggleKey?.Value.ToString() ?? "F6";

        internal static void BindConfig(ConfigFile config)
        {
            _toggleKey = config.Bind("UI", "LogKey", new KeyboardShortcut(KeyCode.F6),
                "Opens and closes the Archipelago log.");
        }

        internal static void Install()
        {
            RoR2.RoR2Application.onUpdate += Update;
        }

        /// <summary>Adds a line (rich text). Main thread only.</summary>
        internal static void Add(string message)
        {
            if (_root == null && !Build())
            {
                Early.Add(message);
                return;
            }
            // Scrolled back: keep the reader's place (new lines grow the content at the bottom).
            var keepPlace = _open && _scroll > 0f;
            var before = _content.rect.height;
            var text = NewText(_content, message, 20f);
            Lines.Add(new Line { At = Time.unscaledTime, Text = text });
            while (Lines.Count > MaxLines)
            {
                Object.Destroy(Lines[0].Text.gameObject);
                Lines.RemoveAt(0);
            }
            if (!keepPlace) _scroll = 0f;
            Refresh();
            if (keepPlace)
            {
                _scroll += _content.rect.height - before;
                Refresh();
            }
        }

        internal static void Toggle()
        {
            if (!Safety.ProfileGuard.IsActive || _root == null && !Build()) return;
            _open = !_open;
            _scroll = 0f;
            Refresh();
        }

        private static bool Build()
        {
            // The game's font is ready once its language is loaded.
            if (!HGTextMeshProUGUI.defaultLanguageFont) return false;

            _root = new GameObject("ArchipelagoLog");
            Object.DontDestroyOnLoad(_root);
            var canvas = _root.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 100;
            var scaler = _root.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 1f;

            var panel = new GameObject("Panel", typeof(RectTransform), typeof(Image));
            panel.transform.SetParent(_root.transform, false);
            var panelRect = (RectTransform)panel.transform;
            panelRect.anchorMin = panelRect.anchorMax = new Vector2(1f, 0.5f);
            panelRect.pivot = new Vector2(1f, 0.5f);
            panelRect.sizeDelta = new Vector2(Width, Height);
            panelRect.anchoredPosition = new Vector2(-24f, -40f);
            _background = panel.GetComponent<Image>();
            _background.raycastTarget = false;

            _header = NewText(panelRect, "", 17f);
            var headerRect = _header.rectTransform;
            headerRect.anchorMin = new Vector2(0f, 1f);
            headerRect.anchorMax = new Vector2(1f, 1f);
            headerRect.pivot = new Vector2(0.5f, 1f);
            headerRect.sizeDelta = new Vector2(-24f, 28f);
            headerRect.anchoredPosition = new Vector2(0f, -6f);

            var viewport = new GameObject("Viewport", typeof(RectTransform), typeof(RectMask2D));
            viewport.transform.SetParent(panelRect, false);
            _viewport = (RectTransform)viewport.transform;
            _viewport.anchorMin = Vector2.zero;
            _viewport.anchorMax = Vector2.one;
            _viewport.offsetMin = new Vector2(12f, 8f);
            _viewport.offsetMax = new Vector2(-12f, -36f);

            var content = new GameObject("Content", typeof(RectTransform), typeof(Image), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
            content.transform.SetParent(_viewport, false);
            _content = (RectTransform)content.transform;
            _content.anchorMin = new Vector2(0f, 0f);
            _content.anchorMax = new Vector2(1f, 0f);
            _content.pivot = new Vector2(0.5f, 0f);
            _content.sizeDelta = Vector2.zero;
            var layout = content.GetComponent<VerticalLayoutGroup>();
            layout.childControlHeight = true;
            layout.childControlWidth = true;
            layout.childForceExpandHeight = false;
            layout.childForceExpandWidth = true;
            layout.childAlignment = TextAnchor.LowerLeft;
            layout.spacing = 2f;
            layout.padding = new RectOffset(6, 6, 3, 3);
            _feedBackground = content.GetComponent<Image>();
            _feedBackground.raycastTarget = false;
            content.GetComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            var early = Early.ToArray();
            Early.Clear();
            foreach (var message in early) Add(message);
            Refresh();
            return true;
        }

        private static TextMeshProUGUI NewText(Transform parent, string message, float size)
        {
            var go = new GameObject("Line", typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var text = go.AddComponent<HGTextMeshProUGUI>();
            text.fontSize = size;
            text.richText = true;
            text.enableWordWrapping = true;
            text.raycastTarget = false;
            text.color = new Color(0.92f, 0.92f, 0.9f);
            text.text = message;
            return text;
        }

        /// <summary>
        /// The log's key was pressed, with its modifiers held. Not KeyboardShortcut.IsDown: that one
        /// fails while any other key is held, so it did nothing while walking.
        /// </summary>
        private static bool TogglePressed()
        {
            if (_toggleKey == null) return false;
            var shortcut = _toggleKey.Value;
            if (shortcut.MainKey == KeyCode.None || !Input.GetKeyDown(shortcut.MainKey)) return false;
            foreach (var modifier in shortcut.Modifiers)
                if (!Input.GetKey(modifier)) return false;
            return true;
        }

        private static void Update()
        {
            if (TogglePressed()) Toggle();
            if (_root == null)
            {
                if (Early.Count > 0) Build();
                return;
            }

            if (!_open)
            {
                Fade();
                return;
            }
            var step = Input.mouseScrollDelta.y * ScrollStep;
            if (Input.GetKeyDown(KeyCode.PageUp)) step += Height - 80f;
            if (Input.GetKeyDown(KeyCode.PageDown)) step -= Height - 80f;
            if (step == 0f) return;
            _scroll += step;
            Refresh();
        }

        /// <summary>Closed: recent lines fade out, then hide.</summary>
        private static void Fade()
        {
            var now = Time.unscaledTime;
            var anyVisible = false;
            foreach (var line in Lines)
            {
                var age = now - line.At;
                var visible = age < ShowFor;
                if (line.Text.gameObject.activeSelf != visible) line.Text.gameObject.SetActive(visible);
                if (!visible) continue;
                anyVisible = true;
                line.Text.alpha = age < ShowFor - FadeFor ? 1f : (ShowFor - age) / FadeFor;
            }
            _feedBackground.color = new Color(0f, 0f, 0f, anyVisible ? 0.45f : 0f);
        }

        private static void Refresh()
        {
            if (_root == null) return;
            foreach (var line in Lines)
            {
                if (_open)
                {
                    line.Text.gameObject.SetActive(true);
                    line.Text.alpha = 1f;
                }
            }
            _header.gameObject.SetActive(_open);
            _header.text = $"<color=#c47cff>Archipelago</color>   <size=14><color=#a0a0a0>{KeyName} to close, mouse wheel or Page Up/Down to scroll</color></size>";
            _background.color = new Color(0.05f, 0.05f, 0.07f, _open ? 0.85f : 0f);
            if (_open) _feedBackground.color = Color.clear;
            else Fade();

            LayoutRebuilder.ForceRebuildLayoutImmediate(_content);
            var max = Mathf.Max(0f, _content.rect.height - _viewport.rect.height);
            _scroll = _open ? Mathf.Clamp(_scroll, 0f, max) : 0f;
            _content.anchoredPosition = new Vector2(0f, -_scroll);
        }
    }
}
