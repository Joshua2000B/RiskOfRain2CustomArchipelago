using RoR2;
using UnityEngine;

namespace ROR2Challenges.Tracking
{
    /// <summary>
    /// The survivor you are playing. While something else stands in for it (a Lemurian from the Shrine of
    /// Compulsion or the Lemurian Trap), it is still the survivor you were before.
    /// </summary>
    internal static class LocalSurvivor
    {
        private static GameObject _last;

        internal static void Install()
        {
            CharacterBody.onBodyStartGlobal += body =>
            {
                var master = LocalUserManager.GetFirstLocalUser()?.cachedMaster;
                if (body && master && body.master == master) Remember(BodyCatalog.GetBodyPrefab(body.bodyIndex));
            };
            Run.onRunDestroyGlobal += _ => _last = null;
        }

        private static bool Remember(GameObject prefab)
        {
            if (!prefab || SurvivorCatalog.GetSurvivorIndexFromBodyIndex(BodyCatalog.FindBodyIndex(prefab)) == SurvivorIndex.None) return false;
            _last = prefab;
            return true;
        }

        /// <summary>The survivor's body prefab, or null outside a run.</summary>
        internal static GameObject BodyPrefab
        {
            get
            {
                var master = LocalUserManager.GetFirstLocalUser()?.cachedMaster;
                if (!master || !master.bodyPrefab) return null;
                return Remember(master.bodyPrefab) || !_last ? master.bodyPrefab : _last;
            }
        }

        /// <summary>The body's name ("EngiBody"), as the seed's logic knows survivors; null outside a run.</summary>
        internal static string BodyName => BodyPrefab is GameObject prefab && prefab ? prefab.name : null;

        internal static SurvivorDef Def
        {
            get
            {
                var prefab = BodyPrefab;
                return prefab ? SurvivorCatalog.GetSurvivorDef(SurvivorCatalog.GetSurvivorIndexFromBodyIndex(BodyCatalog.FindBodyIndex(prefab))) : null;
            }
        }
    }
}
