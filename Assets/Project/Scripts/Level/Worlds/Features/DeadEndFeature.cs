using System.Collections.Generic;
using CGD.Core;
using UnityEngine;

namespace CGD.Level
{
    // A way closed at one end (VOID's dead-end alley): a wall across a Lane or Alley site's far
    // end, so it opens only onto the street at the other, and something standing at its back (a
    // burning barrel), its one light and its cover. The wall goes up only where the room stays
    // whole and never across one of the room's own routes (a doorway's way to the centre), so the
    // closed way becomes a pocket to wait or hide in rather than a way through: the dead end VOID
    // leans into, at the scale of a street. Which end closes is drawn.
    [CreateAssetMenu(fileName = "DeadEndFeature", menuName = "CGD/Level/Worlds/Features/Dead End")]
    public class DeadEndFeature : WorldFeature
    {
        [Tooltip("Metres tall the wall across the end stands (0 = full height): a fence to shoot over, or a wall that hides")]
        [SerializeField, Min(0f)] private float _wallHeight;
        [Tooltip("What stands at the closed end, against the wall, facing the open end. Empty = nothing")]
        [SerializeField] private GameObject _back;
        [Tooltip("Metres tall it stands, for sight over it and cover behind it")]
        [SerializeField, Min(0f)] private float _backHeight = 1.1f;

        public override bool TryBuild(WorldSite site, HostedPlace? place, RandomStream random)
        {
            IReadOnlyList<Vector2Int> path = site.Path;
            if (path.Count < 3 || CarriesARoute(site)) return false;

            bool far = random.Chance(0.5f);
            Vector2Int end = far ? path[path.Count - 1] : path[0];
            Vector2Int outward = end - (far ? path[path.Count - 2] : path[1]);
            List<PartitionEdge> across = Across(site, end, outward);
            if (across.Count == 0 || !site.Structure.TryAddPartition(across)) return false;

            if (_back != null) site.TryStandProp(end, -outward, _back, _backHeight);
            return true;
        }

        private static bool CarriesARoute(WorldSite site)
        {
            foreach (Vector2Int tile in site.Bounds.allPositionsWithin)
                if (site.Structure.Has(tile, RoomTileTags.Walkway)) return true;
            return false;
        }

        // An edge between each tile of the way's end row and the tile beyond it, where that lies
        // inside the room (beyond the room's own wall the way is closed already).
        private List<PartitionEdge> Across(WorldSite site, Vector2Int end, Vector2Int outward)
        {
            var edges = new List<PartitionEdge>();
            float height = CoverHeights.Readable(_wallHeight);
            foreach (Vector2Int tile in site.Bounds.allPositionsWithin)
            {
                bool onEndRow = outward.x != 0 ? tile.x == end.x : tile.y == end.y;
                if (onEndRow && site.Structure.Contains(tile + outward) && !site.Structure.IsPartitioned(tile, tile + outward))
                    edges.Add(new PartitionEdge(tile, tile + outward, height, dividesZones: false));
            }
            return edges;
        }
    }
}
