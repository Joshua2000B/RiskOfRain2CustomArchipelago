using System;
using System.Collections.Generic;
using System.Linq;
using RoR2;
using RoR2.Skills;
using ROR2Challenges.Progress;
using ROR2Challenges.Safety;
using UnityEngine;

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
    /// The game only resets locked skills of loadouts that were changed, to the default variant; here
    /// every survivor moves to its first unlocked variant. A slot with nothing unlocked keeps a locked
    /// skill, which is replaced in the run by the "lost connection" skill so it can't be used; Captain's
    /// Orbital Supply Beacon is disabled the same way while no Supply Beacon is unlocked.
    /// </summary>
    internal static class SkillGate
    {
        private const string NamePrefix = "ROR2Challenges.DefaultSkill.";
        private static readonly object OverrideSource = new object();

        private static readonly Dictionary<UnlockableDef, string> KeysByDef = new Dictionary<UnlockableDef, string>();
        private static readonly Dictionary<string, UnlockableDef> DefsByName = new Dictionary<string, UnlockableDef>(StringComparer.Ordinal);
        private static readonly List<(SkillFamily Family, int Index)> Assigned = new List<(SkillFamily, int)>();
        private static readonly HashSet<SkillFamily> ManagedFamilies = new HashSet<SkillFamily>();
        private static readonly List<GenericSkill> Overridden = new List<GenericSkill>();
        private static SkillDef _disabledSkill;

        internal static void Install()
        {
            On.RoR2.UserProfile.HasUnlockable_UnlockableDef += UserProfile_HasUnlockable;
            On.RoR2.UnlockableCatalog.GetUnlockableDef_string += UnlockableCatalog_GetUnlockableDef;
            On.RoR2.Loadout.EnforceUnlockables += Loadout_EnforceUnlockables;
            CharacterBody.onBodyStartGlobal += RefreshBody;
            ProfileGuard.Activated += _ => Apply();
            ProfileGuard.Deactivated += _ => Remove();
        }

        private static ProgressStore Store => ProfileGuard.IsActive ? ProgressStore.For(ProfileGuard.ActiveProfile) : null;

        /// <summary>Stores the seed's default skills (empty when both options are off) and locks them.</summary>
        internal static void Configure(Dictionary<string, List<SkillVariantRef>> skills)
        {
            var store = Store;
            if (store == null) return;
            store.DefaultSkills = skills;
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

        /// <summary>Puts the stand-in unlockables on the seed's skill variants.</summary>
        private static void Apply()
        {
            Remove();
            var store = Store;
            if (store == null || store.DefaultSkills.Count == 0) return;
            // Family names come from the survivors' own skill slots (as in the game dump); other bodies
            // can reuse a name (FalseSonBossSpecialFamily), so all families by name would clash.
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
            KeysByDef.Clear();
            DefsByName.Clear();
            foreach (var skill in Overridden.Where(s => s))
                skill.UnsetSkillOverride(OverrideSource, DisabledSkill, GenericSkill.SkillOverridePriority.Contextual);
            Overridden.Clear();
        }

        /// <summary>Whether an unlockable is one of this gate's stand-ins (not a real game unlockable).</summary>
        internal static bool IsStandIn(UnlockableDef def) => def && KeysByDef.ContainsKey(def);

        private static bool UserProfile_HasUnlockable(On.RoR2.UserProfile.orig_HasUnlockable_UnlockableDef orig, UserProfile self, UnlockableDef unlockableDef)
        {
            if (unlockableDef && KeysByDef.TryGetValue(unlockableDef, out var key))
                return !ProfileGuard.ShouldManage(self) || ProgressStore.For(self).UnlockedDefaultSkills.Contains(key);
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
            orig(self, userProfile);
            if (ProfileGuard.ShouldManage(userProfile)) FixLoadout(self, userProfile);
        }

        private static bool IsLocked(UserProfile profile, SkillFamily family, int index) =>
            index >= 0 && index < family.variants.Length && !profile.HasUnlockable(family.variants[index].unlockableDef);

        /// <summary>Moves every survivor slot with a locked skill to its first unlocked variant. Returns true if anything changed.</summary>
        private static bool FixLoadout(Loadout loadout, UserProfile profile)
        {
            if (ManagedFamilies.Count == 0) return false;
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
                    if (!IsLocked(profile, family, current)) continue;
                    for (var variant = 0; variant < family.variants.Length; variant++)
                    {
                        if (IsLocked(profile, family, variant)) continue;
                        loadout.bodyLoadoutManager.SetSkillVariant(bodyIndex, slot, (uint)variant);
                        changed = true;
                        break;
                    }
                }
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

        /// <summary>In a run, locked skills the player still has equipped (nothing else unlocked in the slot) can't be used.</summary>
        private static void RefreshBody(CharacterBody body)
        {
            var profile = ProfileGuard.ActiveProfile;
            if (profile == null || ManagedFamilies.Count == 0 || !body.hasEffectiveAuthority || !DisabledSkill) return;
            var networkUser = body.master && body.master.playerCharacterMasterController ? body.master.playerCharacterMasterController.networkUser : null;
            if (!networkUser || !networkUser.isLocalPlayer) return;

            bool Locked(GenericSkill skill)
            {
                var family = skill ? skill.skillFamily : null;
                if (!family || !ManagedFamilies.Contains(family)) return false;
                return IsLocked(profile, family, Array.FindIndex(family.variants, v => v.skillDef == skill.baseSkill));
            }

            var disabled = body.GetComponents<GenericSkill>().Where(Locked).ToList();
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
