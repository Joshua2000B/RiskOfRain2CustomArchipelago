using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using RoR2;
using RoR2.UI;
using ROR2Challenges.Safety;
using TMPro;
using UnityEngine;
using UnityEngine.AddressableAssets;

namespace ROR2Challenges.UI
{
    /// <summary>
    /// Popups for received and sent items and completed challenges (M12), made from the game's own challenge popup so they look and
    /// animate the same, with the item's icon (its challenge's icon for unlocks). One at a time,
    /// taking turns with real challenge popups; at most four wait, the rest become one "and N more"
    /// popup (the log has them all). In the menus and in runs, not on the game-over screen.
    /// </summary>
    internal static class ApPopups
    {
        private const int MaxWaiting = 4;
        private const string Header = "Archipelago";

        private sealed class Popup
        {
            public string Title;
            public string Description;
            public AssetReferenceT<Sprite> IconReference;
            public Sprite Icon;
            public string Sound;
        }

        private static readonly Queue<Popup> Waiting = new Queue<Popup>();
        private static int _overflow;
        private static GameObject _prefab;
        private static bool _loggedLayout;

        private static readonly FieldInfo InstancesField =
            typeof(AchievementNotificationPanel).GetField("instancesList", BindingFlags.NonPublic | BindingFlags.Static);

        internal static void Install()
        {
            RoR2Application.onFixedUpdate += Tick;
        }

        /// <summary>A received item; payload is the seed's item payload ("unlock:...", "env:...", ...).</summary>
        internal static void ItemReceived(string itemName, string payload, string description, bool progression)
        {
            var (reference, icon) = ItemIcons.For(payload);
            Show(new Popup
            {
                Title = $"Received {itemName}",
                Description = description,
                IconReference = reference,
                Icon = icon,
                Sound = progression ? "Play_UI_achievementUnlock" : "Play_UI_item_pickup"
            });
        }

        /// <summary>One of your checks sent an item to another player (shown with the Archipelago logo).</summary>
        internal static void ItemSent(string itemName, string receiver, string location, bool progression) =>
            Show(new Popup
            {
                Title = $"Sent {itemName}",
                Description = $"to {receiver}" + (string.IsNullOrEmpty(location) ? "" : $" <color=#a0a0a0>({location})</color>"),
                Icon = ItemIcons.Archipelago,
                Sound = progression ? "Play_UI_achievementUnlock" : "Play_UI_item_pickup"
            });

        /// <summary>
        /// A completed challenge, like the popup the game itself would show (the mod keeps the challenge
        /// from the profile's achievement list, so the game doesn't). Its own icon would show the reward
        /// the game would unlock, which the challenge doesn't give here, so it gets the game's logo.
        /// </summary>
        internal static void ChallengeCompleted(AchievementDef achievement) =>
            Message(Language.GetString(achievement.nameToken), Language.GetString(achievement.descriptionToken));

        internal static void Message(string title, string description, Sprite icon = null) =>
            Show(new Popup { Title = title, Description = description, Icon = icon ? icon : ItemIcons.Fallback, Sound = "Play_UI_achievementUnlock" });

        private static void Show(Popup popup)
        {
            if (Waiting.Count >= MaxWaiting) _overflow++;
            else Waiting.Enqueue(popup);
        }

        internal static void Clear()
        {
            Waiting.Clear();
            _overflow = 0;
        }

        private static void Tick()
        {
            if (Waiting.Count == 0 && _overflow == 0) return;
            if (!ProfileGuard.IsActive || GameOverController.instance)
                return;
            var canvas = UserCanvas();
            if (!canvas || InstancesField?.GetValue(null) is List<AchievementNotificationPanel> open && open.Any(p => p && p.transform.parent == canvas.transform))
                return;
            if (!_prefab) _prefab = LegacyResourcesAPI.Load<GameObject>("Prefabs/UI/AchievementNotificationPanel");
            if (!_prefab) return;

            Popup popup;
            if (Waiting.Count > 0) popup = Waiting.Dequeue();
            else
            {
                popup = new Popup
                {
                    Title = $"And {_overflow} more",
                    Description = $"The Archipelago log ({ApLog.KeyName}) has them all.",
                    Icon = ItemIcons.Fallback,
                    Sound = "Play_UI_item_pickup"
                };
                _overflow = 0;
            }
            Display(canvas, popup);
        }

        private static void Display(Canvas canvas, Popup popup)
        {
            var panel = Object.Instantiate(_prefab, canvas.transform).GetComponent<AchievementNotificationPanel>();
            if (!_loggedLayout)
            {
                _loggedLayout = true;
                Log.Debug("Popup texts: " + string.Join(", ", panel.GetComponentsInChildren<TextMeshProUGUI>(true)
                    .Select(t => $"{t.name}=\"{t.text}\"")));
            }
            // The header line ("Challenge Completed!" or similar) is the one text that isn't the name,
            // the description or the reward.
            foreach (var language in panel.GetComponentsInChildren<LanguageTextMeshController>(true))
            {
                var text = language.GetComponent<TextMeshProUGUI>();
                if (text == panel.achievementName || text == panel.achievementDescription || text == panel.rewardAmount) continue;
                language.enabled = false;
                if (text) text.text = Header;
            }
            panel.achievementName.text = popup.Title;
            panel.achievementDescription.text = popup.Description;
            if (panel.rewardArea) panel.rewardArea.SetActive(false);
            // A direct sprite wins over the address, so the fallback only applies when there is no address.
            var hasReference = popup.IconReference != null && popup.IconReference.RuntimeKeyIsValid();
            var icon = popup.Icon ? popup.Icon : hasReference ? null : ItemIcons.Fallback;
            if (panel.asyncIconImage) panel.asyncIconImage.SetAssetOrDirectReference(hasReference ? popup.IconReference : null, icon);
            else if (panel.achievementIconImage && icon) panel.achievementIconImage.sprite = icon;
            if (popup.Sound != null) Util.PlaySound(popup.Sound, RoR2Application.instance.gameObject);
        }

        /// <summary>The canvas the game shows its own challenge popups on.</summary>
        private static Canvas UserCanvas()
        {
            var user = LocalUserManager.GetFirstLocalUser();
            if (user == null) return null;
            if (!Run.instance) return RoR2Application.instance ? RoR2Application.instance.mainCanvas : null;
            var hud = user.cameraRigController ? user.cameraRigController.hud : null;
            return hud ? hud.mainContainerCanvas : null;
        }
    }

    /// <summary>
    /// Icons for the seed's item payloads, and the logos in the plugin's icons folder (Assets/*.png in
    /// the source): archipelago.png for items sent to others, ror2.png for everything without an icon
    /// of its own (the Archipelago logo until it exists).
    /// </summary>
    internal static class ItemIcons
    {
        private static readonly Dictionary<Texture, Sprite> FromTextures = new Dictionary<Texture, Sprite>();
        private static readonly Dictionary<string, Sprite> Logos = new Dictionary<string, Sprite>();

        internal static Sprite Archipelago => Logo("archipelago.png");

        internal static Sprite Fallback
        {
            get
            {
                var game = Logo("ror2.png");
                return game ? game : Archipelago;
            }
        }

        private static Sprite Logo(string file)
        {
            if (Logos.TryGetValue(file, out var sprite)) return sprite;
            var path = System.IO.Path.Combine(System.IO.Path.GetDirectoryName(typeof(ItemIcons).Assembly.Location) ?? "", "icons", file);
            if (System.IO.File.Exists(path))
            {
                var texture = new Texture2D(2, 2);
                if (texture.LoadImage(System.IO.File.ReadAllBytes(path)))
                    sprite = Sprite.Create(texture, new Rect(0f, 0f, texture.width, texture.height), new Vector2(0.5f, 0.5f));
                else Log.Warning($"Could not read the icon {path}.");
            }
            Logos[file] = sprite;
            return sprite;
        }

        /// <summary>The icon itself, loaded if need be: the payload's, else the game's logo.</summary>
        internal static Sprite Load(string payload)
        {
            var (reference, icon) = payload != null ? For(payload) : (null, null);
            if (icon) return icon;
            var loaded = reference != null && reference.RuntimeKeyIsValid() ? Addressables.LoadAssetAsync<Sprite>(reference).WaitForCompletion() : null;
            return loaded ? loaded : Fallback;
        }

        internal static (AssetReferenceT<Sprite> Reference, Sprite Icon) For(string payload)
        {
            try
            {
                if (payload.StartsWith("unlock:"))
                {
                    var achievement = AchievementManager.GetAchievementDefFromUnlockable(payload.Substring("unlock:".Length));
                    if (achievement != null) return (achievement.iconReference, achievement.GetAchievedIcon());
                }
                else if (payload.StartsWith("survivor:"))
                {
                    var name = payload.Substring("survivor:".Length);
                    var survivor = SurvivorCatalog.allSurvivorDefs.FirstOrDefault(s => s && s.cachedName == name);
                    var body = survivor && survivor.bodyPrefab ? survivor.bodyPrefab.GetComponent<CharacterBody>() : null;
                    if (body) return (null, ToSprite(body.portraitIcon));
                }
                else if (payload.StartsWith("defskill:"))
                    return (null, Unlocks.SkillGate.Icon(payload));
                else if (payload.StartsWith("env:"))
                {
                    var scene = SceneCatalog.FindSceneDef(payload.Substring("env:".Length).Split(',')[0]);
                    if (scene) return (null, ToSprite(Preview(scene)));
                }
                else if (payload.StartsWith("interactable:"))
                {
                    // Drones and turrets: the drone whose broken spawn card is one of the kind's. The game
                    // names those cards after the body ("Drone1Body" -> "iscBrokenDrone1"), and its own
                    // droneBrokenSpawnCard link isn't always set.
                    var store = Safety.ProfileGuard.IsActive ? Progress.ProgressStore.For(Safety.ProfileGuard.ActiveProfile) : null;
                    if (store != null && store.InteractableKinds.TryGetValue(payload.Substring("interactable:".Length), out var kind))
                    {
                        var drone = DroneCatalog.allDroneDefs.FirstOrDefault(d => d && kind.SpawnCards.Contains(BrokenSpawnCardName(d)));
                        if (drone) return (drone.GetIconReference(), drone.GetIcon());
                    }
                }
                else if (payload.StartsWith("pool:"))
                {
                    // Item randomization: the item's (or equipment's) own icon.
                    var name = payload.Substring("pool:".Length);
                    var item = ItemCatalog.GetItemDef(ItemCatalog.FindItemIndex(name));
                    if (item) return (item.GetIconReference(), item.GetIcon());
                    var equipment = EquipmentCatalog.GetEquipmentDef(EquipmentCatalog.FindEquipmentIndex(name));
                    if (equipment) return (equipment.GetIconReference(), equipment.GetIcon());
                }
                else if (payload.StartsWith("coins:"))
                {
                    var coin = RoR2Content.MiscPickups.LunarCoin;
                    if (coin) return (coin.GetIconReference(), coin.GetIcon());
                }
            }
            catch (System.Exception e)
            {
                Log.Debug($"No icon for {payload}: {e.Message}");
            }
            return (null, null);
        }

        private static string BrokenSpawnCardName(DroneDef drone) =>
            drone.droneBrokenSpawnCard ? drone.droneBrokenSpawnCard.name
            : drone.bodyPrefab ? "iscBroken" + drone.bodyPrefab.name.Replace("Body", "") : null;

        private static Texture Preview(SceneDef scene)
        {
            if (scene.previewTextureReference != null && scene.previewTextureReference.RuntimeKeyIsValid())
                return Addressables.LoadAssetAsync<Texture>(scene.previewTextureReference).WaitForCompletion();
#pragma warning disable CS0618 // older scenes still set the direct texture
            return scene.previewTexture;
#pragma warning restore CS0618
        }

        private static Sprite ToSprite(Texture texture)
        {
            if (!(texture is Texture2D texture2D)) return null;
            if (FromTextures.TryGetValue(texture, out var sprite) && sprite) return sprite;
            sprite = Sprite.Create(texture2D, new Rect(0f, 0f, texture2D.width, texture2D.height), new Vector2(0.5f, 0.5f));
            FromTextures[texture] = sprite;
            return sprite;
        }
    }
}
