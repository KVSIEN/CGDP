using System.Collections.Generic;
using CGD.Algorithms;
using UnityEngine;

namespace CGD.Level
{
    // A highland's ground, one height per tile in floor levels, shaped to serve its skeleton
    // (HighlandSkeleton):
    //   1. Base shape: rolling hills (fractal noise) and, rising toward the room's edge, a ring of
    //      ridged mountains, both warped by another noise so they don't read as noise. The ring
    //      bounds the land and hides where the sky meets the walls.
    //   2. Stamps: a flat plateau under each site at its own height, flat ground at level 0 round
    //      each doorway, and each path eased from one end's height to the other's.
    //   3. Weathering: a few passes of thermal erosion soften the ridges.
    //   4. Levels: rounded to whole levels within what the room allows, then held so no tile
    //      stands more than a level above a neighbour: every step of the land is a slope one can
    //      walk. The plateaus and the doorways' ground are flattened again after that, lower if
    //      they must, until both hold.
    //   5. Detail: what the rounding took away comes back as relief finer than a level
    //      (HighlandRelief), carved by rain, kept off the plateaus, the doorways and the paths.
    // Plain C#, deterministic for a seed.
    public sealed class HighlandHeights
    {
        private const int MostSettles = 8;

        private readonly HighlandShape _shape;
        private readonly RectInt _bounds;
        private readonly System.Func<Vector2Int, bool> _inside;
        private readonly int _columns, _rows;

        public HighlandHeights(HighlandShape shape, RectInt bounds, System.Func<Vector2Int, bool> inside)
        {
            _shape   = shape;
            _bounds  = bounds;
            _inside  = inside;
            _columns = bounds.width;
            _rows    = bounds.height;
        }

        // The land: levels per tile and the relief over them. `plateauRadius`: tiles of flat ground
        // round a site's centre; `doorRadius`, round a doorway's tile.
        public HighlandLand Build(HighlandSkeleton skeleton, int seed, int highestLevel, int plateauRadius, int doorRadius)
        {
            float[] heights = BaseShape(seed);
            var flats = new List<(List<int> tiles, float level)>();
            for (int i = 0; i < skeleton.Nodes.Count; i++)
            {
                bool door = i < skeleton.EntranceCount;
                List<int> tiles = Disc(skeleton.Nodes[i], door ? doorRadius : plateauRadius);
                float level = door ? 0f : Mathf.Clamp(heights[IndexOf(skeleton.Nodes[i])], 0f, highestLevel);
                flats.Add((tiles, level));
                foreach (int tile in tiles) heights[tile] = level;
            }
            foreach ((int a, int b) in skeleton.Paths) EasePath(heights, skeleton.Nodes[a], skeleton.Nodes[b]);
            ThermalErosion.Apply(heights, _columns, _rows, _shape.Talus, _shape.ErosionPasses);
            int[] levels = Levels(heights, flats, highestLevel);

            bool[] even = Even(skeleton, flats);
            GroundRelief relief = HighlandRelief.Build(_shape, _bounds, heights, even, seed + 4);
            return new HighlandLand(levels, relief);
        }

        // The tiles kept even under the relief: the flats and the paths.
        private bool[] Even(HighlandSkeleton skeleton, List<(List<int> tiles, float level)> flats)
        {
            var even = new bool[_columns * _rows];
            foreach ((List<int> tiles, float _) in flats)
                foreach (int tile in tiles) even[tile] = true;
            foreach ((int a, int b) in skeleton.Paths)
                foreach (Vector2Int tile in GridLine.Between(skeleton.Nodes[a], skeleton.Nodes[b]))
                    if (_inside(tile)) even[IndexOf(tile)] = true;
            return even;
        }

        public int IndexOf(Vector2Int tile) => (tile.y - _bounds.yMin) * _columns + (tile.x - _bounds.xMin);

        private float[] BaseShape(int seed)
        {
            INoise2D hills = new DomainWarpNoise(new FractalNoise(new SimplexNoise(seed), _shape.Octaves),
                                                 new SimplexNoise(seed + 1), _shape.Warp / _shape.HillSize);
            INoise2D ridges = new DomainWarpNoise(new FractalNoise(new SimplexNoise(seed + 2), 3, mode: FractalMode.Ridged),
                                                  new SimplexNoise(seed + 3), _shape.Warp / _shape.RidgeSize);
            float[] edge = DistanceToEdge();
            var heights = new float[_columns * _rows];
            for (int row = 0; row < _rows; row++)
                for (int column = 0; column < _columns; column++)
                {
                    int index = row * _columns + column;
                    float hill = Unit(hills.Sample(column / _shape.HillSize, row / _shape.HillSize)) * _shape.HillHeight;
                    // The mask rises from nothing at its reach to all at the wall, eased so the foothills start gently.
                    float mask = Mathf.SmoothStep(0f, 1f, 1f - Mathf.Clamp01((edge[index] - 1f) / _shape.MountainReach));
                    float ridge = Unit(ridges.Sample(column / _shape.RidgeSize, row / _shape.RidgeSize));
                    heights[index] = hill + mask * _shape.MountainHeight * (0.5f + 0.5f * ridge);
                }
            return heights;
        }

        private static float Unit(float noise) => Mathf.Clamp01(noise * 0.5f + 0.5f);

        // Tiles from each tile to the nearest tile outside the room (1 beside a wall), diagonals as √2.
        private float[] DistanceToEdge()
        {
            int columns = _columns + 2, rows = _rows + 2;
            var distance = new float[columns * rows];
            for (int row = 0; row < rows; row++)
                for (int column = 0; column < columns; column++)
                {
                    var tile = new Vector2Int(_bounds.xMin + column - 1, _bounds.yMin + row - 1);
                    distance[row * columns + column] = _inside(tile) ? float.MaxValue : 0f;
                }
            GridSlopeLimit.Apply(distance, columns, rows, 1f);

            var inner = new float[_columns * _rows];
            for (int row = 0; row < _rows; row++)
                for (int column = 0; column < _columns; column++)
                    inner[row * _columns + column] = distance[(row + 1) * columns + column + 1];
            return inner;
        }

        // The tiles of the room within `radius` of `centre`.
        private List<int> Disc(Vector2Int centre, int radius)
        {
            var tiles = new List<int>();
            for (int y = centre.y - radius; y <= centre.y + radius; y++)
                for (int x = centre.x - radius; x <= centre.x + radius; x++)
                {
                    var tile = new Vector2Int(x, y);
                    if ((tile - centre).sqrMagnitude <= radius * radius + radius && _inside(tile)) tiles.Add(IndexOf(tile));
                }
            return tiles;
        }

        // The path's tiles (a straight line between its ends) eased from one end's height to the other's.
        private void EasePath(float[] heights, Vector2Int from, Vector2Int to)
        {
            float start = heights[IndexOf(from)], end = heights[IndexOf(to)];
            List<Vector2Int> line = GridLine.Between(from, to);
            for (int i = 0; i < line.Count; i++)
            {
                if (!_inside(line[i])) continue;
                float along = line.Count > 1 ? (float)i / (line.Count - 1) : 0f;
                int index = IndexOf(line[i]);
                heights[index] = Mathf.Lerp(heights[index], Mathf.Lerp(start, end, along), 0.75f);
            }
        }

        // Whole levels no more than one apart, the flats flat (on their level, or lower if the
        // ground round them can't climb to it).
        private int[] Levels(float[] heights, List<(List<int> tiles, float level)> flats, int highestLevel)
        {
            var levels = new float[heights.Length];
            for (int i = 0; i < heights.Length; i++)
                levels[i] = Mathf.Clamp(Mathf.Round(heights[i]), 0f, highestLevel);

            for (int settle = 0; settle < MostSettles; settle++)
            {
                HoldToOneLevel(levels);
                bool flat = true;
                foreach ((List<int> tiles, float _) in flats)
                {
                    float lowest = float.MaxValue;
                    foreach (int tile in tiles) lowest = Mathf.Min(lowest, levels[tile]);
                    foreach (int tile in tiles)
                    {
                        if (levels[tile] == lowest) continue;
                        levels[tile] = lowest;
                        flat = false;
                    }
                }
                if (flat) break;
            }
            // Walkable ground comes first: a flat that couldn't settle is left a little uneven.
            HoldToOneLevel(levels);

            var result = new int[levels.Length];
            for (int row = 0; row < _rows; row++)
                for (int column = 0; column < _columns; column++)
                {
                    int index = row * _columns + column;
                    result[index] = _inside(new Vector2Int(_bounds.xMin + column, _bounds.yMin + row)) ? (int)levels[index] : 0;
                }
            return result;
        }

        // Lowers whole levels until none stands more than one above a side neighbour (a diagonal
        // neighbour one and a bit, so never two). Only ever lowers: level 0 stays where it is.
        private void HoldToOneLevel(float[] levels)
        {
            for (int pass = 0; pass < MostSettles; pass++)
            {
                GridSlopeLimit.Apply(levels, _columns, _rows, 1f);
                bool whole = true;
                for (int i = 0; i < levels.Length; i++)
                {
                    float floor = Mathf.Floor(levels[i] + 1e-4f);
                    if (floor != levels[i]) whole = false;
                    levels[i] = floor;
                }
                if (whole) return;
            }
        }
    }
}
