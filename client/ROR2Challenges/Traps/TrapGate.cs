using System;
using System.Collections.Generic;
using System.Linq;
using RoR2;
using RoR2.Artifacts;
using ROR2Challenges.Progress;
using ROR2Challenges.Safety;
using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.Networking;

namespace ROR2Challenges.Traps
{
    /// <summary>A received trap waiting to fire (kept in the progress file).</summary>
    internal sealed class PendingTrap
    {
        public string Id;
        public string Name;
        public string From;
    }

    /// <summary>
    /// Traps (M10b, item payloads "trap:&lt;id&gt;"). A received trap is queued; it fires 3 seconds after it
    /// is armed (silently: the sender can warn you, the game doesn't), once you are 10 seconds into a stage of a run that isn't the Bazaar or the
    /// Computational Exchange. A trap that can't act on this stage (Mountain Trap after the
    /// teleporter started, for example) waits for the next one. Effects "for this stage" end when the
    /// stage does. Server side, on the Archipelago profile only; in single player that is us.
    /// </summary>
    internal static class TrapGate
    {
        private const float StageGrace = 10f;
        private const float Warning = 3f;
        private static readonly string[] QuietScenes = { "bazaar", "computationalexchange" };

        private static readonly System.Random Rng = new System.Random();
        private static float _stageStart = float.PositiveInfinity;
        private static PendingTrap _armed;
        private static float _fireAt;
        private static Stage _deferredOn;
        private static readonly HashSet<string> Deferred = new HashSet<string>();

        // Effects to undo when the stage ends.
        private static readonly List<ArtifactDef> StageArtifacts = new List<ArtifactDef>();
        private static readonly List<ItemDef> StageItems = new List<ItemDef>();

        internal static void Install()
        {
            Stage.onStageStartGlobal += _ =>
            {
                _stageStart = Time.time;
                Deferred.Clear();
            };
            SceneExitController.onBeginExit += _ => EndStageEffects();
            SpawnCard.onSpawnedServerGlobal += OnSpawned;
            Run.onRunDestroyGlobal += _ =>
            {
                _monsterItems = null; // its object goes with the run
                _lemurianUntil = 0f;
                StageArtifacts.Clear();
                StageItems.Clear();
                _armed = null;
            };
            RoR2Application.onUpdate += Update;
        }

        private static ProgressStore Store => ProfileGuard.IsActive ? ProgressStore.For(ProfileGuard.ActiveProfile) : null;

        /// <summary>Queues a newly received trap.</summary>
        internal static void Receive(string id, string name, string from)
        {
            var store = Store;
            if (store == null) return;
            store.PendingTraps.Add(new PendingTrap { Id = id, Name = name, From = from });
            store.Save();
            // No announcement: the sender can warn you, the game doesn't.
            Log.Info($"Trap received: {name}{(from != null ? $" from {from}" : "")} (queued).");
        }

        private static CharacterBody LocalBody => LocalUserManager.GetFirstLocalUser()?.cachedBody;

        private static bool CanFireHere()
        {
            var scene = SceneCatalog.mostRecentSceneDef;
            return Run.instance && NetworkServer.active && scene && !QuietScenes.Contains(scene.cachedName)
                   && LocalBody && LocalBody.healthComponent.alive && !LocalBody.currentVehicle; // not in the drop pod
        }

        private static void Update()
        {
            if (_lemurianUntil > 0f && Time.time >= _lemurianUntil) EndLemurian();
            var store = Store;
            if (store == null || store.PendingTraps.Count == 0 || !CanFireHere() || Time.time - _stageStart < StageGrace) return;
            if (_deferredOn != Stage.instance)
            {
                _deferredOn = Stage.instance;
                Deferred.Clear();
            }

            if (_armed == null)
            {
                _armed = store.PendingTraps.FirstOrDefault(t => !Deferred.Contains(t.Id) && Applicable(t.Id));
                if (_armed == null)
                {
                    foreach (var trap in store.PendingTraps) Deferred.Add(trap.Id);
                    return;
                }
                _fireAt = Time.time + Warning;
                Log.Info($"Trap armed: {_armed.Name} springs in {Warning:0} seconds.");
                return;
            }
            if (Time.time < _fireAt) return;

            var armed = _armed;
            _armed = null;
            store.PendingTraps.Remove(armed);
            store.Save();
            try
            {
                if (!Fire(armed.Id))
                {
                    // It stopped making sense during the warning (the teleporter was started): try next stage.
                    store.PendingTraps.Add(armed);
                    store.Save();
                    Deferred.Add(armed.Id);
                    Log.Info($"Trap {armed.Name} can't spring here; it will try again next stage.");
                }
            }
            catch (Exception e)
            {
                Log.Error($"Trap {armed.Id} failed: {e}");
            }
        }

        /// <summary>Whether a trap can act on this stage.</summary>
        private static bool Applicable(string id)
        {
            switch (id)
            {
                case "mountain":
                    var teleporter = TeleporterInteraction.instance;
                    return teleporter && teleporter.isIdle;
                case "combat":
                    return SceneDirector() != null;
                case "artifact":
                    return ArtifactChoices().Any();
                case "umbra":
                case "lemurian":
                    return AsSurvivor(LocalBody);
                default:
                    return true;
            }
        }

        private static bool Fire(string id)
        {
            var body = LocalBody;
            switch (id)
            {
                case "mountain":
                {
                    var teleporter = TeleporterInteraction.instance;
                    if (!teleporter || !teleporter.isIdle) return false;
                    teleporter.AddShrineStack();
                    Notify.Chat("Mountain Trap: the teleporter's boss will be tougher.");
                    return true;
                }
                case "combat":
                    return CombatWave();
                case "pest_control":
                    return PestControl(body);
                case "artifact":
                {
                    var choices = ArtifactChoices().ToList();
                    if (choices.Count == 0) return false;
                    var artifact = choices[Rng.Next(choices.Count)];
                    RunArtifactManager.instance.SetArtifactEnabledServer(artifact, true);
                    StageArtifacts.Add(artifact);
                    Notify.Chat($"Artifact Trap: <color=#c27eff>{Language.GetString(artifact.nameToken)}</color> is on for this stage.");
                    return true;
                }
                case "order":
                    body.inventory.ShrineRestackInventory(new Xoroshiro128Plus((ulong)Rng.Next() << 32 | (uint)Rng.Next()));
                    Notify.Chat("Order Trap: your items have been sequenced.");
                    return true;
                case "time_warp":
                    Run.instance.SetRunStopwatch(Run.instance.GetRunStopwatch() + 180f);
                    Notify.Chat("Time Warp: the difficulty jumped 3 minutes ahead.");
                    return true;
                case "heresy":
                {
                    // Only slots you can use: a slot the default skill lock disabled would keep its
                    // disabled skill anyway (that override wins), so the trap would do nothing there.
                    var locator = body.skillLocator;
                    var heresies = new[]
                    {
                        (locator ? locator.primary : null, RoR2Content.Items.LunarPrimaryReplacement),
                        (locator ? locator.secondary : null, RoR2Content.Items.LunarSecondaryReplacement),
                        (locator ? locator.utility : null, RoR2Content.Items.LunarUtilityReplacement),
                        (locator ? locator.special : null, RoR2Content.Items.LunarSpecialReplacement),
                    }.Where(pair => pair.Item1 && !Unlocks.SkillGate.IsDisabled(pair.Item1)).Select(pair => pair.Item2).ToArray();
                    if (heresies.Length == 0) return false;
                    var heresy = heresies[Rng.Next(heresies.Length)];
                    body.inventory.GiveItemPermanent(heresy);
                    StageItems.Add(heresy);
                    Notify.Chat($"Heresy Trap: <color=#5ac8ff>{Language.GetString(heresy.nameToken)}</color> for this stage.");
                    return true;
                }
                case "hex":
                {
                    var hexes = ItemCatalog.allItemDefs.Where(d => d && d.tier == ItemTier.Hex && !d.hidden
                        && (!d.requiredExpansion || Run.instance.IsExpansionEnabled(d.requiredExpansion))).ToList();
                    if (hexes.Count == 0) return false;
                    var given = new List<string>();
                    for (var i = 0; i < 3; i++)
                    {
                        var hex = hexes[Rng.Next(hexes.Count)];
                        body.inventory.GiveItemPermanent(hex);
                        given.Add(Language.GetString(hex.nameToken));
                    }
                    Notify.Chat($"Hex Trap: {string.Join(", ", given)}.");
                    return true;
                }
                case "invalidation":
                    body.AddTimedBuff(DLC3Content.Buffs.InventoryDisable, 10f);
                    Notify.Chat("Invalidation Trap: your items are disabled for 10 seconds.");
                    return true;
                case "umbra":
                    return Umbra(body);
                case "evolution":
                    return Evolution();
                case "lemurian":
                    return BeginLemurian(body);
                default:
                    Log.Warning($"Unknown trap {id}.");
                    return true;
            }
        }

        // ------------------------------------------------------------------ fights

        private static CombatDirector SceneDirector() =>
            CombatDirector.instancesList.FirstOrDefault(d => d && d.isActiveAndEnabled && d.GetComponent<SceneDirector>());

        private static float _shrineCredit = -1;

        /// <summary>A Shrine of Combat's wave from the stage's own combat director, which spawns around the players.</summary>
        private static bool CombatWave()
        {
            var director = SceneDirector();
            if (director == null) return false;
            if (_shrineCredit < 0)
            {
                var card = Addressables.LoadAssetAsync<InteractableSpawnCard>("RoR2/Base/ShrineCombat/iscShrineCombat.asset").WaitForCompletion();
                var shrine = card && card.prefab ? card.prefab.GetComponent<ShrineCombatBehavior>() : null;
                _shrineCredit = shrine ? shrine.baseMonsterCredit : 100f;
            }
            var credit = _shrineCredit * Stage.instance.entryDifficultyCoefficient;
            var monster = director.SelectMonsterCardForCombatShrine(credit);
            if (monster == null) return false;
            director.StartManualMonsterWave(credit, monster);
            var body = monster.GetSpawnCard().prefab.GetComponent<CharacterMaster>()?.bodyPrefab?.GetComponent<CharacterBody>();
            Notify.Chat($"Combat Trap: {(body ? Language.GetString(body.baseNameToken) : "monsters")} incoming!");
            return true;
        }

        private static CharacterSpawnCard _pestCard;

        private static bool PestControl(CharacterBody body)
        {
            if (!_pestCard)
            {
                var key = Dev.GameDataDump.AddressableKeys<CharacterSpawnCard>(k => k.EndsWith("/cscFlyingVermin.asset")).FirstOrDefault();
                if (key != null) _pestCard = Addressables.LoadAssetAsync<CharacterSpawnCard>(key).WaitForCompletion();
                if (!_pestCard)
                {
                    Log.Warning("Pest Control: no Blind Pest spawn card.");
                    return true;
                }
            }
            var rng = new Xoroshiro128Plus((ulong)Rng.Next());
            var spawned = 0;
            // Some placements fail (no free spot); retry until 8 are out, up to 16 tries.
            for (var attempt = 0; attempt < 16 && spawned < 8; attempt++)
            {
                var request = new DirectorSpawnRequest(_pestCard, new DirectorPlacementRule
                {
                    placementMode = DirectorPlacementRule.PlacementMode.Approximate,
                    spawnOnTarget = body.coreTransform,
                    minDistance = 8f,
                    maxDistance = 25f,
                }, rng)
                {
                    teamIndexOverride = TeamIndex.Monster,
                    ignoreTeamMemberLimit = true,
                };
                if (DirectorCore.instance && DirectorCore.instance.TrySpawnObject(request)) spawned++;
            }
            if (spawned == 0) return false;
            Notify.Chat($"Pest Control: {spawned} Blind Pest{(spawned == 1 ? "" : "s")} incoming!");
            return true;
        }

        /// <summary>Whether you are a survivor right now, not a Lemurian, a remote-controlled drone or the like.</summary>
        private static bool AsSurvivor(CharacterBody body) =>
            body && SurvivorCatalog.GetSurvivorIndexFromBodyIndex(body.bodyIndex) != SurvivorIndex.None
                 && body.CheckHandlingConfig(BodyHandlingOption.BodyPreventsGameOver, defaultOption: true);

        /// <summary>One invasion of the Artifact of Vengeance: a dark copy of you, which drops an item when it dies.</summary>
        private static bool Umbra(CharacterBody body)
        {
            if (!AsSurvivor(body)) return false;
            var spawned = false;
            void Watch(SpawnCard.SpawnResult result) => spawned |= result.success && result.spawnRequest.spawnCard is DoppelgangerSpawnCard;
            SpawnCard.onSpawnedServerGlobal += Watch;
            try
            {
                DoppelgangerInvasionManager.PerformInvasion(new Xoroshiro128Plus((ulong)Rng.Next() << 32 | (uint)Rng.Next()));
            }
            finally
            {
                SpawnCard.onSpawnedServerGlobal -= Watch;
            }
            if (!spawned) return false; // no free spot for it
            Notify.Chat("Umbra Trap: a dark copy of you is hunting you.");
            return true;
        }

        // ------------------------------------------------------------------ evolution

        // Items every monster gets for the rest of the run. An inventory of the kind the Artifact of Evolution
        // uses, so the enemy items list next to the scoreboard shows them; the artifact keeps its own.
        private static Inventory _monsterItems;

        private static bool Evolution()
        {
            // The artifact's own tables, in its mix: two common, two uncommon, one legendary.
            var tier = new[] { 1, 1, 2, 2, 3 }[Rng.Next(5)];
            var table = LegacyResourcesAPI.Load<PickupDropTable>($"DropTables/dtMonsterTeamTier{tier}Item");
            var pickup = table ? table.GeneratePickup(new Xoroshiro128Plus((ulong)Rng.Next() << 32 | (uint)Rng.Next())) : UniquePickup.none;
            var item = pickup.isValid ? ItemCatalog.GetItemDef(PickupCatalog.GetPickupDef(pickup.pickupIndex)?.itemIndex ?? ItemIndex.None) : null;
            if (!item) return false;
            if (!_monsterItems)
            {
                var prefab = LegacyResourcesAPI.Load<GameObject>("Prefabs/NetworkedObjects/MonsterTeamGainsItemsArtifactInventory");
                if (!prefab) return false;
                _monsterItems = UnityEngine.Object.Instantiate(prefab, Run.instance.transform).GetComponent<Inventory>();
                _monsterItems.GetComponent<TeamFilter>().teamIndex = TeamIndex.Monster;
                NetworkServer.Spawn(_monsterItems.gameObject);
            }
            _monsterItems.GiveItemPermanent(item);
            foreach (var master in CharacterMaster.readOnlyInstancesList.Where(m => m && m.teamIndex == TeamIndex.Monster && m.inventory).ToList())
                master.inventory.GiveItemPermanent(item);
            Notify.Chat($"Evolution Trap: monsters carry <color=#{ColorUtility.ToHtmlStringRGB(ItemColor(item))}>{Language.GetString(item.nameToken)}</color> for the rest of this run.");
            return true;
        }

        private static Color ItemColor(ItemDef item)
        {
            var tier = ItemTierCatalog.GetItemTierDef(item.tier);
            return tier ? ColorCatalog.GetColor(tier.colorIndex) : new Color32(255, 255, 255, 255);
        }

        private static void OnSpawned(SpawnCard.SpawnResult result)
        {
            if (!_monsterItems || !NetworkServer.active || !result.spawnedInstance) return;
            var master = result.spawnedInstance.GetComponent<CharacterMaster>();
            if (master && master.teamIndex == TeamIndex.Monster && master.inventory) master.inventory.AddItemsFrom(_monsterItems);
        }

        // ------------------------------------------------------------------ lemurian

        private const string LemurianBody = "PolymorphLemurianBody";
        private const float LemurianSeconds = 22f; // as long as the Shrine of Compulsion's
        private static float _lemurianUntil;

        /// <summary>
        /// You are a Lemurian for a while: the same change as the Shrine of Compulsion's quest, which this body
        /// belongs to. Dying as one is dying (the game then goes back to your survivor for a revive).
        /// </summary>
        private static bool BeginLemurian(CharacterBody body)
        {
            var prefab = BodyCatalog.FindBodyPrefab(LemurianBody);
            if (!prefab || !AsSurvivor(body)) return false;
            var master = body.master;
            master.PushBodyHandlingConfig(new BodyHandlingConfig(BodyCatalog.FindBodyIndex(prefab), BodyHandlingPresetIndex.Polymorph), prefab);
            Swap(master, body);
            _lemurianUntil = Time.time + LemurianSeconds;
            Notify.Chat($"Lemurian Trap: you are a Lemurian for {LemurianSeconds:0} seconds.");
            return true;
        }

        private static void EndLemurian()
        {
            _lemurianUntil = 0f;
            var body = LocalBody;
            if (!NetworkServer.active || !body || !body.healthComponent.alive || body.bodyIndex != BodyCatalog.FindBodyIndex(LemurianBody)) return;
            Swap(body.master, body); // destroying the Lemurian brings the survivor back
        }

        private static void Swap(CharacterMaster master, CharacterBody body)
        {
            master.Respawn(new CharacterMaster.RespawnArgs
            {
                spawnBodyArgs = new CharacterMaster.SpawnBodyArgs
                {
                    spawnPointPosition = body.transform.position,
                    spawnPointRotation = body.transform.rotation,
                },
                wasRevivedMidStage = false,
                ignoreMetamorphosis = true,
            });
            var effect = Addressables.LoadAssetAsync<GameObject>("6ee7b450f4a2f4f4f8c1f0c60e45dd0f").WaitForCompletion();
            if (effect && master.GetBodyObject())
                EffectManager.SpawnEffect(effect, new EffectData { origin = master.GetBodyObject().transform.position }, true);
        }

        // ------------------------------------------------------------------ artifacts

        /// <summary>Artifacts that act right away, from enabled expansions, that aren't on yet.</summary>
        private static IEnumerable<ArtifactDef> ArtifactChoices()
        {
            var manager = RunArtifactManager.instance;
            if (!manager) yield break;
            foreach (var artifact in new[]
                     {
                         RoR2Content.Artifacts.WeakAssKnees, RoR2Content.Artifacts.Glass, RoR2Content.Artifacts.Swarms,
                         RoR2Content.Artifacts.Bomb, RoR2Content.Artifacts.EliteOnly, RoR2Content.Artifacts.WispOnDeath,
                         RoR2Content.Artifacts.FriendlyFire, RoR2Content.Artifacts.Enigma,
                     })
            {
                if (artifact && !manager.IsArtifactEnabled(artifact)) yield return artifact;
            }
        }

        /// <summary>Undoes this stage's artifact, Heresy and Lemurian traps.</summary>
        private static void EndStageEffects()
        {
            if (!NetworkServer.active) return;
            if (_lemurianUntil > 0f) EndLemurian();
            var manager = RunArtifactManager.instance;
            foreach (var artifact in StageArtifacts.Where(a => a && manager))
                manager.SetArtifactEnabledServer(artifact, false);
            StageArtifacts.Clear();
            var inventory = LocalBody ? LocalBody.inventory : LocalUserManager.GetFirstLocalUser()?.cachedMaster?.inventory;
            if (inventory)
            {
                foreach (var item in StageItems)
                    inventory.RemoveItemPermanent(item);
            }
            StageItems.Clear();
        }

        /// <summary>Lines for ap_traps.</summary>
        internal static IEnumerable<string> Describe()
        {
            var store = Store;
            if (store == null) yield break;
            foreach (var trap in store.PendingTraps)
                yield return $"  {trap.Name}{(trap.From != null ? $" from {trap.From}" : "")}{(Deferred.Contains(trap.Id) ? " (next stage)" : "")}";
        }

        /// <summary>Queues a trap without a server (dev command).</summary>
        internal static void DevQueue(string id) => Receive(id, "Dev trap: " + id, null);
    }
}
