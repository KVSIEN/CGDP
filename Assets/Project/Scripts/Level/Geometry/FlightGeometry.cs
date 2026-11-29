using UnityEngine;

namespace CGD.Level
{
    // One tile's flight of stairs outside a room (a stairwell's, a corridor's climbing to a raised
    // doorway): the settings' stairs prefab where the build has one, made for a 3 m tile and a
    // 1 m climb and so scaled to both, else a ramp the tile's full width. A room's own flights are
    // ElevationGeometryBuilder's (a narrower ramp, rails on a deck's).
    internal static class FlightGeometry
    {
        private const float StairThickness = 0.2f;
        // The stairs prefab is made for a tile this wide.
        private const float KitTileMetres = 3f;

        // Climbing `rise` metres from `foot` (metres up) across `tile` toward `up`.
        public static void Add(LevelLayout layout, LevelBuildSettings settings, Vector2Int tile, Vector2Int up, float foot, float rise,
                               BoxMeshBuilder stairs, Transform parent)
        {
            float size = layout.TileSize;
            var forward = new Vector3(up.x, 0f, up.y);
            Vector3 origin = layout.TileToLocal(tile) + Vector3.up * foot;

            if (settings.StairsPrefab != null)
            {
                GameObject placed = Object.Instantiate(settings.StairsPrefab, parent.TransformPoint(origin), parent.rotation * Quaternion.LookRotation(forward), parent);
                placed.transform.localScale = Vector3.Scale(placed.transform.localScale, new Vector3(size / KitTileMetres, rise, size / KitTileMetres));
                return;
            }

            Quaternion slope = Quaternion.LookRotation(forward) * Quaternion.Euler(-Mathf.Atan2(rise, size) * Mathf.Rad2Deg, 0f, 0f);
            Vector3 middle = origin + Vector3.up * (rise * 0.5f) - slope * Vector3.up * (StairThickness * 0.5f);
            stairs.AddBox(middle, new Vector3(size, StairThickness, Mathf.Sqrt(size * size + rise * rise)), slope);
        }
    }
}
