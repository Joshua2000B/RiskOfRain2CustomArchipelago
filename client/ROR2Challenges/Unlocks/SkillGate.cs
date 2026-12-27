using System;
using System.Collections.Generic;
using System.Linq;
using RoR2;
using RoR2.Skills;
using ROR2Challenges.Progress;
using ROR2Challenges.Safety;
using UnityEngine;
using UnityEngine.Networking;

namespace ROR2Challenges.Unlocks
{
    /// <summary>One skill variant: the skill family's asset name and the variant's index in it.</summary>
    internal sealed class SkillVariantRef
    {
        public string Family;
        public int Index;
    }

    /// <summary>
    /// Default skill lock/shuffle (M9): skills that are normally free stay locked on the Archipelago
    /// profile until their "Skill: X - Y" item arrives. The seed lists them in slot data "default_skills".
    ///
    /// Free variants have no UnlockableDef, so the game never asks whether they are unlocked. Each one
    /// gets a stand-in UnlockableDef (outside the UnlockableCatalog, index None), which makes the loadout
    /// screen and loadout checks ask <see cref="UserProfile.HasUnlockable(UnlockableDef)"/>; the hook
    /// answers from the progress file for the Archipelago profile and "unlocked" for every other
    /// profile (the game's own answer for index None as well).
    ///
    /// The game resets a locked skill to the slot's default and announces a loadout change, which the
    /// character select screen answers by checking again; a slot with nothing unlocked would loop
    /// forever. So the game's own check sees the stand-ins as unlocked, and here every survivor slot
    /// moves to its starting skill (slot data "default_skill_starts") or its first unlocked one. A slot
    /// with nothing unlocked keeps a locked skill, which in a run is replaced by Captain's "lost
    /// connection" skill (primary to special slots) so it can't be used. Captain's Orbital Supply
    /// Beacon is disabled the same way while no Supply Beacon is unlocked, and Operator's drones of
    /// locked drone slots aren't spawned (they arrive as soon as the skill is received).
    ///
    /// The first skill received for an empty slot equips itself, also in the middle of a run: a run keeps
    /// the loadout it started with, so <see cref="EquipUnlocked"/> swaps the locked skill on the body.
    /// </summary>
    internal static class SkillGate
    {
        private const string NamePrefix = "ROR2Challenges.DefaultSkill.";
        private static readonly object OverrideSource = new object();

        private static readonly Dictionary<UnlockableDef, string> KeysByDef = new Dictionary<UnlockableDef, string>();
        private static readonly Dictionary<string, UnlockableDef> DefsByName = new Dictionary<string, UnlockableDef>(StringComparer.Ordinal);
        private static readonly List<(SkillFamily Family, int Index)> Assigned = new List<(SkillFamily, int)>();
        private static readonly HashSet<SkillFamily> ManagedFamilies = new HashSet<SkillFamily>();
        private static readonly Dictionary<string, SkillFamily> FamiliesByName = new Dictionary<string, SkillFamily>(StringComparer.Ordinal);
        private static readonly List<GenericSkill> Overridden = new List<GenericSkill>();
        private static SkillDef _disabledSkill;
        private static bool _gameEnforcing;
        private static int _loadoutChecks;

        internal static void Install()
        {
            On.RoR2.UserProfile.HasUnlockable_UnlockableDef += UserProfile_HasUnlockable;
            On.RoR2.UnlockableCatalog.GetUnlockableDef_string += UnlockableCatalog_GetUnlockableDef;
            On.RoR2.Loadout.EnforceUnlockables += Loadout_EnforceUnlockables;
            On.RoR2.DroneTechRepairQueue.InternalEnsureDroneExistsOrSpawn += DroneTechRepairQueue_EnsureDrone;
            CharacterBody.onBodyStartGlobal += RefreshBody;
            ProfileGuard.Activated += _ => Apply();
            ProfileGuard.Deactivated += _ => Remove();
        }

        private static ProgressStore Store => ProfileGuard.IsActive ? ProgressStore.For(ProfileGuard.ActiveProfile) : null;

        /// <summary>Stores the seed's default skills (empty when both options are off) and locks them.</summary>
        internal static void Configure(Dictionary<string, List<SkillVariantRef>> skills, Dictionary<string, int> starts)
        {
            var store = Store;
            if (store == null) return;
            store.DefaultSkills = skills;
            store.DefaultSkillStarts = starts;
            store.Save();
            Apply();
        }

        /// <summary>Unlocks a default skill by item key ("defskill:Survivor:Skill"). Returns true if it was newly unlocked.</summary>
        internal static bool Unlock(string key)
        {
            var store = Store;
            if (store == null || !store.DefaultSkills.ContainsKey(key) || !store.UnlockedDefaultSkills.Add(key)) return false;
            store.Save();
            FixProfileLoadout();
            RefreshLocalBodies();
            return true;
        }

        /// <summary>
        /// A skill that is a challenge reward was unlocked: it has a real unlockable (<see cref="UnlockGate"/>),
        /// but can be the first one for a slot whose default skills are still locked.
        /// </summary>
        internal static void OnUnlockableGranted(UnlockableDef def)
        {
            if (!ManagedFamilies.Any(family => family && family.variants.Any(v => v.unlockableDef == def))) return;
            FixProfileLoadout();
            RefreshLocalBodies();
        }

        /// <summary>The icon of a default skill item's (first) skill, for its popup.</summary>
        internal static Sprite Icon(string key)
        {
            var store = Store;
            if (store == null || !store.DefaultSkills.TryGetValue(key, out var variants) || variants.Count == 0) return null;
            var variant = variants[0];
            return SurvivorFamilies().TryGetValue(variant.Family, out var family) && variant.Index < family.variants.Length
                ? family.variants[variant.Index].skillDef?.icon
                : null;
        }

        /// <summary>
        /// Skill families by name. The names come from the survivors' own skill slots (as in the game
        /// dump); other bodies can reuse a name (FalseSonBossSpecialFamily), so all families by name would clash.
        /// </summary>
        private static Dictionary<string, SkillFamily> SurvivorFamilies()
        {
            var families = new Dictionary<string, SkillFamily>(StringComparer.Ordinal);
            foreach (var survivor in SurvivorCatalog.allSurvivorDefs)
            {
                if (!survivor || !survivor.bodyPrefab) continue;
                foreach (var slot in BodyCatalog.GetBodyPrefabSkillSlots(BodyCatalog.FindBodyIndex(survivor.bodyPrefab)) ?? Array.Empty<GenericSkill>())
                {
                    if (slot && slot.skillFamily && !families.ContainsKey(((ScriptableObject)slot.skillFamily).name))
                        families[((ScriptableObject)slot.skillFamily).name] = slot.skillFamily;
                }
            }
            return families;
        }

        /// <summary>Puts the stand-in unlockables on the seed's skill variants.</summary>
        private static void Apply()
        {
            Remove();
            var store = Store;
            if (store == null || store.DefaultSkills.Count == 0) return;
            var families = SurvivorFamilies();
            foreach (var pair in store.DefaultSkills)
            {
                UnlockableDef def = null;
                foreach (var variant in pair.Value)
                {
                    if (!families.TryGetValue(variant.Family, out var family) || variant.Index >= family.variants.Length)
                    {
                        Log.Warning($"Default skills: {pair.Key} names an unknown skill variant {variant.Family}[{variant.Index}].");
                        continue;
                    }
                    if (family.variants[variant.Index].unlockableDef)
                    {
                        Log.Warning($"Default skills: {variant.Family}[{variant.Index}] already has an unlockable; left alone.");
                        continue;
                    }
                    if (def == null)
                    {
                        var skillDef = family.variants[variant.Index].skillDef;
                        def = ScriptableObject.CreateInstance<UnlockableDef>();
                        def.cachedName = NamePrefix + pair.Key;
                        def.nameToken = skillDef ? skillDef.skillNameToken : pair.Key;
                        def.getHowToUnlockString = () => "Received from Archipelago (a default skill item).";
                        KeysByDef[def] = pair.Key;
                        DefsByName[def.cachedName] = def;
                    }
                    family.variants[variant.Index].unlockableDef = def;
                    Assigned.Add((family, variant.Index));
                    ManagedFamilies.Add(family);
                    FamiliesByName[variant.Family] = family;
                }
            }
            Log.Info($"Default skills: {KeysByDef.Count} skill(s) managed, {store.UnlockedDefaultSkills.Count} unlocked.");
            FixProfileLoadout();
        }

        /// <summary>Takes the stand-in unlockables off again (the profile is no longer active).</summary>
        private static void Remove()
        {
            foreach (var (family, index) in Assigned)
            {
                if (family && IsStandIn(family.variants[index].unlockableDef))
                    family.variants[index].unlockableDef = null;
            }
            Assigned.Clear();
            ManagedFamilies.Clear();
            FamiliesByName.Clear();
            KeysByDef.Clear();
            DefsByName.Clear();
            foreach (var skill in Overridden.Where(s => s))
                skill.UnsetSkillOverride(OverrideSource, DisabledSkill, GenericSkill.SkillOverridePriority.Contextual);
            Overridden.Clear();
        }

        /// <summary>Whether a skill slot is disabled in this run because none of its skills is unlocked yet.</summary>
        internal static bool IsDisabled(GenericSkill skill) => skill && Overridden.Contains(skill);

        /// <summary>Whether an unlockable is one of this gate's stand-ins (not a real game unlockable).</summary>
        internal static bool IsStandIn(UnlockableDef def) => def && KeysByDef.ContainsKey(def);

        private static bool UserProfile_HasUnlockable(On.RoR2.UserProfile.orig_HasUnlockable_UnlockableDef orig, UserProfile self, UnlockableDef unlockableDef)
        {
            if (unlockableDef && KeysByDef.TryGetValue(unlockableDef, out var key))
                return _gameEnforcing || !ProfileGuard.ShouldManage(self) || ProgressStore.For(self).UnlockedDefaultSkills.Contains(key);
            return orig(self, unlockableDef);
        }

        /// <summary>The loadout screen looks variants up by unlockable name; resolve the stand-ins too.</summary>
        private static UnlockableDef UnlockableCatalog_GetUnlockableDef(On.RoR2.UnlockableCatalog.orig_GetUnlockableDef_string orig, string name)
        {
            if (name != null && DefsByName.TryGetValue(name, out var def)) return def;
            return orig(name);
        }

        private static void Loadout_EnforceUnlockables(On.RoR2.Loadout.orig_EnforceUnlockables orig, Loadout self, UserProfile userProfile)
        {
            // The game's check sees the stand-ins as unlocked (see the class comment); FixLoadout handles them.
            _loadoutChecks++;
            _gameEnforcing = true;
            try
            {
                orig(self, userProfile);
            }
            finally
            {
                _gameEnforcing = false;
            }
            if (ProfileGuard.ShouldManage(userProfile)) FixLoadout(self, userProfile);
        }

        private static bool IsLocked(UserProfile profile, SkillFamily family, int index) =>
            index >= 0 && index < family.variants.Length && !profile.HasUnlockable(family.variants[index].unlockableDef);

        /// <summary>
        /// Moves every survivor slot with a locked skill to its starting skill if that is unlocked, else to
        /// its first unlocked one. Returns true if anything changed.
        /// </summary>
        private static bool FixLoadout(Loadout loadout, UserProfile profile)
        {
            if (ManagedFamilies.Count == 0) return false;
            var store = ProgressStore.For(profile);
            var starts = store.DefaultSkillStarts;
            // Until the starting skills have all arrived, slots move to them even from an unlocked skill
            // (the game's defaults would put both of Captain's beacon slots on the same beacon).
            var setStarts = !store.StartLoadoutApplied && starts.Count > 0;
            var changed = false;
            foreach (var survivor in SurvivorCatalog.allSurvivorDefs)
            {
                if (!survivor || !survivor.bodyPrefab) continue;
                var bodyIndex = BodyCatalog.FindBodyIndex(survivor.bodyPrefab);
                var slots = BodyCatalog.GetBodyPrefabSkillSlots(bodyIndex);
                if (slots == null) continue;
                for (var slot = 0; slot < slots.Length; slot++)
                {
                    var family = slots[slot] ? slots[slot].skillFamily : null;
                    if (!family || !ManagedFamilies.Contains(family)) continue;
                    var current = (int)loadout.bodyLoadoutManager.GetSkillVariant(bodyIndex, slot);
                    if (setStarts && starts.TryGetValue(((ScriptableObject)family).name, out var first) && first != current
                        && !IsLocked(profile, family, first))
                    {
                        loadout.bodyLoadoutManager.SetSkillVariant(bodyIndex, slot, (uint)first);
                        changed = true;
                        continue;
                    }
                    if (!IsLocked(profile, family, current)) continue;
                    var order = Enumerable.Range(0, family.variants.Length);
                    if (starts.TryGetValue(((ScriptableObject)family).name, out var start)) order = order.Prepend(start);
                    foreach (var variant in order)
                    {
                        if (IsLocked(profile, family, variant)) continue;
                        loadout.bodyLoadoutManager.SetSkillVariant(bodyIndex, slot, (uint)variant);
                        changed = true;
                        break;
                    }
                }
            }
            if (setStarts && starts.All(p => FamiliesByName.TryGetValue(p.Key, out var f) && !IsLocked(profile, f, p.Value)))
            {
                store.StartLoadoutApplied = true;
                store.Save();
            }
            return changed;
        }

        private static void FixProfileLoadout()
        {
            var profile = ProfileGuard.ActiveProfile;
            if (profile == null || ManagedFamilies.Count == 0) return;
            var loadout = new Loadout();
            profile.CopyLoadout(loadout);
            if (FixLoadout(loadout, profile)) profile.SetLoadout(loadout);
        }

        /// <summary>Lines for ap_skills: each managed slot's variants (locked or not; * = equipped).</summary>
        internal static IEnumerable<string> Describe()
        {
            var profile = ProfileGuard.ActiveProfile;
            if (profile == null || ManagedFamilies.Count == 0) yield break;
            yield return $"  (loadout checks by the character select screen so far: {_loadoutChecks})";
            var loadout = new Loadout();
            profile.CopyLoadout(loadout);
            foreach (var survivor in SurvivorCatalog.orderedSurvivorDefs)
            {
                if (!survivor || !survivor.bodyPrefab) continue;
                var bodyIndex = BodyCatalog.FindBodyIndex(survivor.bodyPrefab);
                var slots = BodyCatalog.GetBodyPrefabSkillSlots(bodyIndex) ?? Array.Empty<GenericSkill>();
                for (var slot = 0; slot < slots.Length; slot++)
                {
                    var family = slots[slot] ? slots[slot].skillFamily : null;
                    if (!family || !ManagedFamilies.Contains(family)) continue;
                    var equipped = (int)loadout.bodyLoadoutManager.GetSkillVariant(bodyIndex, slot);
                    var variants = family.variants.Select((v, i) =>
                        $"{(v.skillDef ? Language.GetString(v.skillDef.skillNameToken) : "?")}{(i == equipped ? "*" : "")}" +
                        $" {(IsLocked(profile, family, i) ? "locked" : "unlocked")}");
                    yield return $"  {survivor.cachedName} {((ScriptableObject)family).name}: {string.Join(", ", variants)}";
                }
            }
        }

        /// <summary>
        /// Operator's drone slots each request their drone; a locked slot's request waits (the queue keeps
        /// asking), so the drone appears as soon as the skill is received.
        /// </summary>
        private static DroneRepairMaster DroneTechRepairQueue_EnsureDrone(On.RoR2.DroneTechRepairQueue.orig_InternalEnsureDroneExistsOrSpawn orig,
            DroneTechRepairQueue self, GameObject masterPrefab, string requestingSkillSlot, EnsureDroneMasterSkillDef.InstanceData instanceData)
        {
            var profile = ProfileGuard.ActiveProfile;
            var body = self ? self.GetComponent<CharacterBody>() : null;
            var networkUser = body && body.master && body.master.playerCharacterMasterController ? body.master.playerCharacterMasterController.networkUser : null;
            if (profile != null && ManagedFamilies.Count > 0 && networkUser && networkUser.isLocalPlayer)
            {
                var skill = body.GetComponents<GenericSkill>().FirstOrDefault(s => s.skillName == requestingSkillSlot);
                var family = skill ? skill.skillFamily : null;
                if (family && ManagedFamilies.Contains(family)
                    && IsLocked(profile, family, Array.FindIndex(family.variants, v => v.skillDef == skill.baseSkill)))
                    return null;
            }
            return orig(self, masterPrefab, requestingSkillSlot, instanceData);
        }

        private static SkillDef DisabledSkill
        {
            get
            {
                if (_disabledSkill) return _disabledSkill;
                var captain = BodyCatalog.FindBodyPrefab("CaptainBody");
                var controller = captain ? captain.GetComponent<CaptainSupplyDropController>() : null;
                if (controller) _disabledSkill = controller.lostConnectionSkillDef ? controller.lostConnectionSkillDef : controller.usedUpSkillDef;
                return _disabledSkill;
            }
        }

        private static void RefreshLocalBodies()
        {
            foreach (var user in LocalUserManager.readOnlyLocalUsersList)
            {
                var body = user.cachedBody;
                if (body) RefreshBody(body);
            }
        }

        /// <summary>
        /// Swaps locked skills on the body for the ones the profile's loadout has moved to (unlocked since the
        /// run started), and in the run's own loadout, which the next stage's body comes from.
        /// </summary>
        private static void EquipUnlocked(CharacterBody body, UserProfile profile)
        {
            var slots = body.skillLocator ? body.skillLocator.AllSkills : null;
            if (slots == null) return;
            var chosen = new Loadout();
            profile.CopyLoadout(chosen);
            var run = new Loadout();
            body.master.loadout.Copy(run);
            var equipped = new List<string>();
            for (var slot = 0; slot < slots.Length; slot++)
            {
                var skill = slots[slot];
                var family = skill ? skill.skillFamily : null;
                if (!family || !ManagedFamilies.Contains(family)) continue;
                if (!IsLocked(profile, family, Array.FindIndex(family.variants, v => v.skillDef == skill.baseSkill))) continue;
                var variant = (int)chosen.bodyLoadoutManager.GetSkillVariant(body.bodyIndex, slot);
                if (variant < 0 || variant >= family.variants.Length || IsLocked(profile, family, variant)) continue;
                skill.SetBaseSkill(family.variants[variant].skillDef);
                run.bodyLoadoutManager.SetSkillVariant(body.bodyIndex, slot, (uint)variant);
                equipped.Add($"{((ScriptableObject)family.variants[variant].skillDef).name} ({((ScriptableObject)family).name})");
            }
            if (equipped.Count == 0) return;
            if (NetworkServer.active) body.master.SetLoadoutServer(run);
            Log.Info($"Default skills: equipped {string.Join(", ", equipped)} on {body.name} (the slot was empty).");
        }

        /// <summary>
        /// In a run, empty slots take a skill that is unlocked by now, and locked skills the player still has
        /// equipped (nothing else unlocked in the slot) can't be used.
        /// </summary>
        private static void RefreshBody(CharacterBody body)
        {
            var profile = ProfileGuard.ActiveProfile;
            if (profile == null || ManagedFamilies.Count == 0 || !body.hasEffectiveAuthority || !DisabledSkill) return;
            var networkUser = body.master && body.master.playerCharacterMasterController ? body.master.playerCharacterMasterController.networkUser : null;
            if (!networkUser || !networkUser.isLocalPlayer) return;
            EquipUnlocked(body, profile);

            bool Locked(GenericSkill skill)
            {
                var family = skill ? skill.skillFamily : null;
                if (!family || !ManagedFamilies.Contains(family)) return false;
                return IsLocked(profile, family, Array.FindIndex(family.variants, v => v.skillDef == skill.baseSkill));
            }

            // Only the four ability slots: passives (Acrid, Acolyte) always have one unlocked, Captain's
            // beacon slots are covered by disabling the Orbital Supply Beacon (overriding them makes the
            // beacon controller try to refill them every tick), and Operator's drones aren't spawned.
            var locator = body.skillLocator;
            var disabled = body.GetComponents<GenericSkill>()
                .Where(s => locator && locator.FindSkillSlot(s) != SkillSlot.None && Locked(s)).ToList();
            var captain = body.GetComponent<CaptainSupplyDropController>();
            if (captain && captain.prepSupplyDropSkill && Locked(captain.supplyDrop1Skill) && Locked(captain.supplyDrop2Skill))
                disabled.Add(captain.prepSupplyDropSkill);

            foreach (var skill in body.GetComponents<GenericSkill>())
            {
                if (disabled.Contains(skill))
                {
                    skill.SetSkillOverride(OverrideSource, DisabledSkill, GenericSkill.SkillOverridePriority.Contextual);
                    if (!Overridden.Contains(skill)) Overridden.Add(skill);
                }
                else if (Overridden.Remove(skill))
                {
                    skill.UnsetSkillOverride(OverrideSource, DisabledSkill, GenericSkill.SkillOverridePriority.Contextual);
                }
            }
            Overridden.RemoveAll(s => !s);
            if (disabled.Count > 0)
                Log.Info($"Default skills: disabled {string.Join(", ", disabled.Select(s => s.skillName))} on {body.name} (not unlocked yet).");
        }
    }
}
