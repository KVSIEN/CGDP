using System.Collections.Generic;
using CGD.Algorithms;
using CGD.Core;
using UnityEngine;

namespace CGD.Level
{
    // The ways in: each doorway's walkway to the room's centre (RoomTileTags.Walkway, laid before
    // any rule runs and kept clear by them all), handed out as WayIn sites for the world's features
    // to stand along: torches leading in down a cave's passages, kiosks along a city's way in.
    // A slot of their own, apart from the Lanes other builders hand out (a strip of open lane, a
    // street), so a world can line its ways in with something else than its lanes. A layer that goes last in a
    // world's outside (LayeredStructureRule), so it sees what the others built; its features build
    // from a stream of their own, so the other layers build as they would without it.
    [CreateAssetMenu(fileName = "WaysInStructureRule", menuName = "CGD/Level/Structure/Ways In")]
    public class WaysInStructureRule : RoomStructureRule
    {
        [Tooltip("What stands along the ways in: the set's Way In features")]
        [SerializeField] private FeatureSet _features;

        public override void Apply(RoomStructure structure, RandomStream random)
        {
            if (_features == null || !_features.Builds(SiteSlot.WayIn)) return;

            var built = new List<RectInt>();
            var ways = new List<WorldSite>();
            foreach (Vector2Int entrance in structure.Entrances)
                if (TryWayIn(structure, entrance, out List<Vector2Int> path))
                    ways.Add(WorldSite.Area(structure, SiteSlot.WayIn, BoundsOf(path), entrance, built, path));
            _features.BuildOn(ways, random.Fork("ways in"));
        }

        // The walkway from `entrance` to the centre spot, tile by tile, the doorway first: the
        // shortest walk over walkway tiles. False when the walkway doesn't reach it (a rule cut it).
        private static bool TryWayIn(RoomStructure structure, Vector2Int entrance, out List<Vector2Int> path)
        {
            path = null;
            if (!structure.Has(entrance, RoomTileTags.Walkway)) return false;

            var cameFrom = new Dictionary<Vector2Int, Vector2Int> { [entrance] = entrance };
            var open = new Queue<Vector2Int>();
            open.Enqueue(entrance);
            while (open.Count > 0)
            {
                Vector2Int tile = open.Dequeue();
                if (structure.Has(tile, RoomTileTags.Centre))
                {
                    path = new List<Vector2Int>();
                    for (Vector2Int step = tile; ; step = cameFrom[step])
                    {
                        path.Add(step);
                        if (step == entrance) break;
                    }
                    path.Reverse();
                    return true;
                }
                foreach (Vector2Int side in GridNeighbours.Four)
                {
                    Vector2Int next = tile + side;
                    if (cameFrom.ContainsKey(next) || !structure.Has(next, RoomTileTags.Walkway)
                        || structure.IsPartitioned(tile, next) || !structure.CanStep(tile, next)) continue;
                    cameFrom[next] = tile;
                    open.Enqueue(next);
                }
            }
            return false;
        }

        private static RectInt BoundsOf(List<Vector2Int> path)
        {
            Vector2Int min = path[0], max = path[0];
            foreach (Vector2Int tile in path)
            {
                min = Vector2Int.Min(min, tile);
                max = Vector2Int.Max(max, tile);
            }
            return new RectInt(min, max - min + Vector2Int.one);
        }
    }
}
