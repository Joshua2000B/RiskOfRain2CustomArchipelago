using System;
using System.Linq;
using Rewired;
using RoR2;
using RoR2.UI;
using RoR2.UI.MainMenu;
using ROR2Challenges.Connection;
using ROR2Challenges.Progress;
using ROR2Challenges.Safety;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace ROR2Challenges.UI
{
    /// <summary>
    /// The connect panel (M12): on the title screen, only while an Archipelago profile is signed in. Server
    /// (host:port), slot and optional password; Connect, or Reconnect to the profile's own slot and last
    /// server (as ap_reconnect), or Disconnect. The status line says whether you're connected, and the
    /// last attempt's result shows below the buttons. Fields start from the profile's last server and slot.
    /// Enter in a field connects, Tab moves to the next field.
    ///
    /// Clicks and focus are handled here rather than by Unity's event system: RoR2 runs several
    /// MPEventSystems and swaps EventSystem.current between them, so a plain TMP_InputField loses its
    /// focus (and the keys go to menu navigation). Like the game's console, the focused field is kept
    /// selected in player 1's event system every frame.
    /// </summary>
    internal static class ConnectPanel
    {
        private const float Width = 460f;
        private const float Height = 318f;
        private static readonly Color Background = new Color(0.05f, 0.05f, 0.07f, 0.88f);
        private static readonly Color FieldColor = new Color(0.16f, 0.16f, 0.2f, 1f);
        private static readonly Color ButtonColor = new Color(0.36f, 0.2f, 0.5f, 1f);
        private static readonly Color ButtonHover = new Color(0.5f, 0.3f, 0.68f, 1f);
        private static readonly Color ButtonDisabled = new Color(0.25f, 0.2f, 0.3f, 0.7f);

        private sealed class PanelButton
        {
            public GameObject Go;
            public Image Image;
            public Action OnClick;
        }

        private static GameObject _root;
        private static TextMeshProUGUI _status;
        private static TextMeshProUGUI _profileLine;
        private static TextMeshProUGUI _message;
        private static TMP_InputField _server;
        private static TMP_InputField _slot;
        private static TMP_InputField _password;
        private static TMP_InputField[] _fields = new TMP_InputField[0];
        private static PanelButton _connect;
        private static PanelButton _reconnect;
        private static PanelButton _disconnect;
        private static PanelButton[] _buttons = new PanelButton[0];
        private static TMP_InputField _focused;
        private static PanelButton _pressed;
        private static UserProfile _filledFor;
        private static bool _shown;

        internal static void Install()
        {
            RoR2Application.onUpdate += Update;
            ApConnection.ConnectFinished += (ok, message) =>
                SetMessage(ok ? $"<color=#7cff9a>{message}</color>" : $"<color=#ff7a7a>{message}</color>");
        }

        private static bool OnTitleScreen()
        {
            var menu = MainMenuController.instance;
            return menu && !Run.instance && menu.currentMenuScreen && menu.currentMenuScreen == menu.titleMenuScreen;
        }

        private static void Update()
        {
            var show = ProfileGuard.IsActive && OnTitleScreen();
            if (show && _root == null && !Build()) return;
            if (_root == null) return;
            if (show != _shown)
            {
                _shown = show;
                _root.SetActive(show);
                if (!show) Unfocus();
            }
            if (!show) return;

            var profile = ProfileGuard.ActiveProfile;
            var store = ProgressStore.For(profile);
            if (_filledFor != profile)
            {
                _filledFor = profile;
                _server.text = store.LastServer ?? "archipelago.gg:";
                _slot.text = store.BoundSlot ?? "";
                _password.text = "";
                _message.text = "";
            }

            var connected = ApConnection.IsConnected;
            var connecting = ApConnection.IsConnecting;
            _status.text = connected ? $"<color=#7cff9a>Connected</color> as {ApConnection.ConnectedSlot}"
                : connecting ? "<color=#ffd34d>Connecting...</color>" : "<color=#a0a0a0>Not connected</color>";
            _profileLine.text = store.BoundSlot != null
                ? $"<color=#a0a0a0>This profile plays slot</color> {store.BoundSlot}<color=#a0a0a0>{(store.LastServer != null ? " on " + store.LastServer : "")}</color>"
                : "<color=#a0a0a0>New profile: it binds to the first seed and slot you connect to.</color>";
            _connect.Go.SetActive(!connected);
            _reconnect.Go.SetActive(!connected && store.BoundSlot != null && store.LastServer != null);
            _disconnect.Go.SetActive(connected);

            HandleMouse(connecting);
            if (Input.GetKeyDown(KeyCode.Escape)) Unfocus();
            if (_focused != null && Input.GetKeyDown(KeyCode.Tab)) Focus(_fields[(Array.IndexOf(_fields, _focused) + 1) % _fields.Length]);
            KeepFocus();
        }

        private static bool Under(Component part, Vector3 mouse) =>
            part.gameObject.activeInHierarchy && RectTransformUtility.RectangleContainsScreenPoint((RectTransform)part.transform, mouse, null);

        /// <summary>A click on a field focuses it; a button acts when pressed and released on it.</summary>
        private static void HandleMouse(bool connecting)
        {
            var mouse = Input.mousePosition;
            foreach (var button in _buttons)
                button.Image.color = connecting ? ButtonDisabled : Under(button.Image, mouse) ? ButtonHover : ButtonColor;
            if (Input.GetMouseButtonDown(0))
            {
                var field = _fields.FirstOrDefault(f => Under(f, mouse));
                if (field != null) Focus(field);
                else Unfocus();
                _pressed = _buttons.FirstOrDefault(b => Under(b.Image, mouse));
            }
            if (Input.GetMouseButtonUp(0))
            {
                var pressed = _pressed;
                _pressed = null;
                if (pressed != null && !connecting && Under(pressed.Image, mouse)) pressed.OnClick();
            }
        }

        private static MPEventSystem EventSystemForKeys() =>
            MPEventSystemManager.FindEventSystem(ReInput.players.GetPlayer(0)) ?? MPEventSystemManager.primaryEventSystem;

        private static void Focus(TMP_InputField field)
        {
            if (_focused != null && _focused != field) _focused.DeactivateInputField();
            _focused = field;
            KeepFocus();
        }

        private static void Unfocus()
        {
            if (_focused == null) return;
            var field = _focused;
            _focused = null;
            field.DeactivateInputField();
            var eventSystem = EventSystemForKeys();
            if (eventSystem && eventSystem.currentSelectedGameObject == field.gameObject) eventSystem.SetSelectedGameObject(null);
        }

        private static void KeepFocus()
        {
            if (_focused == null) return;
            var eventSystem = EventSystemForKeys();
            if (eventSystem && eventSystem.currentSelectedGameObject != _focused.gameObject)
                eventSystem.SetSelectedGameObject(_focused.gameObject);
            if (!_focused.isFocused) _focused.ActivateInputField();
        }

        private static void Connect()
        {
            if (ApConnection.IsConnecting) return;
            var server = _server.text.Trim();
            var slot = _slot.text.Trim();
            if (server.Length == 0 || server.EndsWith(":") || slot.Length == 0)
            {
                SetMessage("<color=#ff7a7a>Fill in the server (host:port) and your slot name.</color>");
                return;
            }
            SetMessage("<color=#ffd34d>Connecting...</color>");
            ApConnection.Connect(server, slot, _password.text);
        }

        private static void Reconnect()
        {
            if (ApConnection.IsConnecting) return;
            var store = ProgressStore.For(ProfileGuard.ActiveProfile);
            if (store.LastServer == null || store.BoundSlot == null) return;
            _server.text = store.LastServer;
            _slot.text = store.BoundSlot;
            SetMessage("<color=#ffd34d>Connecting...</color>");
            ApConnection.Connect(store.LastServer, store.BoundSlot, _password.text);
        }

        private static void SetMessage(string message)
        {
            if (_message != null) _message.text = message;
        }

        // ------------------------------------------------------------------ building

        private static bool Build()
        {
            if (!HGTextMeshProUGUI.defaultLanguageFont) return false;

            _root = new GameObject("ArchipelagoConnect");
            Object.DontDestroyOnLoad(_root);
            var canvas = _root.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 95;
            var scaler = _root.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 1f;

            var panel = Box(_root.transform, "Panel", Background);
            // Bottom right: the top right holds the game's profile button and DLC news, the middle right
            // the Archipelago log.
            panel.anchorMin = panel.anchorMax = panel.pivot = new Vector2(1f, 0f);
            panel.sizeDelta = new Vector2(Width, Height);
            panel.anchoredPosition = new Vector2(-32f, 48f);

            var title = Text(panel, "<color=#c47cff>Archipelago</color>", 22f, 16f, -12f, Width - 32f, 30f);
            title.fontStyle = FontStyles.Bold;
            _status = Text(panel, "", 17f, 16f, -14f, Width - 32f, 30f);
            _status.alignment = TextAlignmentOptions.TopRight;
            _profileLine = Text(panel, "", 14f, 16f, -44f, Width - 32f, 22f);

            _server = Field(panel, "Server", "host:port", -74f, false);
            _slot = Field(panel, "Slot", "your slot name", -116f, false);
            _password = Field(panel, "Password", "(optional)", -158f, true);

            _fields = new[] { _server, _slot, _password };

            _connect = ButtonAt(panel, "Connect", 16f, -206f, 130f, Connect);
            _reconnect = ButtonAt(panel, "Reconnect", 156f, -206f, 130f, Reconnect);
            _disconnect = ButtonAt(panel, "Disconnect", 16f, -206f, 130f, () => ApConnection.Disconnect("disconnected by you"));
            _buttons = new[] { _connect, _reconnect, _disconnect };

            _message = Text(panel, "", 16f, 16f, -254f, Width - 32f, 56f);

            _root.SetActive(false);
            _shown = false;
            return true;
        }

        private static RectTransform Box(Transform parent, string name, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var image = go.GetComponent<Image>();
            image.color = color;
            return (RectTransform)go.transform;
        }

        /// <summary>A text anchored at the panel's top left, x/y its offset from there.</summary>
        private static TextMeshProUGUI Text(Transform parent, string message, float size, float x, float y, float width, float height)
        {
            var go = new GameObject("Text", typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var text = go.AddComponent<HGTextMeshProUGUI>();
            text.fontSize = size;
            text.richText = true;
            text.enableWordWrapping = true;
            text.raycastTarget = false;
            text.color = new Color(0.92f, 0.92f, 0.9f);
            text.text = message;
            Place(text.rectTransform, x, y, width, height);
            return text;
        }

        private static void Place(RectTransform rect, float x, float y, float width, float height)
        {
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0f, 1f);
            rect.anchoredPosition = new Vector2(x, y);
            rect.sizeDelta = new Vector2(width, height);
        }

        private static TMP_InputField Field(RectTransform panel, string label, string hint, float y, bool password)
        {
            var caption = Text(panel, label, 17f, 16f, y - 7f, 96f, 26f);
            caption.color = new Color(0.75f, 0.75f, 0.75f);

            var box = Box(panel, label + " Field", FieldColor);
            Place(box, 116f, y, Width - 132f, 34f);
            box.gameObject.SetActive(false); // TMP_InputField wants its parts before it wakes up

            var area = new GameObject("Text Area", typeof(RectTransform), typeof(RectMask2D));
            area.transform.SetParent(box, false);
            var areaRect = (RectTransform)area.transform;
            areaRect.anchorMin = Vector2.zero;
            areaRect.anchorMax = Vector2.one;
            areaRect.offsetMin = new Vector2(10f, 4f);
            areaRect.offsetMax = new Vector2(-10f, -4f);

            var placeholder = FieldText(areaRect, hint);
            placeholder.color = new Color(0.5f, 0.5f, 0.55f);
            placeholder.fontStyle = FontStyles.Italic;
            var text = FieldText(areaRect, "");

            var field = box.gameObject.AddComponent<TMP_InputField>();
            field.targetGraphic = box.GetComponent<Image>();
            field.textViewport = areaRect;
            field.textComponent = text;
            field.placeholder = placeholder;
            field.fontAsset = text.font;
            field.pointSize = 18f;
            field.lineType = TMP_InputField.LineType.SingleLine;
            field.contentType = password ? TMP_InputField.ContentType.Password : TMP_InputField.ContentType.Standard;
            field.caretColor = Color.white;
            field.customCaretColor = true;
            field.selectionColor = new Color(0.6f, 0.4f, 0.9f, 0.5f);
            field.onFocusSelectAll = false; // focus is renewed while typing; selecting all would eat the text
            field.onSubmit.AddListener(_ =>
            {
                Unfocus();
                Connect();
            });
            box.gameObject.SetActive(true);
            return field;
        }

        private static TextMeshProUGUI FieldText(RectTransform area, string message)
        {
            var go = new GameObject("Text", typeof(RectTransform));
            go.transform.SetParent(area, false);
            var text = go.AddComponent<HGTextMeshProUGUI>();
            text.fontSize = 18f;
            text.enableWordWrapping = false;
            text.richText = false;
            text.color = Color.white;
            text.alignment = TextAlignmentOptions.MidlineLeft;
            text.text = message;
            var rect = text.rectTransform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            return text;
        }

        private static PanelButton ButtonAt(RectTransform panel, string label, float x, float y, float width, Action onClick)
        {
            var box = Box(panel, label + " Button", ButtonColor);
            Place(box, x, y, width, 38f);
            var text = Text(box, label, 18f, 0f, 0f, width, 38f);
            text.alignment = TextAlignmentOptions.Center;
            text.enableWordWrapping = false;
            return new PanelButton { Go = box.gameObject, Image = box.GetComponent<Image>(), OnClick = onClick };
        }
    }
}
