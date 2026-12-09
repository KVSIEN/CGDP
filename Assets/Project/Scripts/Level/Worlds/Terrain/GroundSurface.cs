using UnityEngine;

namespace CGD.Level
{
    // The surface of a room's rolling ground (RoomStructure.HasGround): each tile's level at its
    // centre, blended straight between centres, so the land slopes from one level to the next
    // instead of stepping, plus its relief (GroundRelief) where it has one. Anything stood at a
    // tile's centre stands on its level, give or take the relief, as the planners expect.
    //
    // The blend is worked out from a home tile: a neighbour that is no ground of the room (a wall,
    // a doorway, the floor of a pocket of another world) or that stands more than a level from
    // home (across a cliff) is read as home's own
    // level, so the ground runs flat to the wall and each side of a cliff keeps its own height up to
    // the edge. Two tiles meeting on an edge can then disagree there; GroundMeshBuilder closes the
    // step with a face (the cliff's own face, where it is one).
    public static class GroundSurface
    {
        // The tile a point (in tile units: tile corners are whole numbers) stands in.
        public static Vector2Int HomeOf(Vector2 point) => new(Mathf.FloorToInt(point.x), Mathf.FloorToInt(point.y));

        // The ground's level (fractional) at a point, without the relief.
        public static float LevelAt(RoomStructure structure, Vector2 point) => LevelAt(structure, point, HomeOf(point));

        public static float LevelAt(RoomStructure structure, Vector2 point, Vector2Int home)
        {
            float fx = point.x - 0.5f, fy = point.y - 0.5f;
            int x = Mathf.FloorToInt(fx), y = Mathf.FloorToInt(fy);
            float tx = fx - x, ty = fy - y;
            int own = structure.LevelOf(home);

            float Level(int column, int row)
            {
                var tile = new Vector2Int(column, row);
                if (!structure.IsGround(tile)) return own;
                int level = structure.LevelOf(tile);
                return Mathf.Abs(level - own) > 1 ? own : level;
            }

            float bottom = Mathf.Lerp(Level(x, y), Level(x + 1, y), tx);
            float top = Mathf.Lerp(Level(x, y + 1), Level(x + 1, y + 1), tx);
            return Mathf.Lerp(bottom, top, ty);
        }

        // Metres above the room's level 0 at a point: the blended level and the relief.
        public static float HeightAt(RoomStructure structure, Vector2 point) => HeightAt(structure, point, HomeOf(point));

        public static float HeightAt(RoomStructure structure, Vector2 point, Vector2Int home)
        {
            float height = LevelAt(structure, point, home) * RoomElevation.StepHeight;
            return structure.Relief != null ? height + structure.Relief.OffsetAt(point) : height;
        }
    }
}
