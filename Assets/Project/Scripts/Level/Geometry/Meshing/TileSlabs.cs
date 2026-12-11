using System.Collections.Generic;
using UnityEngine;

namespace CGD.Level
{
    // Gathers one-tile slabs (a floor tile, a ceiling tile) and lays them as few boxes as it can:
    // neighbouring tiles going to the same builder, from the same bottom to the same top, are
    // merged into rectangles (greedy meshing). A room's floor is then a handful of boxes rather
    // than one per tile, without the sides buried between tiles. A rectangle never crosses a
    // builder's chunk edge, nor joins two rooms' tiles (ChunkGrid), so the chunks stay as they
    // would be tile by tile.
    public sealed class TileSlabs
    {
        private readonly LevelLayout _layout;
        // Tiles by the builder, chunk and span they go to; groups in the order first used, so a
        // build's boxes always come out in the same order.
        private readonly Dictionary<(BoxMeshBuilder Builder, ChunkKey Chunk, float Bottom, float Top), HashSet<Vector2Int>> _groups = new();
        private readonly List<(BoxMeshBuilder Builder, ChunkKey Chunk, float Bottom, float Top)> _order = new();

        // `layout` places the tiles (LevelLayout.TileToLocal).
        public TileSlabs(LevelLayout layout) => _layout = layout;

        // A slab over `tile` from `bottom` to `top` metres, for `builder` and its current owner.
        public void Add(BoxMeshBuilder builder, Vector2Int tile, float bottom, float top)
        {
            if (top - bottom <= 0f) return;

            var key = (builder, builder.KeyOf(_layout.TileToLocal(tile)), bottom, top);
            if (!_groups.TryGetValue(key, out HashSet<Vector2Int> tiles))
            {
                _groups[key] = tiles = new HashSet<Vector2Int>();
                _order.Add(key);
            }
            tiles.Add(tile);
        }

        // Adds the merged boxes to their builders and starts afresh.
        public void Build()
        {
            foreach (var key in _order)
                using (key.Builder.OwnedBy(key.Chunk.Room))
                    foreach (RectInt rect in Rectangles(_groups[key]))
                        AddBox(key.Builder, rect, key.Bottom, key.Top);
            _groups.Clear();
            _order.Clear();
        }

        // Covers `tiles` with rectangles, each as wide as it can go along its row, then as deep as
        // the rows above allow at that width.
        private static List<RectInt> Rectangles(HashSet<Vector2Int> tiles)
        {
            var sorted = new List<Vector2Int>(tiles);
            sorted.Sort((a, b) => a.y != b.y ? a.y.CompareTo(b.y) : a.x.CompareTo(b.x));

            var rects = new List<RectInt>();
            var free = new HashSet<Vector2Int>(tiles);
            foreach (Vector2Int start in sorted)
            {
                if (!free.Contains(start)) continue;

                int width = 1;
                while (free.Contains(start + new Vector2Int(width, 0))) width++;
                int depth = 1;
                while (RowIsFree(free, start.x, start.y + depth, width)) depth++;

                var rect = new RectInt(start.x, start.y, width, depth);
                foreach (Vector2Int tile in rect.allPositionsWithin) free.Remove(tile);
                rects.Add(rect);
            }
            return rects;
        }

        private static bool RowIsFree(HashSet<Vector2Int> free, int fromX, int y, int width)
        {
            for (int x = fromX; x < fromX + width; x++)
                if (!free.Contains(new Vector2Int(x, y))) return false;
            return true;
        }

        private void AddBox(BoxMeshBuilder builder, RectInt rect, float bottom, float top)
        {
            float tile = _layout.TileSize;
            Vector3 middle = (_layout.TileToLocal(rect.min) + _layout.TileToLocal(rect.max - Vector2Int.one)) * 0.5f;
            builder.AddBox(middle + Vector3.up * ((bottom + top) * 0.5f),
                           new Vector3(rect.width * tile, top - bottom, rect.height * tile));
        }
    }
}
