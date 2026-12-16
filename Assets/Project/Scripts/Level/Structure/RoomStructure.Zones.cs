using System.Collections.Generic;
using CGD.Algorithms;
using UnityEngine;

namespace CGD.Level
{
    // The zones the partition lines cut the floor into.
    public partial class RoomStructure
    {
        // Zones are the pieces the partition lines cut the floor into, gaps counted as
        // closed: a kitchen stays its own zone even with an opening into the dining room. Blocks
        // of solid bound zones as walls do (a cave chamber closed by its rock and a short wall is
        // a zone of its own); each block takes the zone of the floor beside it.
        public void AssignZones()
        {
            ZoneCount = CountZones(assign: true);
            LargestZone = FindLargestZone();
        }

        private int FindLargestZone()
        {
            var sizes = new int[ZoneCount];
            foreach (Vector2Int tile in Footprint.Tiles) sizes[ZoneOf(tile)]++;

            int largest = 0;
            for (int zone = 1; zone < sizes.Length; zone++)
                if (sizes[zone] > sizes[largest]) largest = zone;
            return largest;
        }

        // Connected pieces of floor. With assign, a partition's gap is treated as closed too
        // (the whole partition line separates zones); without it only the walls block.
        private int CountZones(bool assign)
        {
            var lines = assign ? PartitionLines() : null;
            var seen = new HashSet<Vector2Int>();
            int zones = 0;

            foreach (Vector2Int start in Footprint.Tiles)
            {
                if (_blocks[IndexOf(start)] || !seen.Add(start)) continue;
                var open = new Stack<Vector2Int>();
                open.Push(start);
                while (open.Count > 0)
                {
                    Vector2Int tile = open.Pop();
                    if (assign) _zones[IndexOf(tile)] = zones;
                    foreach (Vector2Int side in GridNeighbours.Four)
                    {
                        Vector2Int next = tile + side;
                        if (!Contains(next) || seen.Contains(next) || _blocks[IndexOf(next)]) continue;
                        if (IsPartitioned(tile, next)) continue;
                        if (_sealedOpenings.Contains(Key(tile, next))) continue;
                        if (lines != null && lines.Contains(Key(tile, next))) continue;
                        seen.Add(next);
                        open.Push(next);
                    }
                }
                zones++;
            }
            if (assign) GiveBlocksZones();
            return zones;
        }

        // Each block the zone of a floor tile beside it (the first found), or the first zone.
        private void GiveBlocksZones()
        {
            foreach (Vector2Int tile in Footprint.Tiles)
            {
                int index = IndexOf(tile);
                if (!_blocks[index]) continue;
                _zones[index] = 0;
                foreach (Vector2Int side in GridNeighbours.Four)
                {
                    Vector2Int next = tile + side;
                    if (!Contains(next) || _blocks[IndexOf(next)]) continue;
                    _zones[index] = _zones[IndexOf(next)];
                    break;
                }
            }
        }

        // Every edge on a partition's line across the room, gaps included.
        private HashSet<(Vector2Int, Vector2Int)> PartitionLines()
        {
            var lines = new HashSet<(Vector2Int, Vector2Int)>();
            foreach (PartitionEdge edge in _partitions)
            {
                if (!edge.DividesZones) continue;

                var along = new Vector2Int(edge.Side.y, edge.Side.x);
                foreach (int step in new[] { 1, -1 })
                    for (Vector2Int a = edge.Tile; Contains(a) && Contains(a + edge.Side); a += along * step)
                        lines.Add(Key(a, a + edge.Side));
            }
            return lines;
        }

        private static (Vector2Int, Vector2Int) Key(Vector2Int a, Vector2Int b) =>
            a.x < b.x || a.y < b.y ? (a, b) : (b, a);
    }
}
