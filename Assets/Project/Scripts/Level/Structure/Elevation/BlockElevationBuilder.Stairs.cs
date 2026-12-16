using System.Collections.Generic;
using CGD.Algorithms;
using UnityEngine;

namespace CGD.Level
{
    // The stairs up onto a block: which flights can stand, where they land and how pieces connect.
    internal sealed partial class BlockElevationBuilder
    {
        // A stage's flights up the front of `region`, from the free ones in `preferred` (see ElevationAccess.Stage).
        private static List<StairFlight> StageStairs(List<StairFlight> preferred, List<Vector2Int> region, Vector2Int back, bool wide)
        {
            var front = new List<StairFlight>();
            foreach (StairFlight stairs in preferred)
                if (stairs.Up == back) front.Add(stairs);

            var along = new Vector2Int(Mathf.Abs(back.y), Mathf.Abs(back.x));
            int first = int.MaxValue, last = int.MinValue;
            foreach (Vector2Int tile in region)
            {
                int position = tile.x * along.x + tile.y * along.y;
                first = Mathf.Min(first, position);
                last  = Mathf.Max(last, position);
            }
            return ElevationAccess.Stage(front, first, last, wide);
        }

        // Whether the flight's tiles are free floor of the right kind before the block is raised:
        // its foot and its steps on one level and one side of the tier, its head the tier (a
        // platform) or the floor round it (a sunken floor), and whatever lies outside the tier on
        // the tier below. RoomStructure.TryAddElevations checks the rest.
        // At an entrance a flight may stand on its route and in front of it, off the doorway's landing.
        private bool CanStand(RoomStructure structure, StairFlight stairs, HashSet<Vector2Int> inside, HashSet<Vector2Int> below)
        {
            if (!structure.IsFree(stairs.Foot) || !structure.IsFree(stairs.Head)) return false;
            if (structure.LevelOf(stairs.Foot) != 0 || structure.LevelOf(stairs.Head) != 0) return false;
            bool side = inside.Contains(stairs.Foot);
            if (inside.Contains(stairs.Head) == side) return false;
            if (below != null && (!OnTierOrBelow(stairs.Foot, inside, below) || !OnTierOrBelow(stairs.Head, inside, below))) return false;

            Vector2Int previous = stairs.Foot;
            for (int step = 0; step < stairs.Rise; step++)
            {
                Vector2Int tile = stairs.StepAt(step);
                bool ground = _entrance.HasValue ? IsEntranceGround(structure, tile) && OffTheLanding(tile, _entrance.Value.Tile)
                                                 : structure.IsOpen(tile);
                if (!ground || structure.IsPartitioned(previous, tile) || inside.Contains(tile) != side) return false;
                if (below != null && !OnTierOrBelow(tile, inside, below)) return false;
                // A long flight's steps past the first stand on the floor its first does (that
                // one's level is TryAddElevations' to check, as it always was).
                if (step > 0 && structure.LevelOf(tile) != structure.LevelOf(stairs.Tile)) return false;
                previous = tile;
            }
            return !structure.IsPartitioned(previous, stairs.Head);
        }

        // Whether a flight's foot or any of its steps is on one of the block's cut corners.
        private static bool OnACut(StairFlight stairs, HashSet<Vector2Int> cuts)
        {
            if (cuts.Count == 0) return false;
            if (cuts.Contains(stairs.Foot)) return true;
            for (int step = 0; step < stairs.Rise; step++)
                if (cuts.Contains(stairs.StepAt(step))) return true;
            return false;
        }

        private static bool OffTheLanding(Vector2Int tile, Vector2Int entrance) =>
            Mathf.Abs(tile.x - entrance.x) + Mathf.Abs(tile.y - entrance.y) >= 2;

        private static bool OnTierOrBelow(Vector2Int tile, HashSet<Vector2Int> inside, HashSet<Vector2Int> below) =>
            inside.Contains(tile) || below.Contains(tile);

        private static bool Reaches(StairFlight stairs, HashSet<Vector2Int> piece) => piece.Contains(stairs.Tile) || piece.Contains(stairs.Head);

        // The tiles split into pieces joined side to side (a bridged floor's two halves).
        private static List<HashSet<Vector2Int>> Pieces(List<Vector2Int> tiles)
        {
            var left = new HashSet<Vector2Int>(tiles);
            var pieces = new List<HashSet<Vector2Int>>();
            foreach (Vector2Int start in tiles)
            {
                if (!left.Remove(start)) continue;
                var piece = new HashSet<Vector2Int> { start };
                var open = new Stack<Vector2Int>();
                open.Push(start);
                while (open.Count > 0)
                {
                    Vector2Int tile = open.Pop();
                    foreach (Vector2Int side in GridNeighbours.Four)
                        if (left.Remove(tile + side))
                        {
                            piece.Add(tile + side);
                            open.Push(tile + side);
                        }
                }
                pieces.Add(piece);
            }
            return pieces;
        }
    }
}
