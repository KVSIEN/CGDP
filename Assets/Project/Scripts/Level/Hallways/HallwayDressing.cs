using System.Collections.Generic;
using UnityEngine;
using CGD.Core;

namespace CGD.Level
{
    // What a level's hallways and stairwell corridors hold, so the way between rooms has things to
    // search too: searchable furniture against their walls, a cache by each stairwell's end, and
    // now and then a supply case. Searchable pieces share in the level's search finds like a
    // room's furniture (SearchLootDistributor), weighted by where their corridor leads, without
    // adding to how many the level holds. Placed by HallwayPopulator; empty lists place nothing.
    [CreateAssetMenu(fileName = "HallwayDressing", menuName = "CGD/Level/Hallway Dressing")]
    public class HallwayDressing : ScriptableObject
    {
        [Tooltip("Searchable furniture set against a corridor's wall, one drawn per spot (list one twice to make it likelier). Pieces about a tile wide and shallow: a small locker, cabinet or file cabinet")]
        [SerializeField] private GameObject[] _pieces;
        [Tooltip("Searchable furniture by a stairwell's end and at the far end of a gallery; empty = the pieces above")]
        [SerializeField] private GameObject[] _stairwellCaches;
        [Tooltip("A case that always holds something (Find Weight 0, its own table): a long corridor's emergency supplies")]
        [SerializeField] private GameObject[] _emergency;
        [SerializeField] private HallwayDensity _density = new();

        public HallwayDensity Density => _density;

        // The prefab for a spot of `kind`, or null when there is none to put there. Draws once
        // whatever the lists hold, so emptying one never moves the others' picks.
        public GameObject PrefabFor(HallwayPieceKind kind, RandomStream random)
        {
            float roll = random.Value;
            GameObject[] list = kind switch
            {
                HallwayPieceKind.Emergency      => _emergency,
                HallwayPieceKind.StairwellCache or HallwayPieceKind.Lookout => HasAny(_stairwellCaches) ? _stairwellCaches : _pieces,
                _                               => _pieces,
            };
            if (!HasAny(list)) return null;
            return list[Mathf.Min(list.Length - 1, (int)(roll * list.Length))];
        }

        private static bool HasAny(IReadOnlyList<GameObject> list) => list != null && list.Count > 0;
    }
}
