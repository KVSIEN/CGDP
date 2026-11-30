using System.Collections.Generic;
using UnityEngine;
using CGD.Algorithms;

namespace CGD.Level
{
    // Where a stair core stands in two rooms stacked one over the other: a stairwell (any shape
    // StairwellPlaces makes) whose shaft is cut out of both rooms' floor, with its lower entry cut
    // out of the lower room as a small lobby and its upper entry out of the upper room, each opening
    // through a doorway onto the room beyond it (LevelLayoutBuilder). The core keeps a tile of floor
    // all round it in both rooms (a walk round it, and the room stays in one piece), stays off the
    // floor round each room's middle (its centrepiece, where the player may start), and of the
    // places left, stands nearest the rooms' walls with its doorways facing into the rooms.
    // The most wanted shape that fits wins (StairwellPlaces.ShapesFor). Pure, from floor plans.
    internal static class StairCorePlaces
    {
        // Floor kept free round each room's middle (the centrepiece reach, RoomStructurePlanner).
        private const float KeepFromMiddle = 2f;
        // What a doorway facing away from its room's middle counts against the place, in tiles from a wall.
        private const int FacingAwayCost = 3;

        public readonly struct Core
        {
            public Core(StairwellPlaces.Place place)
            {
                Place     = place;
                LowerDoor = place.LowerEntry + place.OutwardAt(place.LowerEntry);
                UpperDoor = place.UpperEntry + place.OutwardAt(place.UpperEntry);
            }

            public StairwellPlaces.Place Place { get; }
            // The floor tile of each room its doorway onto the core's entry stands on.
            public Vector2Int LowerDoor { get; }
            public Vector2Int UpperDoor { get; }

            // The tiles cut out of the lower room's floor (the shaft and its lobby) and the upper room's.
            public List<Vector2Int> LowerCut => Cut(Place.LowerEntry);
            public List<Vector2Int> UpperCut => Cut(Place.UpperEntry);

            private List<Vector2Int> Cut(Vector2Int entry)
            {
                var tiles = new List<Vector2Int>(Place.Shaft.width * Place.Shaft.height + 1);
                foreach (Vector2Int tile in Place.Shaft.allPositionsWithin) tiles.Add(tile);
                tiles.Add(entry);
                return tiles;
            }
        }

        public static bool TryFind(RoomFootprint lower, RoomFootprint upper, IReadOnlyList<StairwellShape> shapes, int width, int length,
                                   out Core core)
        {
            core = default;
            RectInt shared = Overlap(lower.Bounds, upper.Bounds);
            if (shared.width <= 0 || shared.height <= 0) return false;

            var places = new List<StairwellPlaces.Place>();
            var ranked = new List<(int cost, int order, Core core)>();
            foreach (StairwellShape shape in shapes)
            {
                places.Clear();
                ranked.Clear();
                StairwellPlaces.AddWithin(places, shared, shape, width, length);
                foreach (StairwellPlaces.Place place in places)
                    if (Fits(lower, upper, place))
                        ranked.Add((Cost(lower, upper, shared, place), ranked.Count, new Core(place)));
                ranked.Sort((x, y) => x.cost != y.cost ? x.cost.CompareTo(y.cost) : x.order.CompareTo(y.order));
                foreach (var (_, _, candidate) in ranked)
                {
                    if (!StaysWhole(lower, candidate.LowerCut) || !StaysWhole(upper, candidate.UpperCut)) continue;
                    core = candidate;
                    return true;
                }
            }
            return false;
        }

        // Every tile it cuts has floor all round it in its room, clear of the room's middle.
        private static bool Fits(RoomFootprint lower, RoomFootprint upper, StairwellPlaces.Place place)
        {
            foreach (Vector2Int tile in place.Shaft.allPositionsWithin)
                if (!Cuttable(lower, tile) || !Cuttable(upper, tile)) return false;
            return Cuttable(lower, place.LowerEntry) && Cuttable(upper, place.UpperEntry);
        }

        private static bool Cuttable(RoomFootprint footprint, Vector2Int tile) =>
            footprint.IsInterior(tile, 1) && Vector2.Distance(tile + Vector2.one * 0.5f, footprint.Anchor) >= KeepFromMiddle;

        // Tiles between the shaft and the nearest edge of the rooms' shared bounds, and a cost for each
        // doorway that opens away from its room's middle.
        private static int Cost(RoomFootprint lower, RoomFootprint upper, RectInt shared, StairwellPlaces.Place place)
        {
            RectInt shaft = place.Shaft;
            int gap = Mathf.Min(Mathf.Min(shaft.xMin - shared.xMin, shared.xMax - shaft.xMax),
                                Mathf.Min(shaft.yMin - shared.yMin, shared.yMax - shaft.yMax));
            return gap + FacingCost(lower, place, place.LowerEntry) + FacingCost(upper, place, place.UpperEntry);
        }

        private static int FacingCost(RoomFootprint footprint, StairwellPlaces.Place place, Vector2Int entry)
        {
            Vector2 toMiddle = footprint.Anchor - (entry + Vector2.one * 0.5f);
            return Vector2.Dot(place.OutwardAt(entry), toMiddle) > 0f ? 0 : FacingAwayCost;
        }

        // Whether the floor left once `cut` is taken out is still one piece.
        private static bool StaysWhole(RoomFootprint footprint, List<Vector2Int> cut)
        {
            var removed = new HashSet<Vector2Int>(cut);
            int left = footprint.Count - removed.Count;
            Vector2Int start = default;
            bool found = false;
            foreach (Vector2Int tile in footprint.Tiles)
                if (!removed.Contains(tile))
                {
                    start = tile;
                    found = true;
                    break;
                }
            if (!found) return false;

            var seen = new HashSet<Vector2Int> { start };
            var open = new Queue<Vector2Int>();
            open.Enqueue(start);
            while (open.Count > 0)
            {
                Vector2Int tile = open.Dequeue();
                foreach (Vector2Int step in GridNeighbours.Four)
                {
                    Vector2Int next = tile + step;
                    if (footprint.Contains(next) && !removed.Contains(next) && seen.Add(next)) open.Enqueue(next);
                }
            }
            return seen.Count == left;
        }

        private static RectInt Overlap(RectInt a, RectInt b)
        {
            Vector2Int min = Vector2Int.Max(a.min, b.min), max = Vector2Int.Min(a.max, b.max);
            return new RectInt(min, max - min);
        }
    }
}
