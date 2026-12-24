using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Archipelago.MultiClient.Net;
using Archipelago.MultiClient.Net.Enums;
using Archipelago.MultiClient.Net.Helpers;
using Archipelago.MultiClient.Net.Models;
using Newtonsoft.Json.Linq;
using RoR2;
using RoR2.Stats;
using ROR2Challenges.Challenges;
using ROR2Challenges.Progress;
using ROR2Challenges.Safety;
using ROR2Challenges.Tracking;
using ROR2Challenges.Unlocks;

namespace ROR2Challenges.Connection
{
    /// <summary>
    /// The Archipelago session for the active Archipelago profile: binds the profile to a seed, sends
    /// checks (live and on reconnect), applies received items, and reports the goal.
    /// All public members run on the main thread. Logging in runs in the background (a server that
    /// doesn't answer would otherwise freeze the game); the rest of a connect finishes on the main thread.
    /// </summary>
    internal static class ApConnection
    {
        internal const string GameName = "Risk of Rain 2 Challenges";
        internal static readonly string[] SupportedCatalogPrefixes = { "m4-", "m5-", "m6-", "m7-", "m8-", "m9-", "m10-", "m14-", "m15-" };

        private static ArchipelagoSession _session;
        private static Dictionary<string, long> _locationIds = new Dictionary<string, long>();
        private static Dictionary<long, string> _itemPayloads = new Dictionary<long, string>();
        // Item randomization: Archipelago item id -> the game items/equipment it unlocks (slot data "item_pool").
        private static Dictionary<long, string[]> _itemPool = new Dictionary<long, string[]>();
        private static int _goalSurvivorWins = int.MaxValue;
        private static int _goalFinalBosses;
        private static Dictionary<string, string> _finalBossBodies = new Dictionary<string, string>();
        private static List<List<string>> _explorationTargets = new List<List<string>>();
        private static Dictionary<string, string> _visitLocations = new Dictionary<string, string>();
        private static Dictionary<string, string> _completeLocations = new Dictionary<string, string>();
        private static Dictionary<string, string> _newtLocations = new Dictionary<string, string>();
        private static HashSet<string> _acceptedEndings = new HashSet<string>();
        private static Dictionary<string, string> _killBodies = new Dictionary<string, string>();
        private static bool _goalSent;
        private static bool _connecting;
        private static string _lastReport;
        private static bool _deathLink;

        /// <summary>Allows binding a profile that already has gameplay stats. Dev testing only.</summary>
        internal static Func<bool> AllowNonBlankProfile = () => false;

        internal static bool IsConnected => _session != null && _session.Socket.Connected;

        internal static bool IsConnecting => _connecting;

        /// <summary>Sends a chat message or an Archipelago command (!hint, ...) as this slot. False when not connected.</summary>
        internal static bool Say(string text)
        {
            if (!IsConnected) return false;
            try
            {
                _session.Say(text);
                return true;
            }
            catch (Exception e)
            {
                Log.Warning($"Could not send chat: {e.Message}");
                return false;
            }
        }

        /// <summary>How a connect attempt ended: whether it connected, and the message saying so.</summary>
        internal static event Action<bool, string> ConnectFinished;

        /// <summary>The slot of the current connection, or null.</summary>
        internal static string ConnectedSlot { get; private set; }

        /// <summary>The seed's locations: key ("ach:KillEliteMonster") -> id.</summary>
        internal static IReadOnlyDictionary<string, long> LocationIds => _locationIds;

        internal static bool IsChecked(long id) => IsConnected && _session.Locations.AllLocationsChecked.Contains(id);

        /// <summary>What an item of the seed is ("unlock:...", "pool:...", ...), or null.</summary>
        internal static string Payload(long itemId) => _itemPayloads.TryGetValue(itemId, out var payload) ? payload : null;

        internal static HashSet<long> CheckedLocationIds() =>
            IsConnected ? new HashSet<long>(_session.Locations.AllLocationsChecked) : new HashSet<long>();

        internal static HashSet<long> ReceivedItemIds() =>
            IsConnected ? new HashSet<long>(_session.Items.AllItemsReceived.Select(item => item.ItemId)) : new HashSet<long>();

        /// <summary>
        /// Whether a check can be done on this scene rather than on another variant of its environment:
        /// only Stage Complete, Newt Altar and Newt Shop checks tell variants apart (with split variants, and
        /// the Winnowings always). The rest of a check's logic only knows the environment.
        /// </summary>
        internal static bool OnThisVariant(string key, string scene)
        {
            if (key.StartsWith("code:")) return ArtifactCodes.OnScene(key, scene);
            if (key.StartsWith("shop:")) return Interactables.NewtShop.OnScene(key, scene);
            var places = key.StartsWith("complete:") ? _completeLocations : key.StartsWith("newt:") ? _newtLocations : null;
            return places == null || (scene != null && places.TryGetValue(scene, out var here) && here == key);
        }

        /// <summary>The visit location for arriving at a scene ("visit:...", per variant with split variants), or null.</summary>
        internal static string VisitKey(string scene) =>
            scene != null && _visitLocations.TryGetValue(scene, out var key) && _locationIds.ContainsKey(key) ? key : null;

        /// <summary>A location's name in the multiworld, or null.</summary>
        internal static string LocationName(long id) => IsConnected ? _session.Locations.GetLocationNameFromId(id, GameName) : null;

        internal static string Describe() =>
            IsConnected
                ? $"connected to {ProgressStore.For(ProfileGuard.ActiveProfile).LastServer} as {_session.Players.GetPlayerName(_session.ConnectionInfo.Slot)}" +
                  $" ({_session.Locations.AllLocationsChecked.Count}/{_session.Locations.AllLocations.Count} checks, {_session.Items.AllItemsReceived.Count} items)"
                : "not connected";

        internal static void Install()
        {
            ChallengeInterceptor.ChallengeCompleted += id => SendLocations("ach:" + id);
            CustomChallenges.Completed += key => SendLocations(key);
            ArtifactCodes.Entered += key => SendLocations(key);
            Interactables.NewtShop.Bought += key => SendLocations(key);
            Interactables.InteractableGate.FirstUse += kind =>
            {
                if (!IsConnected || !_locationIds.TryGetValue("use:" + kind, out var id) || _session.Locations.AllLocationsChecked.Contains(id)) return;
                SendLocations("use:" + kind); // the server's message names it in the log
            };
            RunOutcomeTracker.SurvivorWon += (survivor, ending) =>
            {
                if (!IsConnected) return; // Sent on the next connect if the ending counts.
                if (!_acceptedEndings.Contains(ending))
                {
                    Notify.Chat($"The {DisplayNames.Ending(ending)} is not one of this seed's accepted endings, so this win does not count.");
                    return;
                }
                SendLocations("win:" + survivor, "ending:" + ending);
                if (_goalSurvivorWins > 0 && (_goalFinalBosses > 0 || _explorationTargets.Count > 0)) ReportGoalProgress();
                EvaluateGoal();
            };
            VisitTracker.SceneVisitedFirstTime += scene =>
            {
                if (!IsConnected) return; // Sent on the next connect.
                if (_visitLocations.TryGetValue(scene, out var key) && _locationIds.TryGetValue(key, out var id)
                    && !_session.Locations.AllLocationsChecked.Contains(id))
                {
                    SendLocations(key);
                }
                if (_explorationTargets.Any(t => t.Contains(scene))) ReportGoalProgress();
                EvaluateGoal();
            };
            StageCompleteTracker.SceneCompletedFirstTime += scene =>
            {
                if (!IsConnected || !_completeLocations.TryGetValue(scene, out var key) || !_locationIds.TryGetValue(key, out var id)) return;
                if (_session.Locations.AllLocationsChecked.Contains(id)) return; // another variant of the environment
                SendLocations(key);
            };
            Interactables.NewtAltars.UsedFirstTime += scene =>
            {
                if (!IsConnected || !_newtLocations.TryGetValue(scene, out var key) || !_locationIds.TryGetValue(key, out var id)) return;
                if (_session.Locations.AllLocationsChecked.Contains(id)) return; // another variant of the environment
                SendLocations(key);
            };
            KillTracker.BodyKilledFirstTime += body =>
            {
                if (IsConnected && _finalBossBodies.ContainsKey(body))
                {
                    ReportGoalProgress();
                    EvaluateGoal();
                }
                if (!IsConnected || !_killBodies.TryGetValue(body, out var key) || !_locationIds.TryGetValue(key, out var id)) return;
                if (_session.Locations.AllLocationsChecked.Contains(id)) return; // another body of the same monster
                SendLocations(key);
            };
            KillTracker.EliteKilledFirstTime += elite =>
            {
                var key = "elite:" + elite;
                if (!IsConnected || !_locationIds.TryGetValue(key, out var id) || _session.Locations.AllLocationsChecked.Contains(id)) return;
                SendLocations(key);
            };
            ProfileGuard.Deactivated += profile => Disconnect("the Archipelago profile is no longer active");
        }

        internal static void Connect(string server, string slot, string password)
        {
            var profile = ProfileGuard.ActiveProfile;
            if (profile == null)
            {
                Fail($"Cannot connect: sign in to a profile named \"{ProfileGuard.RequiredProfileName}\" first.");
                return;
            }
            if (_connecting)
            {
                Notify.Chat("Already connecting; wait for that to finish.");
                return;
            }
            Disconnect(null);

            Notify.Chat($"Connecting to {server} as {slot}...");
            _connecting = true;
            Task.Run(() =>
            {
                try
                {
                    var session = ArchipelagoSessionFactory.CreateSession(server);
                    var result = session.TryConnectAndLogin(GameName, slot, ItemsHandlingFlags.AllItems, new Version(0, 6, 7),
                        tags: new string[0], password: string.IsNullOrEmpty(password) ? null : password, requestSlotData: true);
                    MainThread.Post(() => FinishConnect(profile, session, result, server, slot));
                }
                catch (Exception e)
                {
                    Log.Error(e);
                    MainThread.Post(() =>
                    {
                        _connecting = false;
                        Fail($"Connection failed: {e.Message}");
                    });
                }
            });
        }

        private static void FinishConnect(UserProfile profile, ArchipelagoSession session, LoginResult result, string server, string slot)
        {
            _connecting = false;
            if (!(result is LoginSuccessful success))
            {
                var failure = (LoginFailure)result;
                Fail("Connection refused: " + string.Join("; ", failure.Errors.Concat(failure.ErrorCodes.Select(c => c.ToString()))));
                TryClose(session);
                return;
            }
            if (ProfileGuard.ActiveProfile != profile)
            {
                Fail("The profile changed while connecting; connect again.");
                TryClose(session);
                return;
            }
            _lastReport = null;
            // The catalog check comes first, so a blank profile isn't bound to a seed this mod can't play.
            if (!CatalogSupported(success.SlotData) || !BindProfile(profile, session, slot, server) || !ReadSlotData(success.SlotData))
            {
                ConnectFinished?.Invoke(false, _lastReport ?? "Could not connect; see the log.");
                TryClose(session);
                return;
            }

            _session = session;
            _goalSent = false;
            ConnectedSlot = slot;
            session.Items.ItemReceived += OnItemReceived;
            ServerMessages.Attach(session);
            session.Locations.CheckedLocationsUpdated += _ => MainThread.Post(EvaluateGoal);
            session.Socket.SocketClosed += reason => MainThread.Post(() => OnSocketClosed(session, reason));

            Notify.Chat($"Connected to Archipelago as <color=#ffd34d>{slot}</color>.");
            ConnectFinished?.Invoke(true, $"Connected as <color=#ffd34d>{slot}</color>.");
            DeathLinkBridge.Attach(session, slot, _deathLink);
            ApplyReceivedItems();
            ResendAllChecks(profile);
            EvaluateGoal();
            AskWhatShopSells(session);
        }

        /// <summary>Asks the server what the Newt Shop's stands sell, and for whom (no hints are made).</summary>
        private static void AskWhatShopSells(ArchipelagoSession session)
        {
            var stands = _locationIds.Where(p => p.Key.StartsWith("shop:")).ToDictionary(p => p.Value, p => p.Key);
            if (stands.Count == 0) return;
            session.Locations.ScoutLocationsAsync(HintCreationPolicy.None, stands.Keys.ToArray()).ContinueWith(task => MainThread.Post(() =>
            {
                if (!ReferenceEquals(session, _session)) return;
                if (task.IsFaulted || task.IsCanceled)
                {
                    Log.Warning($"Newt Shop: the server didn't say what the stands sell: {task.Exception?.GetBaseException().Message ?? "canceled"}");
                    return;
                }
                var me = session.ConnectionInfo.Slot;
                Interactables.NewtShop.SetWares(task.Result.Where(p => stands.ContainsKey(p.Key)).ToDictionary(p => stands[p.Key], p => new Interactables.ShopWare
                {
                    Item = p.Value.ItemDisplayName,
                    Receiver = p.Value.Player.Slot == me ? null : p.Value.Player.Alias ?? p.Value.Player.Name,
                    ItemId = p.Value.ItemId,
                    Progression = p.Value.Flags.HasFlag(ItemFlags.Advancement),
                }));
            }));
        }

        /// <summary>A connect problem: to the log, and remembered for <see cref="ConnectFinished"/>.</summary>
        private static void Report(string message)
        {
            _lastReport = message;
            Notify.Chat(message);
        }

        private static void Fail(string message)
        {
            Report(message);
            ConnectFinished?.Invoke(false, message);
        }

        internal static void Disconnect(string reason)
        {
            if (_session == null) return;
            var session = _session;
            _session = null;
            ConnectedSlot = null;
            session.Items.ItemReceived -= OnItemReceived;
            DeathLinkBridge.Detach();
            TryClose(session);
            if (reason != null) Notify.Chat($"Disconnected from Archipelago: {reason}.");
        }

        private static void TryClose(ArchipelagoSession session)
        {
            try
            {
                if (session.Socket.Connected) session.Socket.DisconnectAsync();
            }
            catch (Exception e)
            {
                Log.Debug($"Error while closing the Archipelago socket: {e.Message}");
            }
        }

        private static void OnSocketClosed(ArchipelagoSession session, string reason)
        {
            if (!ReferenceEquals(session, _session)) return;
            _session = null;
            ConnectedSlot = null;
            DeathLinkBridge.Detach();
            Notify.Chat($"Lost connection to Archipelago ({reason}). Use ap_reconnect to reconnect; progress made meanwhile is sent then.");
        }

        /// <summary>A profile belongs to exactly one seed and slot, and must be blank when it is first bound.</summary>
        private static bool BindProfile(UserProfile profile, ArchipelagoSession session, string slot, string server)
        {
            var store = ProgressStore.For(profile);
            var seed = session.RoomState.Seed;
            if (store.BoundSeed == null)
            {
                var stagesCompleted = profile.statSheet.GetStatValueULong(StatDef.totalStagesCompleted);
                var managedUnlocks = UnlockGate.ManagedUnlocksOn(profile).Count;
                var blank = store.IsEmpty && stagesCompleted == 0 && managedUnlocks == 0;
                if (!blank && !AllowNonBlankProfile())
                {
                    Report($"This profile is not blank ({stagesCompleted} stages completed, {managedUnlocks} unlocks, " +
                                $"{store.CompletedChallenges.Count} challenges). Create a new profile named \"{ProfileGuard.RequiredProfileName}\" for a new seed.");
                    return false;
                }
                store.BoundSeed = seed;
                store.BoundSlot = slot;
                Notify.Chat($"Profile bound to seed {seed}, slot {slot}.");
            }
            else if (store.BoundSeed != seed || store.BoundSlot != slot)
            {
                Report($"This profile belongs to seed {store.BoundSeed}, slot {store.BoundSlot}. " +
                            $"Create a new profile named \"{ProfileGuard.RequiredProfileName}\" for a different seed or slot.");
                return false;
            }
            store.LastServer = server;
            store.Save();
            return true;
        }

        private static string CatalogVersion(Dictionary<string, object> slotData) =>
            slotData != null && slotData.TryGetValue("catalog_version", out var version) ? version?.ToString() : null;

        private static bool CatalogSupported(Dictionary<string, object> slotData)
        {
            var catalog = CatalogVersion(slotData);
            if (catalog != null && SupportedCatalogPrefixes.Any(catalog.StartsWith)) return true;
            Report($"This seed was made with an incompatible apworld (catalog {catalog ?? "missing"}); update the mod or the apworld.");
            return false;
        }

        private static bool ReadSlotData(Dictionary<string, object> slotData)
        {
            try
            {
                var catalog = CatalogVersion(slotData);
                _goalSurvivorWins = Convert.ToInt32(slotData["goal_survivor_wins"]);
                // Goal parts and visit checks arrived in M5; older seeds have only survivor wins.
                _goalFinalBosses = slotData.TryGetValue("goal_final_bosses", out var bosses) ? Convert.ToInt32(bosses) : 0;
                _finalBossBodies = slotData.TryGetValue("final_boss_bodies", out var bossBodies)
                    ? ((JObject)bossBodies).Properties().ToDictionary(p => p.Name, p => p.Value.Value<string>())
                    : new Dictionary<string, string>();
                _explorationTargets = slotData.TryGetValue("goal_exploration", out var targets)
                    ? ((JArray)targets).Select(t => ((JArray)t).Values<string>().ToList()).ToList()
                    : new List<List<string>>();
                // Stage-tier shuffle (M7); empty or missing when off.
                Stages.StageTierGate.Configure(slotData.TryGetValue("stage_tiers", out var tiers)
                    ? ((JObject)tiers).Properties().ToDictionary(p => p.Name, p => p.Value.Value<int>())
                    : new Dictionary<string, int>(),
                    slotData.TryGetValue("floating_stages", out var floating) ? ((JArray)floating).Values<string>() : null);
                // Next-stage choice (M8).
                Stages.NextStageChoice.Configure(slotData.TryGetValue("next_stage_choice", out var choiceMode) ? choiceMode?.ToString() : "default",
                    slotData.TryGetValue("environment_scenes", out var envScenes)
                        ? ((JObject)envScenes).Properties().ToDictionary(p => p.Name, p => p.Value.Value<string>())
                        : new Dictionary<string, string>());
                // Monster shuffle (M15); empty or missing when off.
                Stages.MonsterShuffle.Configure(slotData.TryGetValue("monster_shuffle", out var monsters) && monsters is JObject monsterData
                    ? monsterData.ToObject<Stages.MonsterShuffleSpec>() : new Stages.MonsterShuffleSpec());
                // Interactable shuffle (M6); empty or missing when off.
                Interactables.InteractableGate.Configure(slotData.TryGetValue("interactables", out var kinds)
                    ? ((JObject)kinds).Properties().ToDictionary(p => p.Name, p => p.Value.ToObject<Interactables.InteractableKind>())
                    : new Dictionary<string, Interactables.InteractableKind>());
                _visitLocations = slotData.TryGetValue("visit_locations", out var visits)
                    ? ((JObject)visits).Properties().ToDictionary(p => p.Name, p => p.Value.Value<string>())
                    : new Dictionary<string, string>();
                // Stage Complete checks (M14); empty or missing when off.
                _completeLocations = slotData.TryGetValue("complete_locations", out var completes)
                    ? ((JObject)completes).Properties().ToDictionary(p => p.Name, p => p.Value.Value<string>())
                    : new Dictionary<string, string>();
                // A Newt Altar check in each environment (M15); empty or missing when off.
                _newtLocations = slotData.TryGetValue("newt_altar_locations", out var altars)
                    ? ((JObject)altars).Properties().ToDictionary(p => p.Name, p => p.Value.Value<string>())
                    : new Dictionary<string, string>();
                Interactables.NewtAltars.Configure(_newtLocations.Count > 0);
                // Artifact code checks (M15); empty or missing when off.
                ArtifactCodes.Configure(slotData.TryGetValue("artifact_codes", out var codes)
                        ? ((JObject)codes).Properties().ToDictionary(p => p.Name, p => new ArtifactCodeSpec
                        {
                            Code = p.Value["code"].Value<string>(),
                            Scenes = ((JArray)p.Value["scenes"]).Values<string>().ToList(),
                            Halves = p.Value["halves"].Value<bool>(),
                        })
                        : new Dictionary<string, ArtifactCodeSpec>(),
                    slotData.TryGetValue("code_generators", out var generators) ? ((JArray)generators).Values<string>().ToList() : new List<string>());
                // Newt Shop checks (M15); empty or missing when off.
                Interactables.NewtShop.Configure(slotData.TryGetValue("newt_shop", out var shop) && shop is JObject shopData
                        ? shopData.ToObject<Dictionary<string, Interactables.ShopStand>>() : new Dictionary<string, Interactables.ShopStand>(),
                    slotData.TryGetValue("key_items", out var keyItems) ? ((JArray)keyItems).Values<string>().ToList() : new List<string>());
                _acceptedEndings = new HashSet<string>(((JArray)slotData["accepted_endings"]).Values<string>());
                _killBodies = ((JObject)slotData["kill_bodies"]).Properties().ToDictionary(p => p.Name, p => p.Value.Value<string>());
                // Elite kills; missing in older seeds.
                KillTracker.ConfigureElites(slotData.TryGetValue("elites", out var elites)
                    ? ((JObject)elites).Properties().ToDictionary(p => p.Name, p => ((JArray)p.Value).Values<string>().ToList())
                    : new Dictionary<string, List<string>>());
                ChallengeInterceptor.AwardLunarCoins = Convert.ToBoolean(slotData["challenge_lunar_coins"]);
                // DeathLink (M12); missing in older seeds.
                _deathLink = slotData.TryGetValue("death_link", out var deathLink) && Convert.ToBoolean(deathLink);
                Stages.EnvironmentGate.Configure(((JArray)slotData["gated_scenes"]).Values<string>());
                ExpansionCheck.Configure(((JArray)slotData["enabled_expansions"]).Values<string>());
                SurvivorGate.Configure(((JArray)slotData["gated_survivors"]).Values<string>());
                // Difficulty options (M10c); missing in older seeds.
                var difficulty = slotData.TryGetValue("difficulty", out var difficultyData) ? difficultyData as JObject : null;
                Stages.DifficultyGate.Configure(difficulty?["default"]?.Value<string>(), difficulty?["eclipse"]?.Value<bool>() ?? false,
                    difficulty?["forced"]?.Type == JTokenType.String ? difficulty["forced"].Value<string>() : null);
                // Music randomization (M10a); empty or missing when off.
                var music = slotData.TryGetValue("music", out var musicData) ? musicData as JObject : null;
                Music.MusicShuffle.Configure(music?["mode"]?.Value<string>() ?? "off",
                    music?["slots"]?.ToObject<List<Music.MusicSlot>>(),
                    music?["pools"]?.ToObject<Dictionary<string, List<string>>>());
                // Default skill lock/shuffle (M9); empty or missing when off.
                SkillGate.Configure(slotData.TryGetValue("default_skills", out var skills)
                    ? ((JObject)skills).Properties().ToDictionary(p => p.Name, p => ((JArray)p.Value)
                        .Select(v => new SkillVariantRef { Family = v[0].Value<string>(), Index = v[1].Value<int>() }).ToList())
                    : new Dictionary<string, List<SkillVariantRef>>(),
                    slotData.TryGetValue("default_skill_starts", out var starts)
                        ? ((JObject)starts).Properties().ToDictionary(p => p.Name, p => p.Value.Value<int>())
                        : new Dictionary<string, int>());
                CustomChallenges.Configure(((JObject)slotData["custom_challenges"]).Properties()
                    .ToDictionary(p => p.Name, p => p.Value.ToObject<CustomChallengeSpec>()));
                _locationIds = ((JObject)slotData["locations"]).Properties().ToDictionary(p => p.Name, p => p.Value.Value<long>());
                _itemPayloads = ((JObject)slotData["items"]).Properties().ToDictionary(p => long.Parse(p.Name), p => p.Value.Value<string>());
                _itemPool = slotData.TryGetValue("item_pool", out var itemPool) && itemPool is JObject poolData
                    ? poolData.Properties().ToDictionary(p => long.Parse(p.Name), p => p.Value.Values<string>().ToArray())
                    : new Dictionary<long, string[]>();
                ItemPoolGate.Configure(_itemPool.Values.SelectMany(m => m));
                UI.TrackerPanel.Configure(slotData.TryGetValue("tracker", out var tracker) && tracker is JObject trackerData
                        ? Tracker.TrackerLogic.Parse(trackerData) : null,
                    slotData.TryGetValue("environment_scenes", out var trackerScenes)
                        ? ((JObject)trackerScenes).Properties().ToDictionary(p => p.Name, p => p.Value.Value<string>())
                        : new Dictionary<string, string>());
                Log.Info($"Slot data: catalog {catalog}, goal {_goalSurvivorWins} survivor win(s), {_locationIds.Count} locations, {_itemPayloads.Count} item types.");
                return true;
            }
            catch (Exception e)
            {
                Report("Could not read the seed's slot data; see the log.");
                Log.Error(e);
                return false;
            }
        }

        private static void SendLocations(params string[] keys)
        {
            if (!IsConnected) return; // Stored in the progress file; sent on the next connect.
            var ids = keys.Where(_locationIds.ContainsKey).Select(k => _locationIds[k]).ToArray();
            if (ids.Length == 0) return;
            _session.Locations.CompleteLocationChecks(ids);
            Log.Info($"Sent location(s): {string.Join(", ", keys.Where(_locationIds.ContainsKey))}");
        }

        /// <summary>Everything completed so far, including progress made while disconnected.</summary>
        private static void ResendAllChecks(UserProfile profile)
        {
            var store = ProgressStore.For(profile);
            var keys = store.CompletedChallenges.Select(id => "ach:" + id)
                .Concat(store.CompletedCustom)
                .Concat(store.KilledBodies.Where(_killBodies.ContainsKey).Select(body => _killBodies[body]))
                .Concat(store.KilledElites.Select(elite => "elite:" + elite))
                .Concat(store.VisitedScenes.Where(_visitLocations.ContainsKey).Select(scene => _visitLocations[scene]))
                .Concat(store.CompletedScenes.Where(_completeLocations.ContainsKey).Select(scene => _completeLocations[scene]))
                .Concat(store.UsedInteractables.Select(kind => "use:" + kind))
                .Concat(store.UsedNewtAltars.Where(_newtLocations.ContainsKey).Select(scene => _newtLocations[scene]))
                .Concat(store.EnteredCodes)
                .Concat(store.BoughtStands)
                .Concat(store.SurvivorWins.Where(win => _acceptedEndings.Contains(win.Ending))
                    .SelectMany(win => new[] { "win:" + win.Survivor, "ending:" + win.Ending }))
                .Distinct()
                .ToArray();
            SendLocations(keys);

            // Server knows of checks this profile lacks (lost sidecar file): record them so trackers stay off.
            var checkedIds = new HashSet<long>(_session.Locations.AllLocationsChecked);
            var restored = 0;
            foreach (var pair in _locationIds.Where(p => p.Key.StartsWith("ach:") && checkedIds.Contains(p.Value)))
            {
                if (store.CompletedChallenges.Add(pair.Key.Substring(4))) restored++;
            }
            foreach (var pair in _locationIds.Where(p => (p.Key.StartsWith("custom:") || p.Key.StartsWith("skillch:")) && checkedIds.Contains(p.Value)))
            {
                if (store.CompletedCustom.Add(pair.Key)) restored++;
            }
            if (restored > 0)
            {
                store.Save();
                Log.Info($"Restored {restored} challenge completion(s) from the server.");
            }
        }

        private static void OnItemReceived(IReceivedItemsHelper helper)
        {
            helper.DequeueItem();
            MainThread.Post(ApplyReceivedItems);
        }

        /// <summary>
        /// Replays the full received list. Unlocks are idempotent; non-repeatable items (lunar coins) are
        /// applied only past the stored index.
        /// </summary>
        private static void ApplyReceivedItems()
        {
            if (_session == null || ProfileGuard.ActiveProfile == null) return;
            var store = ProgressStore.For(ProfileGuard.ActiveProfile);
            var items = _session.Items.AllItemsReceived;
            var gifts = new Dictionary<string, int>(StringComparer.Ordinal);
            var poolUnlocks = new HashSet<string>(StringComparer.Ordinal);
            for (var index = 0; index < items.Count; index++)
            {
                var item = items[index];
                var isNew = index >= store.ItemsApplied;
                if (!_itemPayloads.TryGetValue(item.ItemId, out var payload))
                {
                    if (isNew) Log.Warning($"Received unknown item id {item.ItemId}.");
                    continue;
                }

                // Item randomization: the game items this unlocks (an "unlock:" item also grants its unlockable below).
                if (_itemPool.TryGetValue(item.ItemId, out var members))
                {
                    var fresh = members.Any(m => !store.UnlockedItems.Contains(m) && !poolUnlocks.Contains(m));
                    poolUnlocks.UnionWith(members);
                    if (fresh && payload.StartsWith("pool:")) Announce(item, payload);
                }

                if (payload.StartsWith("unlock:"))
                {
                    var unlockable = payload.Substring("unlock:".Length);
                    var had = ProfileGuard.ActiveProfile.HasUnlockable(unlockable);
                    if (!UnlockGate.Grant(unlockable, announce: false))
                        Log.Warning($"Could not grant unlockable {unlockable}.");
                    else if (!had)
                        Announce(item, payload);
                }
                else if (payload.StartsWith("interactable:"))
                {
                    if (Interactables.InteractableGate.Unlock(payload.Substring("interactable:".Length)))
                        Announce(item, payload);
                }
                else if (payload.StartsWith("survivor:"))
                {
                    if (SurvivorGate.Unlock(payload.Substring("survivor:".Length)))
                        Announce(item, payload);
                }
                else if (payload.StartsWith("defskill:"))
                {
                    if (SkillGate.Unlock(payload))
                        Announce(item, payload);
                }
                else if (payload.StartsWith("env:"))
                {
                    if (Stages.EnvironmentGate.Unlock(payload.Substring("env:".Length).Split(',')))
                        Announce(item, payload);
                }
                else if (payload.StartsWith("trap:") && isNew)
                {
                    Traps.TrapGate.Receive(payload.Substring("trap:".Length), item.ItemDisplayName, item.Player?.Name);
                }
                else if (payload.StartsWith("gift:"))
                {
                    // Every gift so far is in each run's starting gifts; a new one also arrives now.
                    var gift = payload.Substring("gift:".Length);
                    gifts[gift] = gifts.TryGetValue(gift, out var count) ? count + 1 : 1;
                    if (!isNew) continue;
                    Gifts.GiftGate.Receive(gift, item.ItemDisplayName, item.Player?.Name);
                    Announce(item, payload);
                }
                else if (payload.StartsWith("coins:") && isNew)
                {
                    var amount = uint.Parse(payload.Substring("coins:".Length));
                    AwardLunarCoins(amount);
                    Announce(item, payload);
                }
            }
            Gifts.GiftGate.SetTotals(gifts);
            if (UI.TrackerPanel.Logic != null)
                Gifts.GiftGate.SetDrones(UI.TrackerPanel.Logic.ReachableDrones(new HashSet<long>(items.Select(item => item.ItemId))));
            ItemPoolGate.Unlock(poolUnlocks);
            if (store.ItemsApplied != items.Count)
            {
                store.ItemsApplied = items.Count;
                store.Save();
            }
        }

        /// <summary>A popup for a newly received item (the server's message puts it in the log).</summary>
        private static void Announce(ItemInfo item, string payload)
        {
            var where = item.LocationId < 0 ? "" : $" <color=#a0a0a0>({item.LocationDisplayName})</color>";
            var description = item.Player == null || item.Player.Slot == 0 ? "Starting inventory"
                : item.Player.Slot == _session.ConnectionInfo.Slot ? "You found it" + where
                : $"from {item.Player.Name}{where}";
            UI.ApPopups.ItemReceived(item.ItemDisplayName, payload, description, item.Flags.HasFlag(ItemFlags.Advancement));
        }

        private static void AwardLunarCoins(uint amount)
        {
            var networkUser = LocalUserManager.GetFirstLocalUser()?.currentNetworkUser;
            if (networkUser)
                networkUser.CallCmdAwardLunarCoins(amount);
            else
            {
                ProfileGuard.ActiveProfile.coins += amount;
                ProfileGuard.ActiveProfile.RequestEventualSave();
            }
        }

        /// <summary>Progress on each enabled goal part, e.g. "survivor wins 1/3", or null when not connected.</summary>
        internal static List<(string Part, int Done, int Needed)> GoalProgress()
        {
            if (!IsConnected || ProfileGuard.ActiveProfile == null) return null;
            var store = ProgressStore.For(ProfileGuard.ActiveProfile);
            var parts = new List<(string, int, int)>();
            if (_goalSurvivorWins > 0)
            {
                var checkedIds = new HashSet<long>(_session.Locations.AllLocationsChecked);
                parts.Add(("survivor wins", _locationIds.Count(p => p.Key.StartsWith("win:") && checkedIds.Contains(p.Value)), _goalSurvivorWins));
            }
            if (_goalFinalBosses > 0)
            {
                var bosses = store.KilledBodies.Where(_finalBossBodies.ContainsKey).Select(b => _finalBossBodies[b]).Distinct().Count();
                parts.Add(("final bosses", bosses, _goalFinalBosses));
            }
            if (_explorationTargets.Count > 0)
                parts.Add(("environments visited", _explorationTargets.Count(t => t.Any(store.VisitedScenes.Contains)), _explorationTargets.Count));
            return parts;
        }

        internal static string DescribeGoal()
        {
            var parts = GoalProgress();
            if (parts == null) return "not connected";
            return string.Join(", ", parts.Select(p => $"{p.Part} {Math.Min(p.Done, p.Needed)}/{p.Needed}")) + (_goalSent ? "; goal complete" : "");
        }

        /// <summary>Unvisited exploration targets, for ap_status.</summary>
        internal static IEnumerable<string> UnvisitedTargets()
        {
            if (ProfileGuard.ActiveProfile == null) return Enumerable.Empty<string>();
            var store = ProgressStore.For(ProfileGuard.ActiveProfile);
            return _explorationTargets.Where(t => !t.Any(store.VisitedScenes.Contains)).Select(t => string.Join("/", t));
        }

        private static void ReportGoalProgress()
        {
            if (!_goalSent && GoalProgress() != null) Notify.Chat($"Goal progress: {DescribeGoal()}");
        }

        private static void EvaluateGoal()
        {
            if (!IsConnected || _goalSent) return;
            var parts = GoalProgress();
            if (parts == null || parts.Count == 0 || parts.Any(p => p.Done < p.Needed)) return;
            var progress = DescribeGoal();
            _session.SetGoalAchieved();
            _goalSent = true;
            Notify.Chat($"<color=#7cff9a>Goal complete!</color> ({progress})");
        }
    }
}
