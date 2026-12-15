using System.Collections.Generic;
using CGD.Algorithms;
using UnityEngine;

namespace CGD.Level
{
    // Whether a planned prop's solid colliders, at their true turn, reach into anything built in
    // the room: its walls (straight, slanted or inner), a 45° wall, a pillar, a ledge guard, a
    // flight of stairs or the face of a floor on another level. Points are sampled across each
    // collider's box seen from above, so a prop turned 45° is read by its real outline, not the
    // square round it. Planning keeps props on free tiles of one level and off the walls beside
    // them (PropWallClearance); this checks the result against everything at once.
    internal static class PropObstruction
    {
        // How deep a prop may reach into a wall before it shows, in tiles: the clearance stands
        // props a little inside the thickness of an inner wall, and 6 cm is never seen.
        private const float Tolerance = 0.02f;
        // Inner and 45° walls: 0.3 m thick on a 3 m tile.
        private const float WallHalf = 0.05f;
        // The room's own slanted walls, measured from their floor side (PropWallClearance).
        private const float SlantHalf = PropWallClearance.WallHalfThickness;
        // A ledge's half wall stands 0.2 m into the higher tile (a railing a little less).
        private const float GuardDepth = PropWallClearance.GuardDepth;
        // Between sample points, in tiles (about 20 cm).
        private const float Spacing = 0.07f;

        // What the prop reaches into ("a ledge guard at (3, 4)"), or null when it stands clear.
        // A decoration has no colliders to collide with. `boxes` is scratch space.
        public static string Find(RoomStructure structure, PlannedProp prop, List<Vector2[]> boxes)
        {
            if (prop.Decor || !PropReach.TryGetFootprints(prop.Prefab, prop.Yaw, prop.Stretch, boxes)) return null;

            Vector2Int home = HomeOf(structure, prop);
            if (!structure.Contains(home)) return null;
            int level = structure.LevelOf(home);
            // Hundreds of points are sampled, each against every pillar and wall: only those near
            // enough to reach a point are worth asking about.
            var near = new Nearby(structure, SampledArea(prop, boxes));

            foreach (Vector2[] box in boxes)
            {
                Vector2 origin = prop.Position + box[0] / PropWallClearance.TileMetres;
                Vector2 across = (box[1] - box[0]) / PropWallClearance.TileMetres;
                Vector2 deep = (box[2] - box[0]) / PropWallClearance.TileMetres;
                int stepsAcross = Mathf.Max(1, Mathf.CeilToInt(across.magnitude / Spacing));
                int stepsDeep = Mathf.Max(1, Mathf.CeilToInt(deep.magnitude / Spacing));
                for (int i = 0; i <= stepsAcross; i++)
                    for (int j = 0; j <= stepsDeep; j++)
                    {
                        Vector2 point = origin + across * ((float)i / stepsAcross) + deep * ((float)j / stepsDeep);
                        string hit = HitAt(structure, near, point, level);
                        if (hit != null) return hit;
                    }
            }
            return null;
        }

        // The tile the prop stands on: under its middle, else the first of the tiles it claimed.
        private static Vector2Int HomeOf(RoomStructure structure, PlannedProp prop)
        {
            var under = new Vector2Int(Mathf.FloorToInt(prop.Position.x), Mathf.FloorToInt(prop.Position.y));
            return structure.Contains(under) || prop.Tiles.width == 0 ? under : prop.Tiles.min;
        }

        // The rectangle every sample point of the prop's boxes falls in, in tiles.
        private static Rect SampledArea(PlannedProp prop, List<Vector2[]> boxes)
        {
            Vector2 min = Vector2.positiveInfinity, max = Vector2.negativeInfinity;
            foreach (Vector2[] box in boxes)
            {
                Vector2 origin = prop.Position + box[0] / PropWallClearance.TileMetres;
                Vector2 across = (box[1] - box[0]) / PropWallClearance.TileMetres;
                Vector2 deep = (box[2] - box[0]) / PropWallClearance.TileMetres;
                foreach (Vector2 corner in new[] { origin, origin + across, origin + deep, origin + across + deep })
                {
                    min = Vector2.Min(min, corner);
                    max = Vector2.Max(max, corner);
                }
            }
            // A hair wider, so no point rounded past a corner is left out.
            return Rect.MinMaxRect(min.x - 1e-3f, min.y - 1e-3f, max.x + 1e-3f, max.y + 1e-3f);
        }

        private static string HitAt(RoomStructure structure, Nearby near, Vector2 point, int level)
        {
            var tile = new Vector2Int(Mathf.FloorToInt(point.x), Mathf.FloorToInt(point.y));
            if (Depth(point, tile) > Tolerance)
            {
                if (!structure.Contains(tile)) return $"the room's wall at {tile}";
                if (structure.TryGetStairs(tile, out _)) return $"a flight of stairs at {tile}";
                if (structure.LevelOf(tile) != level) return $"the edge of a floor on another level at {tile}";
            }

            foreach (Vector2Int side in GridNeighbours.Four)
            {
                Vector2Int next = tile + side;
                if (!structure.Contains(next)) continue;
                float toEdge = ToEdge(point, tile, side);
                if (structure.IsPartitioned(tile, next) && toEdge < WallHalf - Tolerance) return $"an inner wall at {tile}";
                if (structure.LevelOf(tile) > structure.LevelOf(next) && structure.GuardOn(tile, next) != LedgeGuard.None
                    && toEdge < GuardDepth - Tolerance)
                    return $"a ledge guard at {tile}";
            }

            if (near.Diagonals.Count > 0)
            {
                foreach (Vector2Int step in GridNeighbours.Eight)
                    if (TryDiagonalNear(near, tile + step, point, out Vector2Int at)) return $"a 45° wall at {at}";
                if (TryDiagonalNear(near, tile, point, out Vector2Int own)) return $"a 45° wall at {own}";
            }

            foreach (var (from, to) in near.SlantedWalls)
            {
                Vector2 along = to - from;
                float length = along.magnitude;
                Vector2 dir = along / length, inward = new(-dir.y, dir.x);
                float position = Vector2.Dot(point - from, dir), side = Vector2.Dot(point - from, inward);
                // Beside the wall's run, on its floor side but inside its thickness, or just beyond it.
                if (position > 0f && position < length && side > -1f && side < SlantHalf - Tolerance) return $"a slanted wall near {tile}";
            }

            foreach (StructurePillar pillar in near.Pillars)
            {
                float half = HalfOf(pillar);
                Vector2 off = point - pillar.Position;
                if (Mathf.Abs(off.x) < half && Mathf.Abs(off.y) < half) return $"a pillar at {Vector2Int.FloorToInt(pillar.Position)}";
            }
            return null;
        }

        // RoomStructure.TryGetDiagonal over the walls near the prop: the first standing on `tile`.
        private static bool TryDiagonalNear(Nearby near, Vector2Int tile, Vector2 point, out Vector2Int at)
        {
            at = tile;
            foreach (DiagonalWall wall in near.Diagonals)
                if (wall.Tile == tile) return ToSegment(point, wall.From, wall.To) < WallHalf - Tolerance;
            return false;
        }

        // How far from its middle a point is inside a pillar, along either axis, in tiles.
        private static float HalfOf(StructurePillar pillar) => pillar.Width / PropWallClearance.TileMetres * 0.5f - Tolerance;

        // The pillars, slanted walls and 45° walls of a room that could reach a point in `area`,
        // in the room's own order, so the first one a point hits is the one it always hit.
        private sealed class Nearby
        {
            public readonly List<StructurePillar> Pillars = new();
            public readonly List<(Vector2 from, Vector2 to)> SlantedWalls = new();
            public readonly List<DiagonalWall> Diagonals = new();

            public Nearby(RoomStructure structure, Rect area)
            {
                foreach (StructurePillar pillar in structure.Pillars)
                {
                    float half = HalfOf(pillar);
                    if (half > 0f && area.Overlaps(new Rect(pillar.Position - Vector2.one * half, Vector2.one * half * 2f))) Pillars.Add(pillar);
                }
                foreach (var (from, to) in structure.SlantedWalls)
                    if (area.Overlaps(SlantReach(from, to))) SlantedWalls.Add((from, to));
                // A 45° wall is checked from its own tile and the eight round it.
                var tiles = Rect.MinMaxRect(area.xMin - 2f, area.yMin - 2f, area.xMax + 2f, area.yMax + 2f);
                foreach (DiagonalWall wall in structure.Diagonals)
                    if (tiles.Contains(wall.Tile)) Diagonals.Add(wall);
            }

            // Round where HitAt finds a point in a slanted wall: along its run, from a tile out on
            // its floor side to its thickness behind it.
            private static Rect SlantReach(Vector2 from, Vector2 to)
            {
                Vector2 along = to - from;
                Vector2 dir = along.normalized, inward = new(-dir.y, dir.x);
                Vector2 near = inward * -1f, far = inward * SlantHalf;
                Vector2 min = Vector2.Min(Vector2.Min(from + near, from + far), Vector2.Min(to + near, to + far));
                Vector2 max = Vector2.Max(Vector2.Max(from + near, from + far), Vector2.Max(to + near, to + far));
                return Rect.MinMaxRect(min.x - 1e-3f, min.y - 1e-3f, max.x + 1e-3f, max.y + 1e-3f);
            }
        }

        // How far inside `tile` the point lies (0 on its border).
        private static float Depth(Vector2 point, Vector2Int tile) =>
            Mathf.Min(Mathf.Min(point.x - tile.x, tile.x + 1 - point.x), Mathf.Min(point.y - tile.y, tile.y + 1 - point.y));

        // Distance from the point to the tile's border on `side`.
        private static float ToEdge(Vector2 point, Vector2Int tile, Vector2Int side) =>
            side.x > 0 ? tile.x + 1 - point.x : side.x < 0 ? point.x - tile.x : side.y > 0 ? tile.y + 1 - point.y : point.y - tile.y;

        private static float ToSegment(Vector2 point, Vector2 from, Vector2 to)
        {
            Vector2 along = to - from;
            float t = Mathf.Clamp01(Vector2.Dot(point - from, along) / along.sqrMagnitude);
            return Vector2.Distance(point, from + along * t);
        }
    }
}
