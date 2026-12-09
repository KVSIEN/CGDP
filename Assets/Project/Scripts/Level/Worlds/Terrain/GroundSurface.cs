using UnityEngine;

namespace CGD.Level
{
    // The smooth surface of a room's rolling ground (RoomStructure.HasGround): each tile's level
    // at its centre, blended straight between centres, so the land slopes from one level to the
    // next instead of stepping. Anything stood at a tile's centre stands exactly on it, as the
    // planners expect; between centres the ground runs on smoothly. Next to a wall or a doorway,
    // where a neighbour is no floor of the room, the tile's own level carries on to the edge.
    public static class GroundSurface
    {
        // The ground's level (fractional) at a point in tile units (tile corners are whole numbers).
        public static float LevelAt(RoomStructure structure, Vector2 point)
        {
            var home = new Vector2Int(Mathf.FloorToInt(point.x), Mathf.FloorToInt(point.y));
            float fx = point.x - 0.5f, fy = point.y - 0.5f;
            int x = Mathf.FloorToInt(fx), y = Mathf.FloorToInt(fy);
            float tx = fx - x, ty = fy - y;

            float Level(int column, int row)
            {
                var tile = new Vector2Int(column, row);
                return structure.LevelOf(structure.Contains(tile) ? tile : home);
            }

            float bottom = Mathf.Lerp(Level(x, y), Level(x + 1, y), tx);
            float top = Mathf.Lerp(Level(x, y + 1), Level(x + 1, y + 1), tx);
            return Mathf.Lerp(bottom, top, ty);
        }
    }
}
