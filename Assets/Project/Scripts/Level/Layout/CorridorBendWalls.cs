using System.Collections.Generic;
using CGD.Algorithms;
using UnityEngine;

namespace CGD.Level
{
    // Shapes the walls at a corridor's bends (see LevelWallPlan): the outside corner of each bend
    // cut at 45°, and a staircase of bends walled by one straight diagonal each side. Writes into
    // the plan's own segment, cut and fill lists.
    internal sealed class CorridorBendWalls
    {
        private const float CorridorCut = 0.5f;

        private readonly List<LevelWallPlan.Segment> _segments;
        private readonly List<(Vector2 a, Vector2 corner, Vector2 b)> _cuts;
        private readonly List<(Vector2 a, Vector2 corner, Vector2 b)> _fills;

        public CorridorBendWalls(List<LevelWallPlan.Segment> segments, List<(Vector2 a, Vector2 corner, Vector2 b)> cuts,
                                 List<(Vector2 a, Vector2 corner, Vector2 b)> fills)
        {
            _segments = segments;
            _cuts = cuts;
            _fills = fills;
        }

        // Walls every bend: lines of bends as diagonals (when `diagonals`), the rest as their own chamfer.
        public void Shape(LevelLayout layout, Dictionary<Vector2Int, (Vector2Int, Vector2Int)> bends, float wallHeight, bool diagonals,
                          List<Vector2> doorEnds)
        {
            var straight = new HashSet<Vector2Int>();
            if (diagonals)
                foreach (List<Vector2Int> line in DiagonalLines(bends))
                {
                    AddDiagonal(line, bends, wallHeight + HighestRise(layout, line), doorEnds);
                    straight.UnionWith(line);
                }
            foreach (var (tile, (a, b)) in bends)
                if (!straight.Contains(tile)) AddBendChamfer(tile, a, b, wallHeight + layout.CorridorRise(tile));
        }

        private static float HighestRise(LevelLayout layout, List<Vector2Int> tiles)
        {
            float rise = 0f;
            foreach (Vector2Int tile in tiles) rise = Mathf.Max(rise, layout.CorridorRise(tile));
            return rise;
        }

        // Corridor tiles with exactly two open sides at right angles, keyed to those sides'
        // opposites: the two walls that meet at the bend's outside corner.
        public static Dictionary<Vector2Int, (Vector2Int, Vector2Int)> FindBends(LevelLayout layout, System.Func<Vector2Int, Vector2Int, bool> opens)
        {
            var bends = new Dictionary<Vector2Int, (Vector2Int, Vector2Int)>();
            foreach (Vector2Int tile in layout.WalkableTiles)
            {
                if (!layout.IsCorridor(tile)) continue;

                Vector2Int open = Vector2Int.zero;
                int count = 0;
                foreach (Vector2Int side in GridNeighbours.Four)
                    if (opens(tile, tile + side)) { open += side; count++; }

                // Two open sides at right angles sum to a diagonal.
                if (count == 2 && open.x != 0 && open.y != 0)
                    bends[tile] = (new Vector2Int(-open.x, 0), new Vector2Int(0, -open.y));
            }
            return bends;
        }

        // Bends whose chamfers line up on one 45° wall, in order along it, two or more to a line:
        // each the next's neighbour corner to corner, both cut on the same side, with the bend
        // between them (the stair's riser) cut on the other. A lone bend keeps its own chamfer.
        public static List<List<Vector2Int>> DiagonalLines(Dictionary<Vector2Int, (Vector2Int, Vector2Int)> bends)
        {
            bool Continues(Vector2Int tile, Vector2Int along, Vector2Int outward)
            {
                Vector2Int next = tile + along;
                if (!bends.TryGetValue(next, out var cut) || cut.Item1 + cut.Item2 != outward) return false;
                // The riser: the neighbour the line steps through, away from the cut side.
                Vector2Int riser = tile + (along.x == outward.x ? new Vector2Int(0, along.y) : new Vector2Int(along.x, 0));
                return bends.TryGetValue(riser, out var riserCut) && riserCut.Item1 + riserCut.Item2 == -outward;
            }

            var lines = new List<List<Vector2Int>>();
            // Bends in a fixed order (by tile), so the plan never depends on a set's order.
            var tiles = new List<Vector2Int>(bends.Keys);
            tiles.Sort((a, b) => a.x != b.x ? a.x.CompareTo(b.x) : a.y.CompareTo(b.y));
            foreach (Vector2Int tile in tiles)
            {
                var (sideA, sideB) = bends[tile];
                Vector2Int outward = sideA + sideB;
                var along = new Vector2Int(-outward.y, outward.x);
                if (Continues(tile, -along, outward)) continue;   // not the line's first

                var line = new List<Vector2Int> { tile };
                while (Continues(line[line.Count - 1], along, outward)) line.Add(line[line.Count - 1] + along);
                if (line.Count >= 2) lines.Add(line);
            }
            return lines;
        }

        // One line of bends walled as a single diagonal: the first chamfer's stub along the
        // straight wall before it, a wall from there to the last chamfer's end, and the last's stub
        // after it — unless the line can end on a slanted doorway's end or on the straight wall
        // its stub turns onto (Fit), when it runs there with no stub. Each chamfer still cuts its
        // corner; each notch the wall crosses is filled.
        public void AddDiagonal(List<Vector2Int> line, Dictionary<Vector2Int, (Vector2Int, Vector2Int)> bends, float height,
                                 List<Vector2> doorEnds)
        {
            var chamfers = new List<(Vector2 start, Vector2 a, Vector2 corner, Vector2 b, Vector2 end)>(line.Count);
            foreach (Vector2Int tile in line)
                chamfers.Add(Chamfer(tile, bends[tile].Item1, bends[tile].Item2));

            // In the direction the wall runs, the floor on its left.
            Vector2 travel = chamfers[0].b - chamfers[0].a;
            if (Vector2.Dot(travel, line[line.Count - 1] - line[0]) < 0f) chamfers.Reverse();

            var first = chamfers[0];
            var last  = chamfers[chamfers.Count - 1];
            Vector2 run = (last.b - first.a).normalized;
            bool fitsStart = Fit(first.a, first.start, -run, leading: true, doorEnds, out Vector2 start);
            bool fitsEnd   = Fit(last.b, last.end, run, leading: false, doorEnds, out Vector2 end);
            if (fitsStart) AddFill(start, first.start, first.a);
            else _segments.Add(new LevelWallPlan.Segment(first.start, first.a, height, squareEnds: true, room: null));
            _segments.Add(new LevelWallPlan.Segment(fitsStart ? start : first.a, fitsEnd ? end : last.b, height, squareEnds: false, room: null));
            if (fitsEnd) AddFill(last.b, last.end, end);
            else _segments.Add(new LevelWallPlan.Segment(last.b, last.end, height, squareEnds: true, room: null));
            for (int i = 0; i < chamfers.Count; i++)
            {
                _cuts.Add((chamfers[i].a, chamfers[i].corner, chamfers[i].b));
                // The notch between two chamfers: its inside corner is where their tile edges meet.
                if (i == 0) continue;
                Vector2 from = chamfers[i - 1].b, to = chamfers[i].a;
                var notch = new Vector2(from.x, to.y);
                _fills.Add((from, IsCorner(notch) ? notch : new Vector2(to.x, from.y), to));
            }
        }

        // Where a diagonal, ending at `point` and running on `outward`, can end instead of turning
        // down its stub to `corner`: a slanted doorway's end a short way on along it, or the point
        // where it meets the straight corridor wall the stub turns onto (that wall, ending or
        // starting at `corner` as the line starts or ends, is cut back to meet it at 45°).
        private bool Fit(Vector2 point, Vector2 corner, Vector2 outward, bool leading, List<Vector2> doorEnds, out Vector2 fitted)
        {
            foreach (Vector2 doorEnd in doorEnds)
            {
                Vector2 off = doorEnd - point;
                if (off.sqrMagnitude > 0.6f || Mathf.Abs(off.x * outward.y - off.y * outward.x) > 1e-3f || Vector2.Dot(off, outward) < -1e-4f) continue;
                fitted = doorEnd;
                return true;
            }

            for (int i = 0; i < _segments.Count; i++)
            {
                LevelWallPlan.Segment wall = _segments[i];
                if (wall.Room != null || ((leading ? wall.To : wall.From) - corner).sqrMagnitude > 1e-6f) continue;
                Vector2 length = wall.To - wall.From;
                Vector2 away = (leading ? -length : length).normalized;   // from the corner along the wall
                if (Mathf.Abs(away.x) > 1e-4f && Mathf.Abs(away.y) > 1e-4f) continue;   // a straight wall only

                // point + outward·u = corner + away·t, for u and t both ahead.
                float det = outward.x * -away.y - outward.y * -away.x;
                if (Mathf.Abs(det) < 1e-6f) continue;
                Vector2 gap = corner - point;
                float u = (gap.x * -away.y - gap.y * -away.x) / det;
                float t = (outward.x * gap.y - outward.y * gap.x) / det;
                if (u <= 1e-4f || t <= 1e-4f || t >= length.magnitude - 1e-4f) continue;

                fitted = corner + away * t;
                _segments[i] = leading ? new LevelWallPlan.Segment(wall.From, fitted, wall.Height, squareEnds: false, wall.Room)
                                      : new LevelWallPlan.Segment(fitted, wall.To, wall.Height, squareEnds: false, wall.Room);
                return true;
            }
            fitted = default;
            return false;
        }

        // The floor between a fitted diagonal and the stub it replaced.
        private void AddFill(Vector2 a, Vector2 corner, Vector2 b)
        {
            if (Mathf.Abs((corner.x - a.x) * (b.y - a.y) - (corner.y - a.y) * (b.x - a.x)) > 1e-5f) _fills.Add((a, corner, b));
        }

        private static bool IsCorner(Vector2 point) =>
            Mathf.Approximately(point.x, Mathf.Round(point.x)) && Mathf.Approximately(point.y, Mathf.Round(point.y));

        // The bend tile's two outer walls, each stopping half a tile short of their shared
        // corner, joined by a diagonal.
        public void AddBendChamfer(Vector2Int tile, Vector2Int sideA, Vector2Int sideB, float height)
        {
            var (firstStart, cutA, corner, cutB, secondEnd) = Chamfer(tile, sideA, sideB);
            _segments.Add(new LevelWallPlan.Segment(firstStart, cutA, height, squareEnds: true, room: null));
            _segments.Add(new LevelWallPlan.Segment(cutA, cutB, height, squareEnds: false, room: null));
            _segments.Add(new LevelWallPlan.Segment(cutB, secondEnd, height, squareEnds: true, room: null));
            _cuts.Add((cutA, corner, cutB));
        }

        // A bend's chamfer, in the order the wall runs with the floor on its left: the far end of
        // the first outer wall, where the cut leaves it, the corner it cuts off, where it meets the
        // second wall, and that wall's far end.
        private static (Vector2 start, Vector2 a, Vector2 corner, Vector2 b, Vector2 end) Chamfer(Vector2Int tile, Vector2Int sideA, Vector2Int sideB)
        {
            Vector2 centre = tile + Vector2.one * 0.5f;
            Vector2 corner = centre + ((Vector2)(sideA + sideB)) * 0.5f;

            // Walk the outline with the floor on the left: along sideA's wall toward the
            // corner, or along sideB's — whichever direction keeps the floor on the left.
            Vector2 alongA = Left(sideA);   // travel direction on sideA's wall
            bool aFirst = Vector2.Dot(alongA, sideB) > 0f;
            Vector2Int first = aFirst ? sideA : sideB, second = aFirst ? sideB : sideA;
            Vector2 dirFirst = Left(first), dirSecond = Left(second);

            Vector2 firstStart = corner - dirFirst;                      // far end of the first wall
            Vector2 cutA = corner - dirFirst * CorridorCut;
            Vector2 cutB = corner + dirSecond * CorridorCut;
            Vector2 secondEnd = corner + dirSecond;
            return (firstStart, cutA, corner, cutB, secondEnd);
        }

        // Direction of travel along a wall on `side` of a tile with the floor on the left.
        private static Vector2 Left(Vector2Int side) => new(-side.y, side.x);
    }
}
