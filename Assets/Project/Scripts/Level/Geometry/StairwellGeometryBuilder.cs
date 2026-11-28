using UnityEngine;

namespace CGD.Level
{
    // A stairwell's flights and the walls closing its shaft between the decks, built with the
    // deck at its foot (from that deck's view of the layout, LevelLayout.ViewOf). The flights
    // climb the shaft's length from the LowerEntry end to the UpperEntry end, DeckHeight in all,
    // one flight per tile across its width; the walls stand round the shaft from the corridor's
    // wall height up to the upper deck's floor, so the climb never looks into the space between
    // the decks. Neither deck builds floor over the shaft, nor the lower one a ceiling.
    public sealed class StairwellGeometryBuilder
    {
        private const float StairThickness = 0.2f;
        // The stairs prefab is made for a tile this wide.
        private const float KitTileMetres = 3f;

        private readonly LevelBuildSettings _settings;
        private readonly LevelLayout _layout;

        public StairwellGeometryBuilder(LevelBuildSettings settings, LevelLayout layout)
        {
            _settings = settings;
            _layout   = layout;
        }

        public void Build(LevelStairwell stairwell, BoxMeshBuilder stairs, BoxMeshBuilder walls, Transform parent)
        {
            Vector2Int up = Up(stairwell);
            RectInt shaft = stairwell.Shaft;
            int length = up.x != 0 ? shaft.width : shaft.height;
            float rise = _layout.DeckHeight / length;
            float low = _layout.DeckBase(stairwell.LowerDeck);

            foreach (Vector2Int tile in shaft.allPositionsWithin)
                AddFlight(tile, up, low + StepOf(shaft, up, tile) * rise, rise, stairs, parent);
            AddShaftWalls(shaft, low + _settings.WallHeight, low + _layout.DeckHeight, walls);
        }

        // The way the stairs climb: from the lower entry's end toward the upper entry's.
        private static Vector2Int Up(LevelStairwell stairwell)
        {
            Vector2Int d = stairwell.UpperEntry - stairwell.LowerEntry;
            return Mathf.Abs(d.x) >= Mathf.Abs(d.y) ? new Vector2Int(d.x >= 0 ? 1 : -1, 0) : new Vector2Int(0, d.y >= 0 ? 1 : -1);
        }

        // How many tiles up the shaft from its low end a tile stands.
        private static int StepOf(RectInt shaft, Vector2Int up, Vector2Int tile)
        {
            if (up.x > 0) return tile.x - shaft.xMin;
            if (up.x < 0) return shaft.xMax - 1 - tile.x;
            if (up.y > 0) return tile.y - shaft.yMin;
            return shaft.yMax - 1 - tile.y;
        }

        // One tile's flight from `foot` metres up `rise`: the stairs prefab where the build has one
        // (made for a 3 m tile and a 1 m climb, so scaled to both), else a ramp.
        private void AddFlight(Vector2Int tile, Vector2Int up, float foot, float rise, BoxMeshBuilder stairs, Transform parent)
        {
            float size = _layout.TileSize;
            var forward = new Vector3(up.x, 0f, up.y);
            Vector3 origin = _layout.TileToLocal(tile) + Vector3.up * foot;

            if (_settings.StairsPrefab != null)
            {
                GameObject placed = Object.Instantiate(_settings.StairsPrefab, parent.TransformPoint(origin), parent.rotation * Quaternion.LookRotation(forward), parent);
                placed.transform.localScale = Vector3.Scale(placed.transform.localScale, new Vector3(size / KitTileMetres, rise, size / KitTileMetres));
                return;
            }

            Quaternion slope = Quaternion.LookRotation(forward) * Quaternion.Euler(-Mathf.Atan2(rise, size) * Mathf.Rad2Deg, 0f, 0f);
            Vector3 middle = origin + Vector3.up * (rise * 0.5f) - slope * Vector3.up * (StairThickness * 0.5f);
            stairs.AddBox(middle, new Vector3(size, StairThickness, Mathf.Sqrt(size * size + rise * rise)), slope);
        }

        // A wall just outside each side of the shaft, from `bottom` to `top` metres, its ends
        // overlapping at the corners.
        private void AddShaftWalls(RectInt shaft, float bottom, float top, BoxMeshBuilder walls)
        {
            if (top - bottom <= 0.01f) return;

            float tile = _layout.TileSize, thick = _settings.WallThickness, height = top - bottom, middle = (bottom + top) * 0.5f;
            float xMin = shaft.xMin * tile, xMax = shaft.xMax * tile, yMin = shaft.yMin * tile, yMax = shaft.yMax * tile;
            float midX = (xMin + xMax) * 0.5f, midY = (yMin + yMax) * 0.5f;
            var acrossX = new Vector3(xMax - xMin + thick * 2f, height, thick);
            var acrossY = new Vector3(thick, height, yMax - yMin + thick * 2f);

            walls.AddBox(new Vector3(midX, middle, yMin - thick * 0.5f), acrossX);
            walls.AddBox(new Vector3(midX, middle, yMax + thick * 0.5f), acrossX);
            walls.AddBox(new Vector3(xMin - thick * 0.5f, middle, midY), acrossY);
            walls.AddBox(new Vector3(xMax + thick * 0.5f, middle, midY), acrossY);
        }
    }
}
