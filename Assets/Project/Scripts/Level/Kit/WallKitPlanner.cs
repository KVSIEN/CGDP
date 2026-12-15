using System.Collections.Generic;
using UnityEngine;

namespace CGD.Level
{
    // Turns a LevelWallPlan into kit pieces: straight runs get the straight piece repeated
    // (as many whole pieces as fit, stretched to close the gap), walls off the grid
    // (bevels, curves) one angled piece each, a post wherever walls meet at a real corner
    // or a wall ends (a doorway's jambs), and a frame on every doorway. Each wall wears the kit
    // WallKitChoice gives it; walls whose kit is null get nothing. A room's half of a wall shared
    // with the room behind it (Segment.Shared) is its piece at half depth, moved onto the room's
    // own floor, back to back with the other room's half. A wall with another kit on its outside
    // (a keep room's) is built the same way: its own kit's half facing the floor, the outside
    // kit's half turned to face out, back to back within the wall's thickness.
    public static class WallKitPlanner
    {
        public static List<WallKitPlacement> Plan(LevelLayout layout, LevelWallPlan walls, WallKitChoice kits, float wallThickness)
        {
            var placements = new List<WallKitPlacement>();
            float tile = layout.TileSize;

            foreach (LevelWallPlan.Segment segment in walls.Segments)
            {
                WallKit inside = kits.Inside(segment), outside = kits.Outside(segment);
                if (outside != null)
                {
                    if (inside != null) AddWall(placements, inside, segment, tile, wallThickness, WallHalf.Inner);
                    AddWall(placements, outside, segment, tile, wallThickness, WallHalf.Outer);
                }
                else if (inside != null)
                    AddWall(placements, inside, segment, tile, wallThickness, segment.Shared ? WallHalf.Shared : WallHalf.Whole);
            }

            AddPosts(placements, walls, kits, tile, wallThickness);

            foreach (LevelDoorway doorway in layout.Doorways)
            {
                WallKit kit = kits.For(doorway.Room);
                if (kit == null || kit.DoorFrame == null || doorway.IsThreshold) continue;

                Vector3 outward = LevelLayout.DoorwayOutward(doorway);
                placements.Add(new WallKitPlacement(kit.DoorFrame, layout.DoorwayMiddle(doorway), Quaternion.LookRotation(outward),
                                                    new Vector3(doorway.Width, 1f, 1f)));
            }
            return placements;
        }

        // Which part of the wall's thickness a piece fills. The whole wall stands just outside its
        // line; a shared half just inside it, on the room's own floor; the inner and outer halves
        // of a wall dressed differently on each face split the whole wall's thickness between them.
        private enum WallHalf { Whole, Shared, Inner, Outer }

        private static void AddWall(List<WallKitPlacement> placements, WallKit kit, LevelWallPlan.Segment segment, float tile,
                                    float wallThickness, WallHalf half)
        {
            Vector3 from = ToLocal(segment.From, tile), to = ToLocal(segment.To, tile);
            Vector3 along = to - from;
            float length = along.magnitude;
            if (length < 0.01f) return;

            bool onGrid = Mathf.Abs(along.x) < 0.001f || Mathf.Abs(along.z) < 0.001f;
            GameObject prefab = onGrid ? kit.Straight : kit.Angled;
            if (prefab == null) return;

            int count = onGrid ? Mathf.Max(1, Mathf.RoundToInt(length / kit.PieceLength)) : 1;
            Vector3 dir = along / length;
            Quaternion rotation = Facing(dir);
            Vector3 toFloor = rotation * Vector3.forward;
            var scale = new Vector3(length / count / kit.PieceLength, segment.Height / kit.PieceHeight, half == WallHalf.Whole ? 1f : 0.5f);

            if (half == WallHalf.Outer)
            {
                // Turned to face out, its origin at the far end of its stretch and on the wall's outer face.
                Quaternion outward = Facing(-dir);
                Vector3 face = -toFloor * wallThickness;
                for (int i = 0; i < count; i++)
                    placements.Add(new WallKitPlacement(prefab, from + face + along * ((float)(i + 1) / count), outward, scale));
                return;
            }

            Vector3 inward = half == WallHalf.Shared ? toFloor * (wallThickness * 0.5f) : Vector3.zero;
            for (int i = 0; i < count; i++)
                placements.Add(new WallKitPlacement(prefab, from + inward + along * ((float)i / count), rotation, scale));
        }

        // A post where a wall ends (nothing continues from it) or turns by at least the
        // kit's PostMinAngle. Points are matched on a millimetre grid. Where the wall wears
        // another kit outside, that kit's post stands at the outer corner too.
        private static void AddPosts(List<WallKitPlacement> placements, LevelWallPlan walls, WallKitChoice kits, float tile, float wallThickness)
        {
            var ends = new Dictionary<Vector2Int, List<(LevelWallPlan.Segment segment, bool atStart)>>();
            foreach (LevelWallPlan.Segment segment in walls.Segments)
            {
                Add(ends, segment.From, (segment, true));
                Add(ends, segment.To, (segment, false));
            }

            foreach (var (_, meeting) in ends)
            {
                LevelWallPlan.Segment first = meeting[0].segment;
                WallKit inside = kits.Inside(first), outside = kits.Outside(first);
                if (meeting.Count == 2 && Turn(meeting) < MinPostAngle(inside, outside)) continue;

                Vector2 point = meeting[0].atStart ? first.From : first.To;
                float height = 0f;
                Vector3 away = Vector3.zero;
                foreach (var (segment, _) in meeting)
                {
                    height = Mathf.Max(height, segment.Height);
                    away -= Facing(Direction(segment, tile)) * Vector3.forward;
                }
                Quaternion facing = Facing(Direction(first, tile));
                if (inside?.Post != null)
                    placements.Add(new WallKitPlacement(inside.Post, ToLocal(point, tile), facing, new Vector3(1f, height / inside.PieceHeight, 1f)));
                if (outside?.Post != null)
                    placements.Add(new WallKitPlacement(outside.Post, ToLocal(point, tile) + away * (wallThickness * 0.5f), facing,
                                                        new Vector3(1f, height / outside.PieceHeight, 1f)));
            }
        }

        // The gentlest turn either kit of a corner puts a post on (no kit with a post: none).
        private static float MinPostAngle(WallKit inside, WallKit outside)
        {
            float angle = float.MaxValue;
            if (inside?.Post != null) angle = inside.PostMinAngle;
            if (outside?.Post != null) angle = Mathf.Min(angle, outside.PostMinAngle);
            return angle;
        }

        private static void Add(Dictionary<Vector2Int, List<(LevelWallPlan.Segment, bool)>> ends, Vector2 point,
                                (LevelWallPlan.Segment, bool) end)
        {
            var key = Vector2Int.RoundToInt(point * 1000f);
            if (!ends.TryGetValue(key, out var list)) ends[key] = list = new List<(LevelWallPlan.Segment, bool)>(2);
            list.Add(end);
        }

        // Degrees between the wall arriving at a point and the one leaving it.
        private static float Turn(List<(LevelWallPlan.Segment segment, bool atStart)> meeting)
        {
            Vector2 a = meeting[0].segment.To - meeting[0].segment.From;
            Vector2 b = meeting[1].segment.To - meeting[1].segment.From;
            return Vector2.Angle(a, b);
        }

        private static Vector3 Direction(LevelWallPlan.Segment segment, float tile) =>
            (ToLocal(segment.To, tile) - ToLocal(segment.From, tile)).normalized;

        // +X along the wall, +Z toward the floor (the wall plan keeps the floor on the left).
        private static Quaternion Facing(Vector3 along) =>
            Quaternion.LookRotation(new Vector3(-along.z, 0f, along.x), Vector3.up);

        private static Vector3 ToLocal(Vector2 tilePoint, float tile) => new(tilePoint.x * tile, 0f, tilePoint.y * tile);
    }
}
