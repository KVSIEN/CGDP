using System.Collections.Generic;
using UnityEngine;
using CGD.Core;

namespace CGD.Level
{
    // A loop: a free-standing run of wall in the middle of the fight, with open floor all the way
    // round it, so either side can circle it, break sight and come out the other end instead of
    // trading shots down one lane. It stands in the contest within two tiles of the main lane
    // (RoomFlank), so the fight actually goes round it; in a room with no flow, anywhere.
    //
    // A faction design lists one as its Loop, and its loops level's 60-30-10 share (ConceptShare,
    // FactionLeanings) is the chance a room gets one; in a structure list every room tries for one.
    // The wall never crosses a route or crowds a doorway, pillar or stairs, never divides the room
    // into zones, and never closes the way round of a room that had one (RoomFlank).
    [CreateAssetMenu(fileName = "LoopStructureRule", menuName = "CGD/Level/Structure/Loop")]
    public class LoopStructureRule : RoomStructureRule
    {
        private const int Attempts = 16;
        // How far from the main lane the loop may stand, in tiles either way.
        private const int LaneReach = 2;

        [Tooltip("Tiles long")]
        [SerializeField, Range(1, 5)] private int _length = 3;
        [Tooltip("Metres; 0 = full wall height, about 1.1 = low cover. Pulled into low (0.9–1.2) or high (2.2+) cover. A full wall blocks sight, so circling it breaks line of fire")]
        [SerializeField, Min(0f)] private float _height;

        public override void Apply(RoomStructure structure, RandomStream random) => TryLoop(structure, random);

        // Stands one loop if a spot for it is found; false when none is.
        public bool TryLoop(RoomStructure structure, RandomStream random)
        {
            List<Vector2Int> spots = Spots(structure);
            if (spots.Count == 0) return false;
            var allowed = new HashSet<Vector2Int>(spots);

            // A room with no flow has no way round to keep.
            bool hadFlank = structure.Arrival.HasValue && RoomFlowPlanner.KeepsFlank(structure, structure.Arrival.Value);
            float height = CoverHeights.Readable(_height);
            for (int attempt = 0; attempt < Attempts; attempt++)
            {
                Vector2Int start = random.Pick(spots);
                bool alongX = random.Chance(0.5f);
                Vector2Int along  = alongX ? Vector2Int.right : Vector2Int.up;
                Vector2Int across = alongX ? Vector2Int.up : Vector2Int.right;
                if (!Fits(allowed, start, along, across) || !CanCircle(structure, start, along, across)) continue;

                var edges = new List<PartitionEdge>(_length);
                for (int step = 0; step < _length; step++)
                {
                    Vector2Int a = start + along * step;
                    edges.Add(new PartitionEdge(a, a + across, height, dividesZones: false));
                }
                if (!KeepsFlank(structure, edges, hadFlank)) continue;
                if (structure.TryAddPartition(edges)) return true;
            }
            return false;
        }

        // Where a loop may start: the contest's floor near the main lane once the flow is marked,
        // or all of the floor in a room with no flow.
        private static List<Vector2Int> Spots(RoomStructure structure)
        {
            var spots = new List<Vector2Int>();
            if (!structure.Arrival.HasValue)
            {
                spots.AddRange(structure.Footprint.Tiles);
                return spots;
            }

            RoomStructure marked = structure.Copy();
            RoomFlowPlanner.Mark(marked, structure.Arrival.Value);
            List<Vector2Int> lane = RoomFlank.MainLane(marked);
            foreach (Vector2Int tile in structure.Footprint.Tiles)
                if (!marked.Has(tile, RoomTileTags.Threshold | RoomTileTags.Goal) && NearLane(tile, lane)) spots.Add(tile);
            return spots;
        }

        private static bool NearLane(Vector2Int tile, List<Vector2Int> lane)
        {
            foreach (Vector2Int onLane in lane)
                if (Mathf.Abs(onLane.x - tile.x) <= LaneReach && Mathf.Abs(onLane.y - tile.y) <= LaneReach) return true;
            return false;
        }

        // Both faces of the whole wall lie on allowed spots, so it never reaches out of the contest.
        private bool Fits(HashSet<Vector2Int> allowed, Vector2Int start, Vector2Int along, Vector2Int across)
        {
            for (int step = 0; step < _length; step++)
            {
                Vector2Int a = start + along * step;
                if (!allowed.Contains(a) || !allowed.Contains(a + across)) return false;
            }
            return true;
        }

        // The wall's two faces and a tile past each end make a ring of ground floor, unwalled and
        // free of pillars and stairs, that walks all the way round it; and every edge of the wall
        // itself may be built on.
        private bool CanCircle(RoomStructure structure, Vector2Int start, Vector2Int along, Vector2Int across)
        {
            for (int step = -1; step <= _length; step++)
            {
                Vector2Int a = start + along * step, b = a + across;
                if (!IsRing(structure, a) || !IsRing(structure, b)) return false;

                bool end = step < 0 || step == _length;
                if (end ? structure.IsPartitioned(a, b) : !WallSites.CanWall(structure, a, b)) return false;
                if (step < _length && (structure.IsPartitioned(a, a + along) || structure.IsPartitioned(b, b + along))) return false;
            }
            return true;
        }

        private static bool IsRing(RoomStructure structure, Vector2Int tile) =>
            structure.Contains(tile) && structure.LevelOf(tile) == 0
            && !structure.Has(tile, RoomTileTags.Structure | RoomTileTags.Stairs | RoomTileTags.Landing);

        private static bool KeepsFlank(RoomStructure structure, List<PartitionEdge> edges, bool hadFlank)
        {
            if (!hadFlank) return true;
            RoomStructure trial = structure.Copy();
            return trial.TryAddPartition(edges) && RoomFlowPlanner.KeepsFlank(trial, structure.Arrival.Value);
        }
    }
}
