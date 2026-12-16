using System.Collections.Generic;
using CGD.Algorithms;
using UnityEngine;

namespace CGD.Level
{
    // Every wall of a LevelLayout as a line in tile units (tile corners are whole numbers),
    // with the floor on its left: what LevelWallBuilder turns into boxes and LevelBlueprint
    // draws, so the plan and the built level always agree.
    //   - Tile-edge walls between walkable and solid ground, merged into one segment per
    //     unbroken run (SquareEnds: the runs overlap at corners).
    //   - Curved and chamfered rooms follow their outline (LevelRoom.Outline).
    //   - With ChamferCorridorBends, the outside corner of each corridor bend is cut at 45°,
    //     half a tile back along both walls.
    //   - With diagonal corridors (DiagonalCorridorSteps), a staircase of bends (CorridorCorners)
    //     is walled by one straight 45° wall each side, through those same chamfers: the
    //     corridor runs diagonally, 1.4 tiles wide across, its walls meeting the straight
    //     stretches either end at 45°.
    //     Where a diagonal would turn half a tile along a straight wall before meeting it, it runs
    //     on to meet it instead; at a doorway set into a 45° wall (LevelDoorway.Slanted) the
    //     corridor's two diagonals run on to the opening's two ends.
    //   - A corridor tile is open to a room's tile only through a doorway: a slanted doorway's
    //     first corridor tile also touches the room's next step, which stays walled.
    //   - Rooms standing wall to wall (DirectLink.SharesWall) are open to each other only through
    //     their doorway; each room's wall where the other's floor lies behind it is Shared: half the
    //     wall, standing on its own floor, the two halves back to back on the edge between them.
    //   - A window between rooms (LevelLayout.Windows) is cut out of the two rooms' walls where
    //     it runs: LevelWallBuilder fills its slot instead.
    //   - No wall stands against a keep (LevelLayout.Keeps): its stone is the wall.
    // Cuts are the triangles a chamfer removes (between the diagonal and the old corner); Fills
    // the triangles a diagonal wall adds to the floor, in the notches of the tile staircase.
    public class LevelWallPlan
    {
        public readonly struct Segment
        {
            public Segment(Vector2 from, Vector2 to, float height, bool squareEnds, LevelRoom room, bool shared = false)
            {
                From = from; To = to; Height = height; SquareEnds = squareEnds; Room = room; Shared = shared;
            }

            public Vector2 From       { get; }
            public Vector2 To         { get; }
            public float   Height     { get; }   // metres
            // Tile-edge runs reach a full wall thickness past each end so corners close;
            // outline pieces meet at angles and only need half.
            public bool    SquareEnds { get; }
            // The room the wall bounds; null for a corridor wall.
            public LevelRoom Room     { get; }
            // Another room's floor lies behind it (rooms wall to wall): this is the room's half of the
            // wall between them, standing on the room's own floor rather than outside it, as tall as
            // the taller of the two rooms.
            public bool    Shared     { get; }
        }

        public List<Segment> Segments { get; } = new();
        public List<(Vector2 a, Vector2 corner, Vector2 b)> Cuts { get; } = new();
        public List<(Vector2 a, Vector2 corner, Vector2 b)> Fills { get; } = new();

        public static LevelWallPlan Create(LevelLayout layout, LevelBuildSettings settings)
        {
            var plan = new LevelWallPlan();
            var doorways = new HashSet<(Vector2Int, Vector2Int)>();
            var doorEnds = new List<Vector2>();
            // Edges walled on neither side though one side is off this deck's floor: doorways between decks.
            var openings = new HashSet<(Vector2Int, Vector2Int)>();
            foreach (LevelDoorway doorway in layout.DoorwaysFromBelow) openings.Add((doorway.OutsideTile, doorway.RoomTile));
            foreach (LevelDoorway doorway in layout.Doorways)
            {
                doorways.Add((doorway.OutsideTile, doorway.RoomTile));
                // A hall's doorway a deck up its wall: open on its side, the corridor beyond being on the deck above.
                if (doorway.OpensOnDeckAbove) openings.Add((doorway.RoomTile, doorway.OutsideTile));
                if (!doorway.Slanted) continue;
                var (from, to) = doorway.Ends;
                doorEnds.Add(from);
                doorEnds.Add(to);
            }
            // Two rooms' floors meet only where they stand wall to wall, open at their doorway alone.
            bool Opens(Vector2Int tile, Vector2Int next) =>
                openings.Contains((tile, next))
                || (layout.IsWalkable(next) && (!layout.IsCorridor(tile) || layout.RoomAt(next) == null || doorways.Contains((tile, next)))
                    && (!IsOtherRoom(layout, tile, next) || doorways.Contains((tile, next))));

            var bends = settings.ChamferCorridorBends ? CorridorBendWalls.FindBends(layout, Opens) : new Dictionary<Vector2Int, (Vector2Int, Vector2Int)>();
            plan.AddTileEdgeRuns(layout, settings.WallHeight, bends, Opens);
            foreach (LevelRoom room in layout.Rooms.Values)
            {
                if (room.Outline == null) continue;
                foreach ((Vector2 from, Vector2 to) in room.Outline.Segments)
                    if (!AgainstKeep(layout, from, to)) plan.Segments.Add(new Segment(from, to, room.WallHeight, squareEnds: false, room));
                plan.Cuts.AddRange(room.Outline.Cuts);
            }
            plan.MarkSharedWalls(layout);
            foreach (RoomWindow window in layout.Windows)
            {
                plan.CutOut(WindowEdge(window.TileA, window.Slot));
                plan.CutOut(WindowEdge(window.TileB, window.Slot));
            }
            if (bends.Count > 0)
                new CorridorBendWalls(plan.Segments, plan.Cuts, plan.Fills)
                    .Shape(layout, bends, settings.WallHeight, settings.DiagonalCorridorSteps > 0 || doorEnds.Count > 0, doorEnds);
            return plan;
        }

        // Whether the solid side of a wall line (on its right, the floor being on its left) is a keep.
        private static bool AgainstKeep(LevelLayout layout, Vector2 from, Vector2 to)
        {
            Vector2 along = (to - from).normalized;
            Vector2 behind = (from + to) * 0.5f + new Vector2(along.y, -along.x) * 0.5f;
            return layout.KeepAt(new Vector2Int(Mathf.FloorToInt(behind.x), Mathf.FloorToInt(behind.y))) != null;
        }

        // The edge between a floor tile and the solid tile beside it, as a line in tile units.
        public static (Vector2 from, Vector2 to) WindowEdge(Vector2Int floor, Vector2Int solid)
        {
            Vector2 middle = ((Vector2)floor + solid) * 0.5f + Vector2.one * 0.5f;
            Vector2Int across = solid - floor;
            var half = new Vector2(across.y, across.x) * 0.5f;
            return (middle - half, middle + half);
        }

        // Whether a wall segment runs along the whole of `edge` (a straight wall on that line).
        public static bool Covers(Vector2 from, Vector2 to, (Vector2 from, Vector2 to) edge) =>
            TryAlong(from, to, edge, out float a, out float b) && Mathf.Min(a, b) >= -Epsilon && Mathf.Max(a, b) <= (to - from).magnitude + Epsilon;

        private const float Epsilon = 0.001f;

        // Takes `edge` out of every wall segment lying along it, so a window opens there; the
        // pieces either side keep their room, height and ends.
        private void CutOut((Vector2 from, Vector2 to) edge)
        {
            for (int i = Segments.Count - 1; i >= 0; i--)
            {
                Segment segment = Segments[i];
                if (!TryAlong(segment.From, segment.To, edge, out float a, out float b)) continue;
                float length = (segment.To - segment.From).magnitude, start = Mathf.Min(a, b), end = Mathf.Max(a, b);
                if (end <= Epsilon || start >= length - Epsilon) continue;

                Vector2 dir = (segment.To - segment.From) / length;
                Segments.RemoveAt(i);
                if (start > Epsilon) Segments.Add(new Segment(segment.From, segment.From + dir * start, segment.Height, segment.SquareEnds, segment.Room, segment.Shared));
                if (end < length - Epsilon) Segments.Add(new Segment(segment.From + dir * end, segment.To, segment.Height, segment.SquareEnds, segment.Room, segment.Shared));
            }
        }

        // Whether `tile` and `next` are floor of two different rooms.
        private static bool IsOtherRoom(LevelLayout layout, Vector2Int tile, Vector2Int next)
        {
            LevelRoom room = layout.RoomAt(tile), other = layout.RoomAt(next);
            return room != null && other != null && room != other;
        }

        // Splits each room's straight walls along the tile grid where another room's floor lies
        // behind them, and makes those pieces Shared: the room's half of the wall between the two.
        // A wall with no other room behind it is kept as it was.
        private void MarkSharedWalls(LevelLayout layout)
        {
            var marked = new List<Segment>(Segments.Count);
            foreach (Segment segment in Segments)
            {
                if (segment.Room == null || !TryGridSteps(segment, out Vector2Int start, out Vector2Int step, out int length))
                {
                    marked.Add(segment);
                    continue;
                }

                // The floor is on the wall's left, so what lies behind it is on its right.
                var behind = new Vector2Int(step.y, -step.x);
                LevelRoom BehindEdge(int i)
                {
                    Vector2 middle = start + (Vector2)step * (i + 0.5f) + (Vector2)behind * 0.5f;
                    LevelRoom room = layout.RoomAt(Vector2Int.FloorToInt(middle));
                    return room != null && room != segment.Room ? room : null;
                }

                int runStart = 0;
                LevelRoom runBehind = BehindEdge(0);
                bool split = false;
                for (int i = 1; i <= length; i++)
                {
                    LevelRoom next = i < length ? BehindEdge(i) : null;
                    if (i < length && next == runBehind) continue;
                    if (i == length && runStart == 0 && runBehind == null) break;   // nothing behind it anywhere

                    Vector2 from = start + (Vector2)step * runStart, to = start + (Vector2)step * i;
                    marked.Add(runBehind == null
                        ? new Segment(from, to, segment.Height, segment.SquareEnds, segment.Room)
                        : new Segment(from, to, Mathf.Max(segment.Height, runBehind.WallHeight), squareEnds: false, segment.Room, shared: true));
                    split = true;
                    runStart = i;
                    runBehind = next;
                }
                if (!split) marked.Add(segment);
            }
            Segments.Clear();
            Segments.AddRange(marked);
        }

        // A segment running along tile edges, as its first corner, its unit step and how many edges long.
        private static bool TryGridSteps(Segment segment, out Vector2Int start, out Vector2Int step, out int length)
        {
            start = Vector2Int.RoundToInt(segment.From);
            Vector2Int end = Vector2Int.RoundToInt(segment.To);
            step = default;
            length = 0;
            if ((segment.From - start).sqrMagnitude > Epsilon * Epsilon || (segment.To - end).sqrMagnitude > Epsilon * Epsilon) return false;
            Vector2Int along = end - start;
            if ((along.x != 0) == (along.y != 0)) return false;
            length = Mathf.Abs(along.x + along.y);
            step = along / length;
            return true;
        }

        // Whether `edge` lies on the segment's line, and where its two ends fall along it (in tiles from `from`).
        private static bool TryAlong(Vector2 from, Vector2 to, (Vector2 from, Vector2 to) edge, out float a, out float b)
        {
            a = b = 0f;
            Vector2 along = to - from;
            float length = along.magnitude;
            if (length < Epsilon) return false;
            Vector2 dir = along / length;
            Vector2 p = edge.from - from, q = edge.to - from;
            if (Mathf.Abs(p.x * dir.y - p.y * dir.x) > Epsilon || Mathf.Abs(q.x * dir.y - q.y * dir.x) > Epsilon) return false;
            a = Vector2.Dot(p, dir);
            b = Vector2.Dot(q, dir);
            return true;
        }


        private void AddTileEdgeRuns(LevelLayout layout, float corridorHeight, Dictionary<Vector2Int, (Vector2Int, Vector2Int)> bends,
                                     System.Func<Vector2Int, Vector2Int, bool> opens)
        {
            // Keyed by room too (null = corridor), so each run belongs to one room.
            var edges = new Dictionary<(int side, int line, float height, LevelRoom room), List<int>>();
            foreach (Vector2Int t in layout.WalkableTiles)
            {
                LevelRoom room = layout.RoomAt(t);
                if (room?.Outline != null) continue;
                // A corridor climbing to a raised doorway stands its walls over its own floor.
                float height = room != null ? room.WallHeight : layout.CorridorTop(t, corridorHeight);
                bool isBend = bends.TryGetValue(t, out var cut);

                for (int side = 0; side < GridNeighbours.Four.Length; side++)
                {
                    Vector2Int dir = GridNeighbours.Four[side];
                    if (opens(t, t + dir)) continue;
                    // A keep is its own wall, from the ground to the floor on top of it (LevelKeep).
                    if (layout.KeepAt(t + dir) != null) continue;
                    if (isBend && (dir == cut.Item1 || dir == cut.Item2)) continue;

                    bool alongY = dir.x != 0;
                    var key = (side, alongY ? t.x : t.y, height, room);
                    if (!edges.TryGetValue(key, out List<int> positions)) edges[key] = positions = new List<int>();
                    positions.Add(alongY ? t.y : t.x);
                }
            }

            foreach (var ((side, line, height, room), positions) in edges)
            {
                positions.Sort();
                int runStart = positions[0];
                for (int i = 1; i <= positions.Count; i++)
                {
                    if (i < positions.Count && positions[i] == positions[i - 1] + 1) continue;
                    AddEdgeRun(GridNeighbours.Four[side], line, runStart, positions[i - 1], height, room);
                    if (i < positions.Count) runStart = positions[i];
                }
            }
        }

        // The outer edge of tiles first..last on one line, travelling with the floor on the left.
        private void AddEdgeRun(Vector2Int side, int line, int first, int last, float height, LevelRoom room)
        {
            Vector2 from, to;
            if (side == Vector2Int.down)       { from = new(first, line);       to = new(last + 1, line); }
            else if (side == Vector2Int.right) { from = new(line + 1, first);   to = new(line + 1, last + 1); }
            else if (side == Vector2Int.up)    { from = new(last + 1, line + 1); to = new(first, line + 1); }
            else                               { from = new(line, last + 1);    to = new(line, first); }
            Segments.Add(new Segment(from, to, height, squareEnds: true, room));
        }

    }
}
