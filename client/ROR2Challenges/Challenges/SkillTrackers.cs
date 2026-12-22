using System;
using System.Collections.Generic;
using System.Linq;
using RoR2;
using ROR2Challenges.Progress;
using ROR2Challenges.Safety;
using UnityEngine;
using UnityEngine.Networking;

namespace ROR2Challenges.Challenges
{
    /// <summary>
    /// Trackers for the default skill challenges (M9, location keys "skillch:&lt;survivor&gt;:&lt;skill&gt;").
    /// The types and their fields are listed in data/logic_overrides.yaml ("Tracker types"); every one
    /// only counts while playing the challenge's survivor. Server side; in single player that is us.
    /// </summary>
    internal static class SkillTrackers
    {
        private static readonly string[] WinnowingScenes = { "soul1", "sad1", "surv2" };

        // kills / interactions: per challenge, the count in its scope, the kinds seen, and recent kills.
        private static readonly Dictionary<string, int> Counts = new Dictionary<string, int>();
        private static readonly Dictionary<string, HashSet<string>> Kinds = new Dictionary<string, HashSet<string>>();
        private static readonly Dictionary<string, List<(float Time, BodyIndex Body)>> Recent = new Dictionary<string, List<(float, BodyIndex)>>();

        // Enemy states.
        private static readonly HashSet<CharacterBody> StunnedNow = new HashSet<CharacterBody>();
        private static readonly HashSet<CharacterBody> ShockedNow = new HashSet<CharacterBody>();
        private static readonly Dictionary<CharacterBody, float> StunEnded = new Dictionary<CharacterBody, float>();
        private static readonly Dictionary<HealthComponent, int> HitsTaken = new Dictionary<HealthComponent, int>();

        // Run, stage and teleporter state for the "event" and "boss" types.
        private static float _lastEquipmentUse = float.NegativeInfinity;
        private static float _lastBossKillDistance;
        private static float _fallTime = float.NaN;
        private static float _lastDamageTaken;
        private static float _lowHealthTime = float.NegativeInfinity;
        private static float _aboveHealthSeconds;
        private static float _lastPoll;
        private static int _chanceStreak;
        private static int _noPickupStreak;
        private static int _revives;
        private static float _healedThisRun;
        private static float _damagePreventedThisRun;
        private static bool _healingItemThisRun;
        private static bool _turretThisStage;
        private static bool _pickupThisStage;
        private static bool _damagedThisStage;
        private static Stage _diedOnStage;
        private static Vector3 _teleporterSpot;
        private static bool _stillDuringTeleporter;
        private static bool _noKillsDuringTeleporter;
        private static float _damageDuringTeleporter;
        private static bool _leftTeleporterZone;
        private static float _teleporterStart;
        private static readonly HashSet<CharacterBody> CountedDeaths = new HashSet<CharacterBody>();
        private static readonly HashSet<EquipmentIndex> EquipmentUsed = new HashSet<EquipmentIndex>();
        private static readonly HashSet<DamageInfo> WeakPointHits = new HashSet<DamageInfo>();
        private static readonly Dictionary<string, BuffIndex> AffixBuffs = new Dictionary<string, BuffIndex>(StringComparer.Ordinal);

        internal static void Install()
        {
            Run.onRunStartGlobal += _ => ResetRun();
            Stage.onServerStageBegin += _ => ResetStage();
            Stage.onServerStageComplete += OnStageComplete;
            GlobalEventManager.onCharacterDeathServer += OnCharacterDeath;
            GlobalEventManager.onServerDamageDealt += OnDamageDealt;
            GlobalEventManager.OnInteractionsGlobal += OnInteraction;
            GlobalEventManager.onCharacterPickupItem += OnPickupItem;
            HealthComponent.onCharacterHealServer += OnHeal;
            DotController.onDotInflictedServerGlobal += OnDotInflicted;
            EquipmentSlot.onServerEquipmentActivated += OnEquipmentActivated;
            ShrineChanceBehavior.onShrineChancePurchaseGlobal += OnShrineChance;
            BossGroup.onBossGroupDefeatedServer += OnBossGroupDefeated;
            TeleporterInteraction.onTeleporterBeginChargingGlobal += OnTeleporterBeginCharging;
            TeleporterInteraction.onTeleporterChargedGlobal += OnTeleporterCharged;
            SceneExitController.onBeginExit += OnBeginExit;
            CharacterBody.onBodyStartGlobal += OnBodyStart;
            Tracking.RunOutcomeTracker.SurvivorWon += (survivor, ending) => OnWin();
            On.EntityStates.StunState.OnEnter += (orig, self) => { orig(self); SetState(StunnedNow, self.outer, true); };
            On.EntityStates.StunState.OnExit += (orig, self) => { SetState(StunnedNow, self.outer, false); orig(self); };
            On.EntityStates.ShockState.OnEnter += (orig, self) => { orig(self); SetState(ShockedNow, self.outer, true); };
            On.EntityStates.ShockState.OnExit += (orig, self) => { SetState(ShockedNow, self.outer, false); orig(self); };
            EntityStates.Railgunner.Weapon.BaseFireSnipe.onWeakPointHit += info =>
            {
                if (WeakPointHits.Count > 256) WeakPointHits.Clear();
                WeakPointHits.Add(info);
            };
            On.RoR2.HealthComponent.TakeDamageProcess += HealthComponent_TakeDamageProcess;
            RoR2Application.onUpdate += Poll;
        }

        /// <summary>
        /// Riot Shield (type "damage_prevented"): each hit on you counts the damage that came in minus the
        /// health, shield and barrier you actually lost, so blocked hits (Tougher Times, Safer Spaces,
        /// invincibility), armor and flat reduction all count. The killing hit and hits under Warped
        /// Echo (which splits damage in two) don't count.
        /// </summary>
        private static void HealthComponent_TakeDamageProcess(On.RoR2.HealthComponent.orig_TakeDamageProcess orig, HealthComponent self, DamageInfo damageInfo)
        {
            var track = ProfileGuard.IsActive && NetworkServer.active && self && damageInfo != null && damageInfo.damage > 0
                        && self.body && self.body == LocalBody && damageInfo.attacker != self.gameObject
                        && !self.body.HasBuff(DLC2Content.Buffs.DelayedDamageBuff) && Active("damage_prevented").Any();
            var incoming = track ? damageInfo.damage : 0f;
            var before = track ? self.combinedHealth : 0f;
            orig(self, damageInfo);
            if (!track || !self.alive) return;
            var prevented = incoming - Math.Max(0f, before - self.combinedHealth);
            if (prevented <= 0) return;
            _damagePreventedThisRun += prevented;
            foreach (var pair in Active("damage_prevented"))
            {
                if (_damagePreventedThisRun >= pair.Value.Value) CustomChallenges.Complete(pair.Key, pair.Value);
            }
        }

        /// <summary>
        /// Weak-point hits: Railgunner's snipes report them through their own event (a crit on a weak
        /// point); other attacks set the WeakPointHit damage type.
        /// </summary>
        private static bool IsWeakPoint(DamageInfo damage) =>
            damage != null && (WeakPointHits.Contains(damage) || (ulong)(damage.damageType & DamageType.WeakPointHit) != 0);

        /// <summary>An elite buff by its content name ("AffixBlue") or asset name ("bdEliteLightning").</summary>
        private static BuffIndex AffixBuff(string name)
        {
            if (AffixBuffs.TryGetValue(name, out var index)) return index;
            index = BuffCatalog.FindBuffIndex(name);
            if (index == BuffIndex.None)
            {
                foreach (var type in new[] { typeof(RoR2Content.Buffs), typeof(DLC1Content.Buffs), typeof(DLC2Content.Buffs) })
                {
                    if (type.GetField(name)?.GetValue(null) is BuffDef def && def)
                    {
                        index = def.buffIndex;
                        break;
                    }
                }
            }
            if (index == BuffIndex.None) Log.Warning($"Custom challenges: unknown elite buff {name}.");
            return AffixBuffs[name] = index;
        }

        private static void ResetRun()
        {
            Counts.Clear();
            Kinds.Clear();
            Recent.Clear();
            _chanceStreak = 0;
            _noPickupStreak = 0;
            _revives = 0;
            _healedThisRun = 0;
            _damagePreventedThisRun = 0;
            _healingItemThisRun = false;
            _aboveHealthSeconds = 0;
            _lastEquipmentUse = float.NegativeInfinity;
            EquipmentUsed.Clear();
            ResetStage();
        }

        private static void ResetStage()
        {
            foreach (var pair in Active("kills").Where(p => p.Value.Scope == "stage" || p.Value.Scope == "teleporter"))
            {
                Counts.Remove(pair.Key);
                Kinds.Remove(pair.Key);
            }
            StunnedNow.Clear();
            ShockedNow.Clear();
            StunEnded.Clear();
            CountedDeaths.Clear();
            HitsTaken.Clear();
            _turretThisStage = false;
            _pickupThisStage = false;
            _damagedThisStage = false;
            _fallTime = float.NaN;
            _lastDamageTaken = Time.time;
            _lowHealthTime = float.NegativeInfinity;
        }

        private static IEnumerable<KeyValuePair<string, CustomChallengeSpec>> Active(string type) =>
            NetworkServer.active ? CustomChallenges.Active(type) : Enumerable.Empty<KeyValuePair<string, CustomChallengeSpec>>();

        private static CharacterBody LocalBody => CustomChallenges.LocalMaster ? CustomChallenges.LocalMaster.GetBody() : null;

        private static bool IsOwn(CharacterMaster attacker, CharacterMaster owner)
        {
            var local = CustomChallenges.LocalMaster;
            return local && (attacker == local || owner == local);
        }

        private static void SetState(HashSet<CharacterBody> set, EntityStateMachine machine, bool active)
        {
            var body = machine ? machine.GetComponent<CharacterBody>() : null;
            if (!body) return;
            if (active) set.Add(body);
            else
            {
                set.Remove(body);
                StunEnded[body] = Time.time;
            }
        }

        private static bool IsStunned(CharacterBody body, bool shock) =>
            StunnedNow.Contains(body) || (shock && ShockedNow.Contains(body))
            || (StunEnded.TryGetValue(body, out var ended) && Time.time - ended < 0.25f);

        private static IEnumerable<CharacterBody> Enemies =>
            CharacterBody.readOnlyInstancesList.Where(b => b && b.teamComponent && b.teamComponent.teamIndex != TeamIndex.Player
                                                           && b.healthComponent && b.healthComponent.alive);

        private static int Add(string key, int amount = 1)
        {
            Counts.TryGetValue(key, out var count);
            return Counts[key] = count + amount;
        }

        // ------------------------------------------------------------------ kills

        private static void OnCharacterDeath(DamageReport report)
        {
            if (!ProfileGuard.IsActive || !NetworkServer.active || report == null) return;
            var local = CustomChallenges.LocalMaster;
            if (local && report.victimMaster == local) _diedOnStage = Stage.instance;
            if (report.victimTeamIndex == TeamIndex.Player || !report.victimBody) return;
            // One death counts once, however the game reports it.
            if (!CountedDeaths.Add(report.victimBody)) return;
            if (CountedDeaths.Count > 500) CountedDeaths.RemoveWhere(b => !b);

            var localBody = LocalBody;
            var own = IsOwn(report.attackerMaster, report.attackerOwnerMaster);
            if (own && report.victimIsBoss && localBody)
                _lastBossKillDistance = Vector3.Distance(localBody.corePosition, report.victimBody.corePosition);
            var teleporter = TeleporterInteraction.instance;
            if (own && teleporter && teleporter.isCharging && teleporter.chargeFraction < 0.99f) _noKillsDuringTeleporter = false;

            foreach (var pair in Active("kills"))
            {
                var spec = pair.Value;
                if (spec.Attackers.Count > 0)
                {
                    if (!spec.Attackers.Contains(BodyCatalog.GetBodyName(report.attackerBodyIndex))) continue;
                }
                else if (!own || (spec.MinionsOnly && report.attackerOwnerMaster != local)) continue;
                if (spec.Scope == "teleporter" && !(teleporter && teleporter.isCharging)) continue;
                if (!KillMatches(spec, report, localBody)) continue;

                int count;
                if (spec.Window > 0)
                {
                    if (!Recent.TryGetValue(pair.Key, out var recent)) Recent[pair.Key] = recent = new List<(float, BodyIndex)>();
                    var now = Time.time;
                    recent.Add((now, report.victimBodyIndex));
                    recent.RemoveAll(k => now - k.Time > spec.Window);
                    count = spec.DistinctTypes ? recent.Select(k => k.Body).Distinct().Count() : recent.Count;
                }
                else if (spec.DistinctTypes)
                {
                    if (!Kinds.TryGetValue(pair.Key, out var kinds)) Kinds[pair.Key] = kinds = new HashSet<string>();
                    kinds.Add(BodyCatalog.GetBodyName(report.victimBodyIndex));
                    count = Counts[pair.Key] = kinds.Count;
                }
                else
                    count = Add(pair.Key);
                if (spec.Count > 1)
                    Log.Info($"Challenge progress: {spec.Name} {count}/{spec.Count} (killed {BodyCatalog.GetBodyName(report.victimBodyIndex)}).");
                if (count >= Math.Max(1, spec.Count)) CustomChallenges.Complete(pair.Key, spec);
            }
        }

        private static bool KillMatches(CustomChallengeSpec spec, DamageReport report, CharacterBody localBody)
        {
            var victim = report.victimBody;
            var damage = report.damageInfo;
            if (spec.Boss && !report.victimIsBoss) return false;
            if (spec.Elite && !report.victimIsElite) return false;
            if (spec.Affix != null && !victim.HasBuff(AffixBuff(spec.Affix))) return false;
            if (spec.Monsters.Count > 0 && !spec.Monsters.Contains(BodyCatalog.GetBodyName(report.victimBodyIndex))) return false;
            if (spec.Flying && !victim.isFlying) return false;
            if (spec.Burning && !victim.HasBuff(RoR2Content.Buffs.OnFire) && !victim.HasBuff(DLC1Content.Buffs.StrongerBurn)) return false;
            if (spec.Stunned && !IsStunned(victim, shock: true)) return false;
            if (spec.Crit && (damage == null || !damage.crit)) return false;
            if (spec.Dot && report.dotType == DotController.DotIndex.None) return false;
            if (spec.DotTypes.Count > 0 && !spec.DotTypes.Contains(report.dotType.ToString())
                && !(spec.DotTypes.Contains("Burn") && damage != null && (ulong)(damage.damageType & DamageType.IgniteOnHit) != 0)) return false;
            if (spec.WeakPoint && !IsWeakPoint(damage)) return false;
            if (spec.OneHit && HitsTaken.TryGetValue(victim.healthComponent, out var hits) && hits > 1) return false;
            if (spec.Backstab)
            {
                var attacker = report.attackerBody;
                if (!attacker || damage == null || !BackstabManager.IsBackstab(damage.position - attacker.corePosition, victim)) return false;
            }

            var needsLocalBody = spec.MinDistance > 0 || spec.MaxDistance > 0 || spec.HeightAbove > 0 || spec.SelfAirborne
                                 || spec.BelowHealth > 0 || spec.Sprinting;
            if (!needsLocalBody) return true;
            if (!localBody) return false;
            var distance = Vector3.Distance(localBody.corePosition, victim.corePosition);
            if (spec.MinDistance > 0 && distance < spec.MinDistance) return false;
            if (spec.MaxDistance > 0 && distance > spec.MaxDistance) return false;
            if (spec.HeightAbove > 0 && localBody.footPosition.y - victim.footPosition.y < spec.HeightAbove) return false;
            if (spec.SelfAirborne && (!localBody.characterMotor || localBody.characterMotor.isGrounded)) return false;
            if (spec.BelowHealth > 0 && localBody.healthComponent.combinedHealthFraction >= spec.BelowHealth) return false;
            if (spec.Sprinting && !localBody.isSprinting) return false;
            return true;
        }

        private static void OnDamageDealt(DamageReport report)
        {
            if (!ProfileGuard.IsActive || !NetworkServer.active || report?.victim == null) return;
            HitsTaken.TryGetValue(report.victim, out var hits);
            HitsTaken[report.victim] = hits + 1;

            var localBody = LocalBody;
            if (localBody && report.victimBody == localBody && report.damageDealt > 0)
            {
                _lastDamageTaken = Time.time;
                _damagedThisStage = true;
                var teleporter = TeleporterInteraction.instance;
                if (teleporter && teleporter.isCharging) _damageDuringTeleporter += report.damageDealt;
                if (report.isFallDamage && localBody.healthComponent.combinedHealth <= 1.5f) _fallTime = Time.time;
            }

            // Highly Trained: a weak-point hit that kills a final boss phase or leaves it nearly dead (some
            // phases end without dying).
            if (IsWeakPoint(report.damageInfo) && IsOwn(report.attackerMaster, report.attackerOwnerMaster) && report.victimBody)
            {
                var bodyName = BodyCatalog.GetBodyName(report.victimBodyIndex);
                CompleteEvent("weak_point_finish", spec => spec.Bodies.Contains(bodyName)
                    && (!report.victim.alive || report.victim.combinedHealthFraction <= spec.Value));
            }

            // Plague Bearer: Acrid's poison can't kill; a tick that leaves a boss at 1 health counts.
            if (report.victimIsBoss && report.dotType == DotController.DotIndex.Poison
                && IsOwn(report.attackerMaster, report.attackerOwnerMaster) && report.victim.combinedHealth <= 1.5f)
                CompleteEvent("poison_boss");
        }

        // ------------------------------------------------------------------ boss

        private static void OnBossGroupDefeated(BossGroup group)
        {
            if (!ProfileGuard.IsActive || !NetworkServer.active || !group) return;
            var teleporter = TeleporterInteraction.instance;
            if (!teleporter || teleporter.bossGroup != group) return;
            var localBody = LocalBody;
            if (!localBody) return;
            CustomChallenges.BossAppeared.TryGetValue(group, out var appeared);
            foreach (var pair in Active("boss"))
            {
                var spec = pair.Value;
                if (spec.Within > 0 && appeared.timeSince > spec.Within) continue;
                if (spec.MinDistance > 0 && _lastBossKillDistance < spec.MinDistance) continue;
                if (spec.BelowHealth > 0 && localBody.healthComponent.combinedHealthFraction >= spec.BelowHealth) continue;
                if (spec.AfterEquipment > 0 && Time.time - _lastEquipmentUse > spec.AfterEquipment) continue;
                CustomChallenges.Complete(pair.Key, spec);
            }
        }

        private static void OnEquipmentActivated(EquipmentSlot slot, EquipmentIndex equipment)
        {
            if (!slot || !slot.characterBody || slot.characterBody != LocalBody) return;
            _lastEquipmentUse = Time.time;
            if (equipment != EquipmentIndex.None && EquipmentUsed.Add(equipment))
                CompleteEvent("distinct_equipment", spec => EquipmentUsed.Count >= spec.Count);
        }

        // ------------------------------------------------------------------ events

        private static void CompleteEvent(string name, Func<CustomChallengeSpec, bool> condition = null)
        {
            foreach (var pair in Active("event").Where(p => p.Value.Event == name))
            {
                if (condition == null || condition(pair.Value)) CustomChallenges.Complete(pair.Key, pair.Value);
            }
        }

        private static void OnStageComplete(Stage stage)
        {
            if (!ProfileGuard.IsActive || !NetworkServer.active) return;
            if (!_turretThisStage) CompleteEvent("stage_no_turret");
            if (!_damagedThisStage) CompleteEvent("stage_no_damage");
            _noPickupStreak = _pickupThisStage ? 0 : _noPickupStreak + 1;
            CompleteEvent("stages_no_pickups", spec => _noPickupStreak >= spec.Count);
        }

        /// <summary>The game's flag is true for a failed purchase. Streaks carry over between shrines.</summary>
        private static void OnShrineChance(bool failed, Interactor interactor)
        {
            var body = LocalBody;
            if (!body || !interactor || interactor.gameObject != body.gameObject) return;
            _chanceStreak = failed ? 0 : _chanceStreak + 1;
            CompleteEvent("chance_streak", spec => _chanceStreak >= spec.Count);
        }

        private static void OnTeleporterBeginCharging(TeleporterInteraction teleporter)
        {
            var body = LocalBody;
            _teleporterSpot = body ? body.footPosition : Vector3.zero;
            _stillDuringTeleporter = body;
            _noKillsDuringTeleporter = true;
            _damageDuringTeleporter = 0;
            _leftTeleporterZone = !body;
            _teleporterStart = Time.time;
            foreach (var pair in Active("kills").Where(p => p.Value.Scope == "teleporter")) Counts.Remove(pair.Key);
        }

        private static void OnTeleporterCharged(TeleporterInteraction teleporter)
        {
            if (!ProfileGuard.IsActive || !NetworkServer.active) return;
            var body = LocalBody;
            if (!body || !body.healthComponent.alive) return;
            CompleteEvent("teleporter_still", _ => _stillDuringTeleporter);
            CompleteEvent("teleporter_damage", spec => _damageDuringTeleporter >= spec.Value);
            CompleteEvent("teleporter_in_zone", _ => !_leftTeleporterZone);
            var zone = teleporter ? teleporter.holdoutZoneController : null;
            if (zone)
            {
                var allies = CharacterBody.readOnlyInstancesList.Count(b => b && b != body && b.teamComponent
                    && b.teamComponent.teamIndex == TeamIndex.Player && b.healthComponent && b.healthComponent.alive && zone.IsBodyInChargingRadius(b));
                CompleteEvent("teleporter_allies", spec => allies >= spec.Count);
            }
        }

        private static void OnHeal(HealthComponent health, float amount, ProcChainMask procChainMask)
        {
            if (!health || health.body != LocalBody) return;
            _healedThisRun += amount;
            CompleteEvent("healing_total", spec => _healedThisRun >= spec.Value);
        }

        private static void OnDotInflicted(DotController controller, ref InflictDotInfo info)
        {
            if (info.dotIndex != DotController.DotIndex.Blight || !info.attackerObject || !ProfileGuard.IsActive) return;
            var attacker = info.attackerObject.GetComponent<CharacterBody>();
            if (!attacker || !IsOwn(attacker.master, attacker.master ? attacker.master.minionOwnership.ownerMaster : null)) return;
            if (!Active("event").Any(p => p.Value.Event == "blight_total")) return;
            // A lifetime total, kept in the progress file.
            var store = ProgressStore.For(ProfileGuard.ActiveProfile);
            store.ChallengeCounters.TryGetValue("blight_total", out var total);
            store.ChallengeCounters["blight_total"] = ++total;
            if (total % 25 == 0) store.Save();
            CompleteEvent("blight_total", spec => total >= spec.Value);
        }

        private static void OnPickupItem(CharacterBody body, PickupIndex pickup, int count)
        {
            if (!body || body != LocalBody) return;
            var item = PickupCatalog.GetPickupDef(pickup)?.itemIndex ?? ItemIndex.None;
            if (item == ItemIndex.None) return;
            _pickupThisStage = true;
            var def = ItemCatalog.GetItemDef(item);
            if (def && def.ContainsTag(ItemTag.Healing)) _healingItemThisRun = true;
        }

        private static void OnWin()
        {
            if (!_healingItemThisRun) CompleteEvent("win_no_healing_items");
        }

        private static void OnBeginExit(SceneExitController exit)
        {
            var scene = SceneCatalog.mostRecentSceneDef;
            if (scene && WinnowingScenes.Contains(scene.cachedName)) CompleteEvent("trial_complete");
        }

        private static void OnBodyStart(CharacterBody body)
        {
            if (!ProfileGuard.IsActive || !NetworkServer.active || !body) return;
            var local = CustomChallenges.LocalMaster;
            if (!local) return;
            if (body.master == local)
            {
                if (_diedOnStage && _diedOnStage == Stage.instance)
                {
                    _revives++;
                    CompleteEvent("revives", spec => _revives >= spec.Count);
                }
                _diedOnStage = null;
                _lastDamageTaken = Time.time;
            }
            else if (body.master && body.master.minionOwnership.ownerMaster == local
                     && (body.name.StartsWith("EngiTurret") || body.name.StartsWith("EngiWalkerTurret")))
                _turretThisStage = true;
        }

        // ------------------------------------------------------------------ interactions

        private static void OnInteraction(Interactor interactor, IInteractable interactable, GameObject target)
        {
            if (!ProfileGuard.IsActive || !NetworkServer.active || !interactor || !target) return;
            var body = LocalBody;
            if (!body || interactor.gameObject != body.gameObject) return;
            var token = Dev.GameDataDump.InteractableToken(target);
            if (token == null) return;
            foreach (var pair in Active("interactions"))
            {
                var spec = pair.Value;
                if (!spec.Tokens.Contains(token)) continue;
                int count;
                if (spec.Distinct)
                {
                    if (!Kinds.TryGetValue(pair.Key, out var kinds)) Kinds[pair.Key] = kinds = new HashSet<string>();
                    kinds.Add(token);
                    count = Counts[pair.Key] = kinds.Count;
                }
                else
                    count = Add(pair.Key);
                if (count >= Math.Max(1, spec.Count)) CustomChallenges.Complete(pair.Key, spec);
            }
        }

        // ------------------------------------------------------------------ polling (state and timed events)

        private static void Poll()
        {
            if (!Run.instance || !ProfileGuard.IsActive || !NetworkServer.active) return;
            var now = Time.time;
            var elapsed = now - _lastPoll;
            if (elapsed < 0.1f && elapsed >= 0) return;
            _lastPoll = now;
            if (elapsed < 0 || elapsed > 1f) elapsed = 0;

            var body = LocalBody;
            var alive = body && body.healthComponent && body.healthComponent.alive;
            var health = alive ? body.healthComponent.combinedHealthFraction : 0f;

            // Sprint-only kill streaks end when the sprint does.
            if (!alive || !body.isSprinting)
            {
                foreach (var pair in Active("kills").Where(p => p.Value.Sprinting))
                {
                    Counts.Remove(pair.Key);
                    Recent.Remove(pair.Key);
                }
            }

            var teleporter = TeleporterInteraction.instance;
            if (alive && teleporter && teleporter.isCharging && _stillDuringTeleporter)
            {
                var offset = body.footPosition - _teleporterSpot;
                offset.y = 0;
                if (Active("event").Any(p => p.Value.Event == "teleporter_still" && offset.magnitude > Math.Max(0.5f, p.Value.Distance)))
                    _stillDuringTeleporter = false;
            }
            // The zone grows from nothing when the event starts; only count leaving once it has grown.
            if (alive && teleporter && teleporter.isCharging && teleporter.holdoutZoneController && now - _teleporterStart > 3f
                && !teleporter.holdoutZoneController.IsBodyInChargingRadius(body))
            {
                if (!_leftTeleporterZone) Log.Info("Hold the Fort: left the teleporter zone.");
                _leftTeleporterZone = true;
            }
            if (teleporter && teleporter.isCharging && teleporter.chargeFraction >= 0.99f && _noKillsDuringTeleporter)
            {
                CompleteEvent("teleporter_no_kills");
                _noKillsDuringTeleporter = false;
            }

            if (alive)
            {
                if (!float.IsNaN(_fallTime))
                    CompleteEvent("fall_survive", spec => now - _fallTime >= spec.Seconds);
                if (Run.instance.stageClearCount >= 5)
                    CompleteEvent("no_damage_after_loop", spec => now - _lastDamageTaken >= spec.Seconds);

                foreach (var pair in Active("event").Where(p => p.Value.Event == "heal_recover"))
                {
                    if (health < pair.Value.From) _lowHealthTime = now;
                    else if (health >= 0.99f && now - _lowHealthTime <= pair.Value.Seconds) CustomChallenges.Complete(pair.Key, pair.Value);
                }
                foreach (var pair in Active("event").Where(p => p.Value.Event == "above_health_time"))
                {
                    _aboveHealthSeconds = health >= pair.Value.From ? _aboveHealthSeconds + elapsed : 0;
                    if (_aboveHealthSeconds >= pair.Value.Seconds) CustomChallenges.Complete(pair.Key, pair.Value);
                }
            }
            else
            {
                _fallTime = float.NaN;
                _aboveHealthSeconds = 0; // dying (and a revive) starts it over
            }

            var lifted = Active("event").Where(p => p.Value.Event == "lifted_by_transport").ToList();
            if (lifted.Count > 0)
            {
                var count = Enemies.Count(e => e.currentVehicle && e.currentVehicle.GetComponentInParent<TeamComponent>()
                                               && e.currentVehicle.GetComponentInParent<TeamComponent>().teamIndex == TeamIndex.Player);
                foreach (var pair in lifted.Where(p => count >= p.Value.Count)) CustomChallenges.Complete(pair.Key, pair.Value);
            }

            foreach (var pair in Active("state"))
            {
                if (StateValue(pair.Value, body, alive) >= pair.Value.Value) CustomChallenges.Complete(pair.Key, pair.Value);
            }
        }

        private static float StateValue(CustomChallengeSpec spec, CharacterBody body, bool alive)
        {
            var inventory = body ? body.inventory : null;
            switch (spec.Stat)
            {
                case "attack_speed":
                    return alive && body.baseAttackSpeed > 0 ? body.attackSpeed / body.baseAttackSpeed - 1f : 0;
                case "shield_share":
                    return alive ? body.maxShield / body.healthComponent.fullCombinedHealth : 0;
                case "barrier_share":
                    return alive ? body.healthComponent.barrier / body.healthComponent.fullCombinedHealth : 0;
                case "items":
                    return inventory ? inventory.itemAcquisitionOrder.Where(Visible).Sum(i => inventory.GetItemCountEffective(i)) : 0;
                case "item":
                    return inventory ? inventory.GetItemCountEffective(ItemCatalog.FindItemIndex(spec.Item)) : 0;
                case "void_items":
                    return inventory ? inventory.itemAcquisitionOrder.Where(IsVoid).Sum(i => inventory.GetItemCountEffective(i)) : 0;
                case "scrap_tiers":
                    if (!inventory) return 0;
                    return new[]
                    {
                        inventory.GetItemCountEffective(RoR2Content.Items.ScrapWhite),
                        inventory.GetItemCountEffective(RoR2Content.Items.ScrapGreen) + inventory.GetItemCountEffective(DLC1Content.Items.RegeneratingScrap),
                        inventory.GetItemCountEffective(RoR2Content.Items.ScrapRed),
                        inventory.GetItemCountEffective(RoR2Content.Items.ScrapYellow),
                    }.Count(c => c > 0);
                case "lunar_equipment_pair":
                {
                    if (!inventory || inventory.GetEquipmentSlotCount() < 2) return 0;
                    // The per-slot lookup (each slot's current equipment set) is all that's needed here.
#pragma warning disable CS0618
                    var held = Enumerable.Range(0, inventory.GetEquipmentSlotCount())
                        .Select(slot => EquipmentCatalog.GetEquipmentDef(inventory.GetEquipment((uint)slot).equipmentIndex))
                        .Where(def => def).ToList();
#pragma warning restore CS0618
                    return held.Count >= 2 && held.Any(def => def.isLunar) ? 1 : 0;
                }
                case "drone_tier":
                {
                    // A drone's tier is 1 + the hidden upgrade items the Drone Combiner gives it.
                    var local = CustomChallenges.LocalMaster;
                    return CharacterMaster.readOnlyInstancesList
                        .Where(m => m && local && m.minionOwnership.ownerMaster == local && m.inventory)
                        .Select(m => 1 + m.inventory.GetItemCountEffective(DLC3Content.Items.DroneUpgradeHidden))
                        .DefaultIfEmpty(0).Max();
                }
                case "drones_of":
                {
                    var local = CustomChallenges.LocalMaster;
                    return CharacterMaster.readOnlyInstancesList.Count(m => m && local && m.minionOwnership.ownerMaster == local && m.GetBody()
                        && m.GetBody().healthComponent.alive && spec.Bodies.Contains(BodyCatalog.GetBodyName(m.GetBody().bodyIndex)));
                }
                case "burn_stacks":
                    return Enemies.Select(e => e.GetBuffCount(RoR2Content.Buffs.OnFire) + e.GetBuffCount(DLC1Content.Buffs.StrongerBurn))
                        .DefaultIfEmpty(0).Max();
                case "debuffs_on_enemy":
                    return Enemies.Select(e => Enumerable.Range(0, BuffCatalog.buffCount)
                        .Count(i => e.HasBuff((BuffIndex)i) && BuffCatalog.GetBuffDef((BuffIndex)i) is BuffDef def && (def.isDebuff || def.isDOT)))
                        .DefaultIfEmpty(0).Max();
                case "enemies_stunned":
                    StunnedNow.RemoveWhere(b => !b || !b.healthComponent || !b.healthComponent.alive);
                    return StunnedNow.Count(b => b.teamComponent && b.teamComponent.teamIndex != TeamIndex.Player);
                default:
                    return 0;
            }
        }

        private static bool Visible(ItemIndex item)
        {
            var def = ItemCatalog.GetItemDef(item);
            return def && def.tier != ItemTier.NoTier && !def.hidden;
        }

        private static bool IsVoid(ItemIndex item)
        {
            var def = ItemCatalog.GetItemDef(item);
            return def && (def.tier == ItemTier.VoidTier1 || def.tier == ItemTier.VoidTier2 || def.tier == ItemTier.VoidTier3 || def.tier == ItemTier.VoidBoss);
        }

        /// <summary>Progress text for ap_challenges, e.g. " (3/10 this run)", or "".</summary>
        internal static string Progress(string key, CustomChallengeSpec spec)
        {
            if (spec.Type == "damage_prevented") return $" ({_damagePreventedThisRun:0}/{spec.Value:0} this run)";
            if (spec.Type == "event")
            {
                switch (spec.Event)
                {
                    case "revives": return $" ({_revives}/{spec.Count} this run)";
                    case "distinct_equipment": return $" ({EquipmentUsed.Count}/{spec.Count} this run)";
                    case "stages_no_pickups": return $" ({_noPickupStreak}/{spec.Count} in a row)";
                    case "chance_streak": return $" ({_chanceStreak}/{spec.Count} in a row)";
                    case "healing_total": return $" ({_healedThisRun:0}/{spec.Value:0} this run)";
                    case "blight_total":
                        ProgressStore.For(ProfileGuard.ActiveProfile).ChallengeCounters.TryGetValue("blight_total", out var total);
                        return $" ({total:0}/{spec.Value:0})";
                }
                return "";
            }
            if ((spec.Type != "kills" && spec.Type != "interactions") || spec.Window > 0) return "";
            Counts.TryGetValue(key, out var count);
            var scope = spec.Scope == "stage" ? "this stage" : spec.Scope == "teleporter" ? "this teleporter event" : "this run";
            return $" ({count}/{Math.Max(1, spec.Count)} {scope})";
        }
    }
}
