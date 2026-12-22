using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text;
using RoR2;
using RoR2.UI;
using ROR2Challenges.Safety;
using ROR2Challenges.Tracker;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ROR2Challenges.UI
{
    /// <summary>
    /// On the character select screen:
    ///   - an "Archipelago" tab next to the survivor's own tabs (Overview, Skills, ...), listing what you
    ///     can check this run as that survivor (<see cref="CheckCounts.ForSurvivor"/>): the checks that
    ///     need that survivor in full, and how many any survivor could do;
    ///   - on every playable survivor's icon, the number of checks that need that survivor.
    /// The tab is a copy of the Overview tab (button and page); the copy's text is ours.
    /// </summary>
    internal static class SurvivorChecksTab
    {
        private const float RefreshEvery = 1f;
        private const string HeaderName = "Archipelago";

        private static readonly FieldInfo CurrentSurvivorField =
            typeof(CharacterSelectController).GetField("currentSurvivorDef", BindingFlags.Instance | BindingFlags.NonPublic);

        private static CharacterSelectController _controller;
        private static TextMeshProUGUI _pageText;
        private static readonly Dictionary<SurvivorIconController, TextMeshProUGUI> Badges = new Dictionary<SurvivorIconController, TextMeshProUGUI>();
        private static float _nextRefresh;
        private static float _nextSearch;
        private static string _shownFor;
        private static bool _tabTried;

        internal static void Install()
        {
            RoR2Application.onUpdate += Update;
        }

        private static void Update()
        {
            if (!ProfileGuard.IsActive) return;
            if (!_controller)
            {
                // The character select screen only exists in the lobby, never during a run.
                if (Run.instance || Time.unscaledTime < _nextSearch) return;
                _nextSearch = Time.unscaledTime + 0.5f;
                _controller = Object.FindObjectOfType<CharacterSelectController>();
                if (!_controller) return;
                _pageText = null;
                _tabTried = false;
                Badges.Clear();
                _nextRefresh = 0f;
                _shownFor = null;
            }
            if (!_tabTried)
            {
                _tabTried = true; // a failed build is logged once, not retried every frame
                _pageText = BuildTab(_controller);
            }
            var survivor = CurrentSurvivor();
            var name = survivor ? survivor.cachedName : null;
            if (Time.unscaledTime < _nextRefresh && name == _shownFor) return;
            _nextRefresh = Time.unscaledTime + RefreshEvery;
            _shownFor = name;
            if (_pageText) _pageText.text = Render(survivor);
            UpdateBadges();
        }

        internal static SurvivorDef CurrentSurvivor() =>
            _controller && CurrentSurvivorField != null ? CurrentSurvivorField.GetValue(_controller) as SurvivorDef : null;

        private static string BodyOf(SurvivorDef survivor) =>
            survivor && survivor.bodyPrefab ? survivor.bodyPrefab.name : null;

        /// <summary>The tab's text for a survivor (also ap_checks).</summary>
        internal static string Render(SurvivorDef survivor)
        {
            var text = new StringBuilder();
            if (!Connection.ApConnection.IsConnected) return "<color=#a0a0a0>Not connected to Archipelago.</color>";
            if (TrackerPanel.OldSeed) return "<color=#a0a0a0>This seed was generated before the tracker existed; generate a new one to see checks here.</color>";
            var checks = CheckCounts.ForSurvivor(BodyOf(survivor));
            if (!survivor || checks == null) return "";
            var name = Language.GetString(survivor.displayNameToken);
            text.Append($"<color=#a0a0a0>What you can check this run, with the items you have.</color>\n");
            TrackerPanel.Section(text, "As " + name, null, checks.AsSurvivor);
            text.Append($"\n<b>Any survivor</b>  <color=#707070>({checks.AnySurvivor.Count})</color>\n");
            text.Append("<color=#a8a8a8><size=15>Kills, interactables, items and other challenges: the TAB tracker lists them in a run.</size></color>\n");
            return text.ToString();
        }

        private static void UpdateBadges()
        {
            foreach (var icon in _controller.GetComponentsInChildren<SurvivorIconController>(true))
            {
                if (!icon) continue;
                if (!Badges.TryGetValue(icon, out var badge) || !badge)
                {
                    badge = BuildBadge(icon);
                    if (!badge) continue;
                    Badges[icon] = badge;
                }
                var checks = icon.survivorIsAvailable ? CheckCounts.ForSurvivor(BodyOf(icon.survivorDef)) : null;
                var count = checks?.AsSurvivor.Count ?? 0;
                badge.transform.parent.gameObject.SetActive(count > 0); // the badge, background and all
                badge.text = count.ToString();
            }
        }

        private static TextMeshProUGUI BuildBadge(SurvivorIconController icon)
        {
            if (!HGTextMeshProUGUI.defaultLanguageFont) return null;
            var go = new GameObject("ArchipelagoChecks", typeof(RectTransform));
            go.transform.SetParent(icon.transform, false);
            var rect = (RectTransform)go.transform;
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(1f, 1f);
            rect.anchoredPosition = new Vector2(-2f, -1f);
            rect.sizeDelta = new Vector2(30f, 22f);
            go.AddComponent<LayoutElement>().ignoreLayout = true;
            var background = go.AddComponent<Image>();
            background.color = new Color(0.30f, 0.12f, 0.45f, 0.9f);
            background.raycastTarget = false;
            var textGo = new GameObject("Text", typeof(RectTransform));
            textGo.transform.SetParent(rect, false);
            var textRect = (RectTransform)textGo.transform;
            textRect.anchorMin = Vector2.zero;
            textRect.anchorMax = Vector2.one;
            textRect.offsetMin = textRect.offsetMax = Vector2.zero;
            var text = textGo.AddComponent<HGTextMeshProUGUI>();
            text.fontSize = 16f;
            text.alignment = TextAlignmentOptions.Center;
            text.raycastTarget = false;
            text.color = Color.white;
            text.enableWordWrapping = false;
            return text;
        }

        /// <summary>Copies the Overview tab (its header button and its page) into an Archipelago tab.</summary>
        private static TextMeshProUGUI BuildTab(CharacterSelectController controller)
        {
            var description = controller.survivorDescription;
            if (!description) return null;
            foreach (var navigation in controller.GetComponentsInChildren<HGHeaderNavigationController>(true))
            {
                if (navigation.headers == null || navigation.headers.Any(h => h.headerName == HeaderName)) continue;
                var index = navigation.headers.FindIndex(h => h.headerRoot && description.transform.IsChildOf(h.headerRoot.transform));
                if (index < 0) continue;
                var overview = navigation.headers[index];
                if (!overview.headerButton) continue;

                var root = Object.Instantiate(overview.headerRoot, overview.headerRoot.transform.parent, false);
                FollowSurvivorColor(controller, navigation, overview.headerRoot, root);
                root.name = "ArchipelagoChecksPanel";
                root.SetActive(false);
                var path = PathFrom(overview.headerRoot.transform, description.transform);
                var page = root.transform.Find(path)?.GetComponent<TextMeshProUGUI>();
                if (!page)
                {
                    Object.Destroy(root);
                    Log.Warning($"Character select: no description copy at {path}; no Archipelago tab.");
                    return null;
                }
                foreach (var language in root.GetComponentsInChildren<LanguageTextMeshController>(true)) Object.Destroy(language);
                page.richText = true;

                var button = Object.Instantiate(overview.headerButton.gameObject, overview.headerButton.transform.parent, false);
                FollowSurvivorColor(controller, navigation, overview.headerButton.gameObject, button);
                button.name = "ArchipelagoChecksButton";
                // The selected tab's highlight frame sits on its button; don't copy it along.
                if (navigation.headerHighlightObject)
                    foreach (Transform child in button.transform)
                        if (child.name == navigation.headerHighlightObject.name) Object.Destroy(child.gameObject);
                button.transform.SetAsLastSibling();
                foreach (var language in button.GetComponentsInChildren<LanguageTextMeshController>(true)) Object.Destroy(language);
                var buttonText = button.GetComponentInChildren<TextMeshProUGUI>(true);
                if (buttonText) buttonText.text = HeaderName;
                var mpButton = button.GetComponent<MPButton>();
                mpButton.onClick = new Button.ButtonClickedEvent();
                mpButton.onClick.AddListener(() => navigation.ChooseHeaderByButton(mpButton));

                navigation.headers.Add(new HGHeaderNavigationController.Header
                {
                    headerButton = mpButton,
                    headerName = HeaderName,
                    tmpHeaderText = buttonText,
                    headerRoot = root,
                    AreConsolePlatformsSupported = true,
                });
                Log.Info($"Character select: Archipelago tab added after {navigation.headers.Count - 1} tab(s) ({string.Join(", ", navigation.headers.Select(h => h.headerName))}); page text at {path}.");
                return page;
            }
            Log.Warning("Character select: found no tab with the survivor description; no Archipelago tab.");
            return null;
        }

        /// <summary>
        /// The game recolors a fixed list of images and texts when the survivor changes. Adds the copies of
        /// the ones in original, so the tab changes along. Call right after copying: the parts then match
        /// one to one.
        /// </summary>
        private static void FollowSurvivorColor(CharacterSelectController controller, HGHeaderNavigationController navigation,
            GameObject original, GameObject copy)
        {
            controller.primaryColorImages = WithCopies(controller.primaryColorImages, navigation, original, copy);
            controller.primaryColorTexts = WithCopies(controller.primaryColorTexts, navigation, original, copy);
        }

        private static T[] WithCopies<T>(T[] colored, HGHeaderNavigationController navigation, GameObject original, GameObject copy)
            where T : Component
        {
            var from = original.GetComponentsInChildren<T>(true);
            var to = copy.GetComponentsInChildren<T>(true);
            if (colored == null || from.Length != to.Length) return colored;
            var highlight = navigation.headerHighlightObject ? navigation.headerHighlightObject.transform : null;
            var result = new List<T>(colored);
            for (var i = 0; i < from.Length; i++)
                // The copied highlight frame is removed below; the game keeps using the original.
                if (colored.Contains(from[i]) && !(highlight && from[i].transform.IsChildOf(highlight))) result.Add(to[i]);
            return result.ToArray();
        }

        /// <summary>Dev: pick a survivor in the lobby, and report the tab's colors next to the game's.</summary>
        internal static string DevPick(string bodyOrName)
        {
            var survivor = SurvivorCatalog.FindSurvivorDef(bodyOrName);
            var user = LocalUserManager.GetFirstLocalUser();
            if (!survivor || user == null || !_controller) return "no such survivor, or not in the lobby";
            user.userProfile.SetSurvivorPreference(survivor);
            return $"picked {survivor.cachedName}";
        }

        internal static string DescribeColors()
        {
            if (!_controller) return "not in the lobby";
            string List<T>(IEnumerable<T> parts) where T : Graphic =>
                string.Join("; ", parts.Select(p => $"{PathFrom(_controller.transform, p.transform).Split('/').Reverse().Take(3).Aggregate((a, b) => b + "/" + a)} #{ColorUtility.ToHtmlStringRGB(p.color)}"));
            return $"{CurrentSurvivor()?.cachedName}: images {List(_controller.primaryColorImages)} | texts {List(_controller.primaryColorTexts)}";
        }

        /// <summary>Dev: open the Archipelago tab (screenshots in unattended tests).</summary>
        internal static bool DevShowTab()
        {
            if (!_controller) return false;
            var navigation = _controller.GetComponentsInChildren<HGHeaderNavigationController>(true)
                .FirstOrDefault(n => n.headers != null && n.headers.Any(h => h.headerName == HeaderName));
            if (!navigation) return false;
            navigation.ChooseHeader(HeaderName);
            return true;
        }

        /// <summary>Badge counts per playable survivor (ap_checks).</summary>
        internal static IEnumerable<string> DescribeSurvivors()
        {
            foreach (var survivor in SurvivorCatalog.orderedSurvivorDefs)
            {
                if (!survivor || survivor.hidden) continue;
                var checks = CheckCounts.ForSurvivor(BodyOf(survivor));
                if (checks == null) yield break;
                yield return $"  {Language.GetString(survivor.displayNameToken)}: {checks.AsSurvivor.Count} as this survivor, {checks.AnySurvivor.Count} any survivor";
            }
        }

        private static string PathFrom(Transform root, Transform target)
        {
            var parts = new List<string>();
            for (var t = target; t && t != root; t = t.parent) parts.Insert(0, t.name);
            return string.Join("/", parts);
        }

        /// <summary>Dev: the character select hierarchy (names, active state, components), for placing UI.</summary>
        internal static IEnumerable<string> DumpHierarchy(int maxDepth)
        {
            var controller = _controller ? _controller : Object.FindObjectOfType<CharacterSelectController>();
            if (!controller) yield break;
            foreach (var line in Dump(controller.transform, 0, maxDepth)) yield return line;
            foreach (var navigation in controller.GetComponentsInChildren<HGHeaderNavigationController>(true))
                yield return $"headers of {navigation.name}: " + string.Join(", ", navigation.headers.Select(h =>
                    $"{h.headerName} (button {(h.headerButton ? h.headerButton.name : "-")}, root {(h.headerRoot ? h.headerRoot.name : "-")})"));
        }

        private static IEnumerable<string> Dump(Transform t, int depth, int maxDepth)
        {
            var components = string.Join(",", t.GetComponents<Component>().Where(c => c && !(c is Transform)).Select(c => c.GetType().Name));
            yield return $"{new string(' ', depth * 2)}{t.name}{(t.gameObject.activeSelf ? "" : " (off)")} [{components}]";
            if (depth >= maxDepth) yield break;
            foreach (Transform child in t)
            foreach (var line in Dump(child, depth + 1, maxDepth))
                yield return line;
        }
    }
}
