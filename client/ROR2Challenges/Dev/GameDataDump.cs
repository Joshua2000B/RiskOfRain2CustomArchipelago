using System;
using System.Collections.Generic;
using System.IO;
using Path = System.IO.Path;
using System.Linq;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using RoR2;
using System.Reflection;
using RoR2.ExpansionManagement;
using UnityEngine;
using UnityEngine.AddressableAssets;

namespace ROR2Challenges.Dev
{
    /// <summary>
    /// Developer tool: exports the game's catalogs (achievements, unlockables, survivors, scenes, bosses,
    /// endings) to JSON for the data pipeline. Reads static game catalogs only; never reads or writes
    /// any user profile.
    /// </summary>
    internal static class GameDataDump
    {
        internal const int FormatVersion = 5;

        private static JArray _problems;

        /// <summary>The catalogs fill in asynchronously after RoR2Application.onLoadFinished.</summary>
        internal static bool CatalogsReady()
        {
            try
            {
                return AchievementManager.achievementCount > 0
                       && UnlockableCatalog.unlockableCount > 0
                       && BodyCatalog.bodyCount > 0
                       && SurvivorCatalog.survivorCount > 0
                       && GameEndingCatalog.endingCount > 0
                       && ExpansionCatalog.expansionCount > 0;
            }
            catch (NullReferenceException)
            {
                // Catalog arrays are null until their initializers have run.
                return false;
            }
        }

        /// <summary>Writes the dump and returns how many entries had to be skipped because of errors.</summary>
        internal static int Write(string outputPath)
        {
            _problems = new JArray();
            var root = new JObject
            {
                ["meta"] = new JObject
                {
                    ["format_version"] = FormatVersion,
                    ["game_build"] = RoR2Application.GetBuildId(),
                    ["unity_version"] = Application.unityVersion,
                    ["mod_version"] = ROR2ChallengesPlugin.PluginVersion,
                    ["dumped_at"] = DateTime.UtcNow.ToString("O"),
                    ["language"] = "en",
                },
                ["expansions"] = Section("expansions", DumpExpansions),
                ["achievements"] = Section("achievements", DumpAchievements),
                ["unlockables"] = Section("unlockables", DumpUnlockables),
                ["survivors"] = Section("survivors", DumpSurvivors),
                ["scenes"] = Section("scenes", DumpScenes),
                ["bodies"] = Section("bodies", DumpBodies),
                ["spawn_pools"] = Section("spawn_pools", DumpSpawnPools),
                ["spawn_tables"] = Section("spawn_tables", DumpSpawnTables),
                ["portals"] = Section("portals", DumpPortals),
                ["portal_spawners"] = Section("portal_spawners", DumpPortalSpawners),
                ["interactables"] = Section("interactables", DumpInteractables),
                ["endings"] = Section("endings", DumpEndings),
                ["items"] = Section("items", DumpItems),
                ["equipment"] = Section("equipment", DumpEquipment),
                ["music_tracks"] = Section("music_tracks", DumpMusicTracks),
                ["teleporter_sounds"] = Section("teleporter_sounds", DumpTeleporterSounds),
            };
            root["meta"]["problems"] = _problems;

            Directory.CreateDirectory(Path.GetDirectoryName(outputPath));
            File.WriteAllText(outputPath, root.ToString(Formatting.Indented));
            return _problems.Count;
        }

        private static JArray Section(string name, Func<JArray> build)
        {
            try
            {
                return build();
            }
            catch (Exception e)
            {
                Problem($"section {name}", e);
                return new JArray();
            }
        }

        private static void Problem(string what, Exception e)
        {
            Log.Warning($"Dump: skipped {what}: {e}");
            _problems.Add($"{what}: {e.GetType().Name}: {e.Message}");
        }

        private static string En(string token) =>
            string.IsNullOrEmpty(token) ? null : Language.GetString(token, "en");

        private static string ExpansionName(ExpansionDef def) => def ? ((ScriptableObject)def).name : null;

        private static string BodyExpansion(GameObject bodyPrefab)
        {
            if (!bodyPrefab) return null;
            var requirement = bodyPrefab.GetComponent<ExpansionRequirementComponent>();
            return requirement ? ExpansionName(requirement.requiredExpansion) : null;
        }

        private static JArray DumpExpansions()
        {
            var result = new JArray();
            foreach (var def in ExpansionCatalog.expansionDefs)
            {
                result.Add(new JObject
                {
                    ["name"] = ExpansionName(def),
                    ["display_name"] = En(def.nameToken),
                });
            }
            return result;
        }

        private static JArray DumpAchievements()
        {
            var result = new JArray();
            foreach (var id in AchievementManager.readOnlyAchievementIdentifiers)
            {
                var def = AchievementManager.GetAchievementDef(id);
                if (def == null) continue;
                var reward = string.IsNullOrEmpty(def.unlockableRewardIdentifier)
                    ? null
                    : UnlockableCatalog.GetUnlockableDef(def.unlockableRewardIdentifier);
                result.Add(new JObject
                {
                    ["identifier"] = def.identifier,
                    ["name"] = En(def.nameToken),
                    ["description"] = En(def.descriptionToken),
                    ["unlockable"] = def.unlockableRewardIdentifier,
                    ["unlockable_expansion"] = reward ? ExpansionName(UnlockableCatalog.GetExpansionDefForUnlockable(reward.index)) : null,
                    ["prerequisite"] = def.prerequisiteAchievementIdentifier,
                    ["lunar_coin_reward"] = def.lunarCoinReward,
                    ["silent"] = def.silent,
                    ["tracker_type"] = def.type?.FullName,
                    ["server_tracker_type"] = def.serverTrackerType?.FullName,
                });
            }
            return result;
        }

        private static JArray DumpUnlockables()
        {
            var links = BuildUnlockableLinks();
            var result = new JArray();
            for (var i = 0; i < UnlockableCatalog.unlockableCount; i++)
            {
                var def = UnlockableCatalog.GetUnlockableDef((UnlockableIndex)i);
                if (!def) continue;
                var entry = new JObject
                {
                    ["name"] = def.cachedName,
                    ["display_name"] = En(def.nameToken),
                    ["hidden"] = def.hidden,
                    ["expansion"] = ExpansionName(UnlockableCatalog.GetExpansionDefForUnlockable(def.index)),
                    ["achievement"] = AchievementManager.GetAchievementDefFromUnlockable(def.cachedName)?.identifier,
                };
                if (links.TryGetValue(def, out var link))
                    entry["links"] = link;
                result.Add(entry);
            }
            return result;
        }

        /// <summary>What each unlockable actually unlocks: survivors, skills, skins, items, equipment, artifacts.</summary>
        private static Dictionary<UnlockableDef, JArray> BuildUnlockableLinks()
        {
            var links = new Dictionary<UnlockableDef, JArray>();
            void Add(UnlockableDef def, JObject link)
            {
                if (!def) return;
                if (!links.TryGetValue(def, out var list)) links[def] = list = new JArray();
                list.Add(link);
            }

            foreach (var survivor in SurvivorCatalog.allSurvivorDefs)
                Add(survivor.unlockableDef, new JObject { ["kind"] = "survivor", ["survivor"] = survivor.cachedName, ["body"] = survivor.bodyPrefab ? survivor.bodyPrefab.name : null });

            foreach (var item in ItemCatalog.allItemDefs)
                Add(item.unlockableDef, new JObject { ["kind"] = "item", ["item"] = item.name, ["display_name"] = En(item.nameToken), ["tier"] = item.tier.ToString() });

            for (var i = 0; i < EquipmentCatalog.equipmentCount; i++)
            {
                var equipment = EquipmentCatalog.GetEquipmentDef((EquipmentIndex)i);
                if (equipment) Add(equipment.unlockableDef, new JObject { ["kind"] = "equipment", ["equipment"] = equipment.name, ["display_name"] = En(equipment.nameToken), ["is_lunar"] = equipment.isLunar });
            }

            for (var i = 0; i < ArtifactCatalog.artifactCount; i++)
            {
                var artifact = ArtifactCatalog.GetArtifactDef((ArtifactIndex)i);
                if (artifact) Add(artifact.unlockableDef, new JObject { ["kind"] = "artifact", ["artifact"] = artifact.cachedName, ["display_name"] = En(artifact.nameToken) });
            }

            for (var i = 0; i < BodyCatalog.bodyCount; i++)
            {
                var bodyIndex = (BodyIndex)i;
                var body = BodyCatalog.GetBodyPrefabBodyComponent(bodyIndex);
                if (!body) continue;
                try
                {
                    foreach (var genericSkill in body.GetComponents<GenericSkill>())
                    {
                        var family = genericSkill ? genericSkill.skillFamily : null;
                        if (!family || family.variants == null) continue;
                        foreach (var variant in family.variants)
                        {
                            if (!variant.unlockableDef || Unlocks.SkillGate.IsStandIn(variant.unlockableDef) || !variant.skillDef) continue;
                            Add(variant.unlockableDef, new JObject
                            {
                                ["kind"] = "skill",
                                ["body"] = body.name,
                                ["slot"] = genericSkill.skillName,
                                ["skill"] = variant.skillDef.skillName,
                                ["display_name"] = En(variant.skillDef.skillNameToken),
                            });
                        }
                    }

                    foreach (var skin in SkinCatalog.GetBodySkinDefs(bodyIndex) ?? Array.Empty<SkinDef>())
                    {
                        if (skin && skin.unlockableDef)
                            Add(skin.unlockableDef, new JObject { ["kind"] = "skin", ["body"] = body.name, ["skin"] = skin.name, ["display_name"] = En(skin.nameToken) });
                    }
                }
                catch (Exception e)
                {
                    Problem($"unlockable links for body {body.name}", e);
                }
            }
            return links;
        }

        private static JArray DumpSurvivors()
        {
            var result = new JArray();
            foreach (var survivor in SurvivorCatalog.allSurvivorDefs)
            {
                result.Add(new JObject
                {
                    ["name"] = survivor.cachedName,
                    ["display_name"] = En(survivor.displayNameToken),
                    ["body"] = survivor.bodyPrefab ? survivor.bodyPrefab.name : null,
                    ["unlockable"] = survivor.unlockableDef ? survivor.unlockableDef.cachedName : null,
                    ["hidden"] = survivor.hidden,
                    ["expansion"] = BodyExpansion(survivor.bodyPrefab),
                    ["skill_slots"] = SkillSlots(survivor.bodyPrefab),
                });
            }
            return result;
        }

        /// <summary>
        /// A survivor's skill slots (M9): which slot (primary/secondary/utility/special, or the GenericSkill's
        /// own name for passives and extras), the family, its variants (with their unlockable, null for
        /// skills you start with) and the default variant.
        /// </summary>
        private static JArray SkillSlots(GameObject bodyPrefab)
        {
            var result = new JArray();
            if (!bodyPrefab) return result;
            var locator = bodyPrefab.GetComponent<RoR2.SkillLocator>();
            foreach (var skill in bodyPrefab.GetComponents<GenericSkill>())
            {
                var family = skill.skillFamily;
                if (!family) continue;
                string slot = locator && skill == locator.primary ? "primary"
                    : locator && skill == locator.secondary ? "secondary"
                    : locator && skill == locator.utility ? "utility"
                    : locator && skill == locator.special ? "special"
                    : skill.skillName;
                var variants = new JArray();
                foreach (var variant in family.variants ?? Array.Empty<RoR2.Skills.SkillFamily.Variant>())
                {
                    var def = variant.skillDef;
                    variants.Add(new JObject
                    {
                        ["skill"] = def ? def.skillName : null,
                        ["name"] = def ? En(def.skillNameToken) : null,
                        ["description"] = def ? En(def.skillDescriptionToken) : null,
                        ["unlockable"] = variant.unlockableDef && !Unlocks.SkillGate.IsStandIn(variant.unlockableDef) ? variant.unlockableDef.cachedName : null,
                    });
                }
                result.Add(new JObject
                {
                    ["slot"] = slot,
                    ["generic_skill"] = skill.skillName,
                    ["family"] = ((ScriptableObject)family).name,
                    ["default_index"] = (int)family.defaultVariantIndex,
                    ["hidden"] = skill.hideInCharacterSelect,
                    ["variants"] = variants,
                });
            }
            return result;
        }

        private static JArray SceneEntries(SceneCollection collection)
        {
            var result = new JArray();
            if (!collection) return result;
            foreach (var entry in collection.sceneEntries)
            {
                result.Add(new JObject
                {
                    ["scene"] = entry.sceneDef ? entry.sceneDef.cachedName : null,
                    ["fallback"] = entry.fallbackSceneDef ? entry.fallbackSceneDef.cachedName : null,
                    ["weight"] = entry.weight,
                });
            }
            return result;
        }

        private static JArray DumpScenes()
        {
            var result = new JArray();
            foreach (var scene in SceneCatalog.allSceneDefs)
            {
                if (!scene) continue;
                result.Add(new JObject
                {
                    ["name"] = scene.cachedName,
                    ["base_name"] = scene.baseSceneName,
                    ["display_name"] = En(scene.nameToken),
                    ["subtitle"] = En(scene.subtitleToken),
                    ["scene_type"] = scene.sceneType.ToString(),
                    ["stage_order"] = scene.stageOrder,
                    ["offline"] = scene.isOfflineScene,
                    ["valid_for_random_selection"] = scene.validForRandomSelection,
                    ["in_logbook"] = scene.shouldIncludeInLogbook,
                    ["expansion"] = ExpansionName(scene.requiredExpansion),
                    ["destinations"] = SceneEntries(scene.destinationsGroup),
                    ["looped_destinations"] = SceneEntries(scene.loopedDestinationsGroup),
                    ["main_track"] = scene.mainTrack ? scene.mainTrack.cachedName : null,
                    ["boss_track"] = scene.bossTrack ? scene.bossTrack.cachedName : null,
                });
            }
            return result;
        }

        /// <summary>Every music track (M10 music randomization): name, comment and the Wwise states it sets.</summary>
        private static JArray DumpMusicTracks()
        {
            var result = new JArray();
            for (var i = 0; i < MusicTrackCatalog.musicTrackCount; i++)
            {
                var track = MusicTrackCatalog.GetMusicTrackDef((MusicTrackIndex)i);
                if (!track) continue;
                result.Add(new JObject
                {
                    ["name"] = track.cachedName,
                    ["type"] = track.GetType().Name,
                    ["comment"] = track.comment,
                    ["bank"] = WwiseName(track.soundBank),
                    ["states"] = new JArray((track.states ?? new AK.Wwise.State[0]).Select(WwiseName)),
                });
            }
            return result;
        }

        /// <summary>
        /// Every Wwise reference (events, states, RTPCs) and sound-name string on teleporter prefabs and
        /// their children, to find out what the teleporter plays.
        /// </summary>
        private static JArray DumpTeleporterSounds()
        {
            var result = new JArray();
            foreach (var key in AddressableKeys<InteractableSpawnCard>(k => k.EndsWith(".asset")))
            {
                var card = Addressables.LoadAssetAsync<InteractableSpawnCard>(key).WaitForCompletion();
                var prefab = card ? card.prefab : null;
                if (!prefab || !prefab.GetComponentInChildren<TeleporterInteraction>(true)) continue;
                var sounds = new JArray();
                foreach (var behaviour in prefab.GetComponentsInChildren<MonoBehaviour>(true))
                {
                    if (!behaviour) continue;
                    foreach (var field in behaviour.GetType().GetFields(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance))
                    {
                        object value;
                        try
                        {
                            value = field.GetValue(behaviour);
                        }
                        catch
                        {
                            continue;
                        }
                        var names = new List<string>();
                        if (value is string text && (text.StartsWith("Play_") || text.StartsWith("Stop_"))) names.Add(text);
                        else if (value != null && value.GetType().Namespace == "AK.Wwise") names.Add(WwiseName(value));
                        else if (value is System.Collections.IEnumerable list && !(value is string))
                            names.AddRange(list.Cast<object>().Where(o => o != null && o.GetType().Namespace == "AK.Wwise").Select(WwiseName));
                        foreach (var name in names.Where(n => !string.IsNullOrEmpty(n)))
                        {
                            sounds.Add(new JObject
                            {
                                ["object"] = behaviour.gameObject.name,
                                ["component"] = behaviour.GetType().Name,
                                ["field"] = field.Name,
                                ["value"] = name,
                            });
                        }
                    }
                }
                result.Add(new JObject
                {
                    ["spawn_card"] = card.name,
                    ["prefab"] = prefab.name,
                    ["sounds"] = sounds,
                    ["music_overrides"] = new JArray(prefab.GetComponentsInChildren<MonoBehaviour>(true)
                        .Where(b => b is MusicTrackOverride || b is BaseMusicParametersOverride).Select(b => b.GetType().Name + " on " + b.gameObject.name)),
                });
            }
            return result;
        }

        private static string WwiseName(object reference)
        {
            if (reference == null) return null;
            try
            {
                return reference.GetType().GetProperty("Name")?.GetValue(reference) as string;
            }
            catch
            {
                return null;
            }
        }

        /// <summary>Every character body: monsters, bosses, survivors, allies. Logs identify logbook monsters.</summary>
        private static JArray DumpBodies()
        {
            var result = new JArray();
            for (var i = 0; i < BodyCatalog.bodyCount; i++)
            {
                var body = BodyCatalog.GetBodyPrefabBodyComponent((BodyIndex)i);
                if (!body) continue;
                var deathRewards = body.GetComponent<DeathRewards>();
                result.Add(new JObject
                {
                    ["name"] = body.name,
                    ["display_name"] = En(body.baseNameToken),
                    ["subtitle"] = En(body.subtitleNameToken),
                    ["is_champion"] = body.isChampion,
                    ["is_survivor"] = SurvivorCatalog.GetSurvivorIndexFromBodyIndex((BodyIndex)i) != SurvivorIndex.None,
                    ["log"] = deathRewards && deathRewards.logUnlockableDef ? deathRewards.logUnlockableDef.cachedName : null,
                    ["expansion"] = BodyExpansion(body.gameObject),
                });
            }
            return result;
        }

        /// <summary>String addressable keys of assets of type T (deduplicated, game assets only).</summary>
        internal static List<string> AddressableKeys<T>(Func<string, bool> filter)
        {
            var keys = new HashSet<string>();
            foreach (var locator in Addressables.ResourceLocators)
            {
                foreach (var key in locator.Keys)
                {
                    if (key is string name && name.StartsWith("RoR2/") && filter(name) && !keys.Contains(name)
                        && locator.Locate(name, typeof(T), out var locations) && locations.Count > 0)
                        keys.Add(name);
                }
            }
            return keys.OrderBy(k => k, StringComparer.Ordinal).ToList();
        }

        private static string AssetName(UnityEngine.Object asset) => asset ? asset.name : null;

        private static JArray Expansions(IEnumerable<ExpansionDef> expansions) =>
            new JArray((expansions ?? Enumerable.Empty<ExpansionDef>()).Where(e => e).Select(ExpansionName));

        private static readonly Dictionary<string, DirectorCardCategorySelection> SeenTables = new Dictionary<string, DirectorCardCategorySelection>();

        private static JArray PoolEntries(IEnumerable<DccsPool.PoolEntry> entries)
        {
            var result = new JArray();
            foreach (var poolEntry in entries ?? Enumerable.Empty<DccsPool.PoolEntry>())
            {
                if (poolEntry == null || !poolEntry.dccs) continue;
                SeenTables[poolEntry.dccs.name] = poolEntry.dccs;
                var entry = new JObject { ["table"] = poolEntry.dccs.name, ["weight"] = poolEntry.weight };
                if (poolEntry is DccsPool.ConditionalPoolEntry conditional)
                    entry["required_expansions"] = Expansions(conditional.requiredExpansions);
                result.Add(entry);
            }
            return result;
        }

        /// <summary>Monster spawn pools (DccsPool assets). Each stage's ClassicStageInfo uses one of these.</summary>
        private static JArray DumpSpawnPools()
        {
            SeenTables.Clear();
            var result = new JArray();
            foreach (var key in AddressableKeys<DccsPool>(k => k.EndsWith(".asset")))
            {
                try
                {
                    var pool = Addressables.LoadAssetAsync<DccsPool>(key).WaitForCompletion();
                    if (!pool) continue;
                    var categories = new JArray();
                    foreach (var category in pool.poolCategories ?? Array.Empty<DccsPool.Category>())
                    {
                        categories.Add(new JObject
                        {
                            ["name"] = category.name,
                            ["weight"] = category.categoryWeight,
                            ["always"] = PoolEntries(category.alwaysIncluded),
                            ["if_conditions_met"] = PoolEntries(category.includedIfConditionsMet),
                            ["if_no_conditions_met"] = PoolEntries(category.includedIfNoConditionsMet),
                        });
                    }
                    result.Add(new JObject { ["key"] = key, ["name"] = pool.name, ["categories"] = categories });
                }
                catch (Exception e)
                {
                    Problem($"spawn pool {key}", e);
                }
            }
            return result;
        }

        private static readonly FieldInfo FamilyMinStage = typeof(FamilyDirectorCardCategorySelection)
            .GetField("minimumStageCompletion", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
        private static readonly FieldInfo FamilyMaxStage = typeof(FamilyDirectorCardCategorySelection)
            .GetField("maximumStageCompletion", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);

        /// <summary>Spawn tables (DirectorCardCategorySelection): which monster bodies, from how many cleared stages.</summary>
        private static JArray DumpSpawnTables()
        {
            // Tables referenced by pools, plus standalone ones found by key.
            foreach (var key in AddressableKeys<DirectorCardCategorySelection>(k => k.EndsWith(".asset")))
            {
                try
                {
                    var table = Addressables.LoadAssetAsync<DirectorCardCategorySelection>(key).WaitForCompletion();
                    if (table && !SeenTables.ContainsKey(table.name)) SeenTables[table.name] = table;
                }
                catch (Exception e)
                {
                    Problem($"spawn table {key}", e);
                }
            }

            var result = new JArray();
            foreach (var pair in SeenTables.OrderBy(p => p.Key, StringComparer.Ordinal))
            {
                var table = pair.Value;
                try
                {
                    var categories = new JArray();
                    foreach (var category in table.categories ?? Array.Empty<DirectorCardCategorySelection.Category>())
                    {
                        var cards = new JArray();
                        foreach (var card in category.cards ?? Array.Empty<DirectorCard>())
                        {
                            if (card == null) continue;
                            var spawnCard = card.GetSpawnCard();
                            var master = spawnCard && spawnCard.prefab ? spawnCard.prefab.GetComponent<CharacterMaster>() : null;
                            var characterCard = spawnCard as CharacterSpawnCard;
                            cards.Add(new JObject
                            {
                                ["spawn_card"] = AssetName(spawnCard),
                                ["body"] = master && master.bodyPrefab ? master.bodyPrefab.name : null,
                                ["weight"] = card.selectionWeight,
                                ["min_stage_completions"] = card.minimumStageCompletions,
                                ["required_unlockable"] = card.requiredUnlockableDef ? card.requiredUnlockableDef.cachedName : null,
                                ["forbidden_unlockable"] = card.forbiddenUnlockableDef ? card.forbiddenUnlockableDef.cachedName : null,
                                ["forbidden_as_boss"] = characterCard && characterCard.forbiddenAsBoss,
                            });
                        }
                        categories.Add(new JObject { ["name"] = category.name, ["weight"] = category.selectionWeight, ["cards"] = cards });
                    }
                    var entry = new JObject
                    {
                        ["name"] = table.name,
                        ["kind"] = table.GetType().Name,
                        ["expansions_in_effect"] = Expansions(table.expansionsInEffect),
                        ["categories"] = categories,
                    };
                    if (table is FamilyDirectorCardCategorySelection family)
                    {
                        entry["family_min_stage_completions"] = FamilyMinStage != null ? JToken.FromObject(FamilyMinStage.GetValue(family)) : null;
                        entry["family_max_stage_completions"] = FamilyMaxStage != null ? JToken.FromObject(FamilyMaxStage.GetValue(family)) : null;
                    }
                    result.Add(entry);
                }
                catch (Exception e)
                {
                    Problem($"spawn table {pair.Key}", e);
                }
            }
            return result;
        }

        private static string SceneName(SceneDef def) => def ? def.cachedName : null;

        /// <summary>Portal prefabs and where their SceneExitController sends you.</summary>
        private static JArray DumpPortals()
        {
            var result = new JArray();
            foreach (var key in AddressableKeys<GameObject>(k => k.EndsWith(".prefab") && k.IndexOf("portal", StringComparison.OrdinalIgnoreCase) >= 0))
            {
                try
                {
                    var prefab = Addressables.LoadAssetAsync<GameObject>(key).WaitForCompletion();
                    var exit = prefab ? prefab.GetComponentInChildren<SceneExitController>(true) : null;
                    if (!exit) continue;
                    result.Add(new JObject
                    {
                        ["key"] = key,
                        ["name"] = prefab.name,
                        ["destination"] = SceneName(exit.destinationScene),
                        ["use_run_next_stage"] = exit.useRunNextStageScene,
                        ["is_alternate_path"] = exit.isAlternatePath,
                        ["is_colossus_portal"] = exit.isColossusPortal,
                        ["tier_alternates"] = new JArray(SceneName(exit.tier1AlternateDestinationScene), SceneName(exit.tier2AlternateDestinationScene),
                            SceneName(exit.tier3AlternateDestinationScene), SceneName(exit.tier4AlternateDestinationScene),
                            SceneName(exit.tier5AlternateDestinationScene)),
                    });
                }
                catch (Exception e)
                {
                    Problem($"portal {key}", e);
                }
            }
            return result;
        }

        private static readonly string[] SpawnerKeyHints = { "teleporter", "portal", "shrine", "access", "solus", "halcyon", "mission", "colossus", "catastrophe" };

        private static JToken FieldValue(object owner, string field)
        {
            var info = owner.GetType().GetField(field, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            var value = info?.GetValue(owner);
            switch (value)
            {
                case null: return null;
                case UnityEngine.Object obj: return obj ? obj.name : null;
                case string text: return text;
                case System.Collections.IEnumerable list:
                    return new JArray(list.Cast<object>().Select(o => o is UnityEngine.Object u ? (u ? u.name : null) : o?.ToString()));
                default: return JToken.FromObject(value);
            }
        }

        /// <summary>
        /// PortalSpawner components on teleporters, shrines and mission objects: which portal, at what
        /// chance, and the stage tier, stage count, event flag and expansion rules. Scene-placed spawners
        /// aren't Addressable prefabs, so they are not included.
        /// </summary>
        private static JArray DumpPortalSpawners()
        {
            var result = new JArray();
            foreach (var key in AddressableKeys<GameObject>(k => k.EndsWith(".prefab") && SpawnerKeyHints.Any(h => k.IndexOf(h, StringComparison.OrdinalIgnoreCase) >= 0)))
            {
                try
                {
                    var prefab = Addressables.LoadAssetAsync<GameObject>(key).WaitForCompletion();
                    if (!prefab) continue;
                    foreach (var spawner in prefab.GetComponentsInChildren<PortalSpawner>(true))
                    {
                        var card = spawner.PortalSpawnCard;
                        var exit = card && card.prefab ? card.prefab.GetComponentInChildren<SceneExitController>(true) : null;
                        var entry = new JObject
                        {
                            ["prefab"] = key,
                            ["object"] = spawner.gameObject.name,
                            ["spawn_card"] = AssetName(card),
                            ["destination"] = exit ? SceneName(exit.destinationScene) : null,
                            ["use_run_next_stage"] = exit && exit.useRunNextStageScene,
                        };
                        foreach (var field in new[] { "spawnChance", "requiredExpansion", "minStagesCleared", "requiredEventFlag", "bannedEventFlag", "validStages", "invalidStages", "validStageTiers" })
                            entry[field] = FieldValue(spawner, field);
                        // Which component drives it (mission overrides force WillSpawn and skip the rules above).
                        entry["owners"] = new JArray(prefab.GetComponentsInChildren<MonoBehaviour>(true)
                            .Where(b => b && !(b is PortalSpawner) && b.GetType().GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)
                                .Any(f => f.FieldType == typeof(PortalSpawner) && (PortalSpawner)f.GetValue(b) == spawner))
                            .Select(b => b.GetType().Name).Distinct());
                        result.Add(entry);
                    }
                }
                catch (Exception e)
                {
                    Problem($"portal spawner {key}", e);
                }
            }
            return result;
        }

        /// <summary>The display-name token of an interactable prefab (GenericDisplayNameProvider, PurchaseInteraction, ...).</summary>
        internal static string InteractableToken(GameObject root)
        {
            if (!root) return null;
            foreach (var behaviour in root.GetComponentsInChildren<MonoBehaviour>(true))
            {
                if (!behaviour) continue;
                foreach (var name in new[] { "displayToken", "displayNameToken" })
                {
                    var field = behaviour.GetType().GetField(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                    if (field?.FieldType == typeof(string) && field.GetValue(behaviour) is string token && !string.IsNullOrEmpty(token))
                        return token;
                }
            }
            return null;
        }

        /// <summary>
        /// Every InteractableSpawnCard: prefab, display-name token (also how scene-placed copies are
        /// recognized), English name, interesting components, and the spawn limit per stage.
        /// </summary>
        private static JArray DumpInteractables()
        {
            var result = new JArray();
            foreach (var key in AddressableKeys<InteractableSpawnCard>(k => k.EndsWith(".asset")))
            {
                try
                {
                    var card = Addressables.LoadAssetAsync<InteractableSpawnCard>(key).WaitForCompletion();
                    if (!card) continue;
                    var prefab = card.prefab;
                    var token = InteractableToken(prefab);
                    var purchase = prefab ? prefab.GetComponentInChildren<PurchaseInteraction>(true) : null;
                    result.Add(new JObject
                    {
                        ["key"] = key,
                        ["spawn_card"] = card.name,
                        ["prefab"] = AssetName(prefab),
                        ["token"] = token,
                        ["name"] = string.IsNullOrEmpty(token) ? null : En(token),
                        ["cost_type"] = purchase ? purchase.costType.ToString() : null,
                        ["cost"] = purchase ? purchase.cost : 0,
                        ["director_cost"] = card.directorCreditCost,
                        ["max_spawns_per_stage"] = card.maxSpawnsPerStage,
                        ["components"] = new JArray(prefab
                            ? prefab.GetComponents<MonoBehaviour>().Where(b => b).Select(b => b.GetType().Name).Distinct()
                            : Enumerable.Empty<string>()),
                    });
                }
                catch (Exception e)
                {
                    Problem($"interactable {key}", e);
                }
            }
            return result;
        }

        /// <summary>
        /// Every item: tier, tags, expansion, unlockable, and whether the run's drop lists can hold it
        /// (Run.BuildDropTable skips IgnoreForDropList and WorldUnique). Void items name the items they
        /// corrupt.
        /// </summary>
        private static JArray DumpItems()
        {
            var corrupts = new Dictionary<ItemDef, JArray>();
            try
            {
                foreach (var pair in ItemCatalog.GetItemPairsForRelationship(DLC1Content.ItemRelationshipTypes.ContagiousItem))
                {
                    if (!pair.itemDef1 || !pair.itemDef2) continue;
                    if (!corrupts.TryGetValue(pair.itemDef2, out var list)) corrupts[pair.itemDef2] = list = new JArray();
                    list.Add(pair.itemDef1.name);
                }
            }
            catch (Exception e)
            {
                Problem("void item pairs", e);
            }

            var result = new JArray();
            foreach (var item in ItemCatalog.allItemDefs)
            {
                if (!item) continue;
                try
                {
                    var tags = item.tags ?? Array.Empty<ItemTag>();
                    var entry = new JObject
                    {
                        ["name"] = item.name,
                        ["display_name"] = En(item.nameToken),
                        ["tier"] = item.tier.ToString(),
                        ["tags"] = new JArray(tags.Select(t => t.ToString())),
                        ["expansion"] = ExpansionName(item.requiredExpansion),
                        ["unlockable"] = item.unlockableDef ? item.unlockableDef.cachedName : null,
                        ["hidden"] = item.hidden,
                        ["can_remove"] = item.canRemove,
                        ["is_consumed"] = item.isConsumed,
                        ["in_drop_lists"] = !tags.Contains(ItemTag.IgnoreForDropList) && !tags.Contains(ItemTag.WorldUnique),
                    };
                    if (corrupts.TryGetValue(item, out var from)) entry["corrupts"] = from;
                    result.Add(entry);
                }
                catch (Exception e)
                {
                    Problem($"item {item.name}", e);
                }
            }
            return result;
        }

        private static JArray DumpEquipment()
        {
            var elite = new HashSet<EquipmentDef>();
            foreach (var def in EliteCatalog.eliteDefs)
                if (def && def.eliteEquipmentDef) elite.Add(def.eliteEquipmentDef);

            var result = new JArray();
            for (var i = 0; i < EquipmentCatalog.equipmentCount; i++)
            {
                var equipment = EquipmentCatalog.GetEquipmentDef((EquipmentIndex)i);
                if (!equipment) continue;
                result.Add(new JObject
                {
                    ["name"] = equipment.name,
                    ["display_name"] = En(equipment.nameToken),
                    ["is_lunar"] = equipment.isLunar,
                    ["is_boss"] = equipment.isBoss,
                    ["is_elite"] = elite.Contains(equipment),
                    ["can_drop"] = equipment.canDrop,
                    ["enigma_compatible"] = equipment.enigmaCompatible,
                    ["single_player"] = equipment.appearsInSinglePlayer,
                    ["multi_player"] = equipment.appearsInMultiPlayer,
                    ["expansion"] = ExpansionName(equipment.requiredExpansion),
                    ["unlockable"] = equipment.unlockableDef ? equipment.unlockableDef.cachedName : null,
                });
            }
            return result;
        }

        private static JArray DumpEndings()
        {
            var result = new JArray();
            for (var i = 0; i < GameEndingCatalog.endingCount; i++)
            {
                var ending = GameEndingCatalog.GetGameEndingDef((GameEndingIndex)i);
                if (!ending) continue;
                result.Add(new JObject
                {
                    ["name"] = ending.cachedName,
                    ["is_win"] = ending.isWin,
                    ["text"] = En(ending.endingTextToken),
                });
            }
            return result;
        }
    }
}
