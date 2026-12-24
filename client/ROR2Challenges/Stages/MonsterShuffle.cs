using System;
using System.Collections.Generic;
using System.Linq;
using RoR2;
using RoR2.ExpansionManagement;
using ROR2Challenges.Progress;
using ROR2Challenges.Safety;
using UnityEngine;
using UnityEngine.AddressableAssets;
using Object = UnityEngine.Object;

namespace ROR2Challenges.Stages
{
    /// <summary>The seed's monster shuffle: environment -> the one whose bosses / other monsters it has.</summary>
    internal sealed class MonsterShuffleSpec
    {
        public Dictionary<string, string> Bosses = new Dictionary<string, string>();

        /// <summary>Empty when only the bosses are shuffled.</summary>
        public Dictionary<string, string> Monsters = new Dictionary<string, string>();

        /// <summary>Environment -> its monster list in the game, and the one it has after looping (or null).</summary>
        public Dictionary<string, string[]> Pools = new Dictionary<string, string[]>();
    }

    /// <summary>
    /// Monster shuffle (user, 2026-12-24): a stage uses the monster list of another environment, for the bosses
    /// ("Champions") and for everything else. The game still draws from the list as always: DLCs, stages needed,
    /// weights, prices and family events are the list's own. Environments that turn into a loop-only variant
    /// (Viscous Falls, ...) have a second list, used once the run has looped, wherever it ends up.
    /// </summary>
    internal static class MonsterShuffle
    {
        private const string BossCategory = "Champions";
        private const int LoopStages = 5;

        private static DccsPool _bosses; // for the stage being set up

        private static ProgressStore Store => ProfileGuard.IsActive ? ProgressStore.For(ProfileGuard.ActiveProfile) : null;

        internal static void Install()
        {
            On.RoR2.ClassicStageInfo.RebuildCards += ClassicStageInfo_RebuildCards;
            On.RoR2.DCCSBlender.GetBlendedDCCS += DCCSBlender_GetBlendedDCCS;
        }

        /// <summary>From the slot data on connect (kept for offline runs); empty when the option is off.</summary>
        internal static void Configure(MonsterShuffleSpec spec)
        {
            var store = Store;
            if (store == null) return;
            store.MonsterShuffle = spec;
            store.Save();
        }

        private static void ClassicStageInfo_RebuildCards(On.RoR2.ClassicStageInfo.orig_RebuildCards orig, ClassicStageInfo self,
            DirectorCardCategorySelection forcedMonsterCategory, DirectorCardCategorySelection forcedInteractableCategory)
        {
            _bosses = null;
            var scene = self.gameObject.scene.name;
            var store = Run.instance && !forcedMonsterCategory ? Store : null;
            if (store != null && store.EnvironmentScenes.TryGetValue(scene, out var environment))
            {
                var shuffle = store.MonsterShuffle;
                var monsters = Pool(shuffle, shuffle.Monsters, environment);
                if (monsters) self.SetMonsterDCCSP(monsters);
                _bosses = Pool(shuffle, shuffle.Bosses, environment);
            }
            try
            {
                orig(self, forcedMonsterCategory, forcedInteractableCategory);
            }
            finally
            {
                _bosses = null;
            }
        }

        private static DccsPool Pool(MonsterShuffleSpec shuffle, Dictionary<string, string> sources, string environment)
        {
            if (!sources.TryGetValue(environment, out var source) || !shuffle.Pools.TryGetValue(source, out var pools)) return null;
            var looped = Run.instance.stageClearCount >= LoopStages && pools.Length > 1 && pools[1] != null;
            var pool = Addressables.LoadAssetAsync<DccsPool>(pools[looped ? 1 : 0]).WaitForCompletion();
            if (!pool) Log.Error($"Monster shuffle: {pools[looped ? 1 : 0]} not found; {environment} keeps its own.");
            return pool;
        }

        private static DirectorCardCategorySelection DCCSBlender_GetBlendedDCCS(On.RoR2.DCCSBlender.orig_GetBlendedDCCS orig,
            DccsPool.Category dccsPoolCategory, ref Xoroshiro128Plus rng, ClassicStageInfo stageInfo, int contentSourceMixLimit,
            List<ExpansionDef> acceptableExpansionList)
        {
            var result = orig(dccsPoolCategory, ref rng, stageInfo, contentSourceMixLimit, acceptableExpansionList);
            // The stage's interactables are drawn here too; only monsters have a boss category. A family event
            // doesn't come through here, and keeps the family's boss.
            var index = _bosses && result ? result.FindCategoryIndexByName(BossCategory) : -1;
            if (index < 0) return result;
            var category = _bosses.poolCategories.FirstOrDefault(c => c.name == "Standard" || string.IsNullOrEmpty(c.name));
            _bosses = null;
            if (category == null) return result;
            var own = new Xoroshiro128Plus(rng.nextUlong);
            var bosses = orig(category, ref own, null, contentSourceMixLimit, null);
            var from = bosses.FindCategoryIndexByName(BossCategory);
            if (from >= 0) result.categories[index].cards = bosses.categories[from].cards;
            Object.Destroy(bosses);
            return result;
        }

        /// <summary>Dev: what can spawn on this stage, and whose lists it has.</summary>
        internal static IEnumerable<string> Describe()
        {
            var info = ClassicStageInfo.instance;
            var store = Store;
            if (!info || info.monsterSelection == null || store == null) yield break;
            var environment = store.EnvironmentScenes.TryGetValue(info.gameObject.scene.name, out var env) ? env : info.gameObject.scene.name;
            string Whose(Dictionary<string, string> sources) => sources.TryGetValue(environment, out var source) ? source : "its own";
            yield return $"{environment}, {Run.instance.stageClearCount} stage(s) cleared: bosses of {Whose(store.MonsterShuffle.Bosses)}, monsters of {Whose(store.MonsterShuffle.Monsters)}";
            var cards = info.monsterSelection.choices.Take(info.monsterSelection.Count).Select(c => c.value).ToList();
            foreach (var boss in new[] { true, false })
                yield return (boss ? "  bosses: " : "  monsters: ") + string.Join(", ", cards.Where(c => IsBoss(c) == boss).Select(c => Body(c)?.name ?? "?").Distinct().OrderBy(n => n));
            yield return "  alive: " + string.Join(", ", TeamComponent.GetTeamMembers(TeamIndex.Monster).Where(m => m && m.body)
                .GroupBy(m => (m.body.isBoss ? "BOSS " : "") + m.body.name.Replace("(Clone)", "")).Select(g => $"{g.Key} x{g.Count()}"));
        }

        private static CharacterBody Body(DirectorCard card)
        {
            var master = card.GetSpawnCard()?.prefab ? card.GetSpawnCard().prefab.GetComponent<CharacterMaster>() : null;
            return master && master.bodyPrefab ? master.bodyPrefab.GetComponent<CharacterBody>() : null;
        }

        private static bool IsBoss(DirectorCard card) => Body(card) is CharacterBody body && body.isChampion;
    }
}
