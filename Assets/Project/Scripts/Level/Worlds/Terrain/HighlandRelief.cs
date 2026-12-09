using CGD.Algorithms;
using CGD.Core;
using UnityEngine;

namespace CGD.Level
{
    // A highland's detail finer than its whole levels (GroundRelief): the shaped heights the levels
    // were rounded from, roughened by a fine noise and then carved by rain (HydraulicErosion) on the
    // ground mesh's own 1 m lattice. Only the small scale of that is kept: each point less the
    // average round it (a tile across), so the land's broad shape stays the levels' and the relief
    // is its bumps, gullies and silt. It is eased toward ± Max Relief rather than cut off there, and
    // faded out over the ground that must stay even: the plateaus, the doorways' ground and the paths.
    // Plain C#, deterministic for a seed.
    public static class HighlandRelief
    {
        // Tiles from the nearest even tile's middle over which the relief fades in.
        private const float FadeStart = 0.6f, FadeEnd = 1.6f;
        // Lattice points either way the average is taken over: a tile across.
        private const int AverageReach = GroundRelief.PerTile / 2 + 1;

        // `shaped`: heights per tile in levels before rounding; `even`: tiles kept even (both
        // row-major over the bounds).
        public static GroundRelief Build(HighlandShape shape, RectInt bounds, float[] shaped, bool[] even, int seed)
        {
            int columns = GroundRelief.ColumnsOf(bounds), rows = GroundRelief.RowsOf(bounds);
            var land = new float[columns * rows];
            INoise2D detail = new FractalNoise(new SimplexNoise(seed), 3);
            for (int row = 0; row < rows; row++)
                for (int column = 0; column < columns; column++)
                {
                    Vector2 point = GroundRelief.PointOf(bounds, column, row);
                    float roughness = detail.Sample(point.x / shape.DetailSize, point.y / shape.DetailSize) * shape.DetailHeight;
                    land[row * columns + column] = Blend(i => shaped[i], bounds, point) + roughness;
                }
            HydraulicErosion.Apply(land, columns, rows, shape.Rain, new RandomStream(new Seed((ulong)(uint)seed)));

            float[] fade = Fade(bounds, even, columns, rows);
            float[] average = Average(land, columns, rows, AverageReach);
            var offsets = new float[land.Length];
            float most = shape.MaxRelief;
            for (int i = 0; i < land.Length; i++)
                offsets[i] = most > 0f ? most * Tanh((land[i] - average[i]) * RoomElevation.StepHeight / most) * fade[i] : 0f;
            return new GroundRelief(bounds, offsets);
        }

        // A per-tile value at a point, blended straight between tile middles (clamped at the bounds).
        private static float Blend(System.Func<int, float> value, RectInt bounds, Vector2 point)
        {
            float fx = Mathf.Clamp(point.x - bounds.xMin - 0.5f, 0f, bounds.width - 1);
            float fy = Mathf.Clamp(point.y - bounds.yMin - 0.5f, 0f, bounds.height - 1);
            int x = Mathf.Min((int)fx, bounds.width - 2), y = Mathf.Min((int)fy, bounds.height - 2);
            if (bounds.width < 2) x = 0;
            if (bounds.height < 2) y = 0;
            int x1 = Mathf.Min(x + 1, bounds.width - 1), y1 = Mathf.Min(y + 1, bounds.height - 1);
            float tx = fx - x, ty = fy - y;
            float bottom = Mathf.Lerp(value(y * bounds.width + x), value(y * bounds.width + x1), tx);
            float top = Mathf.Lerp(value(y1 * bounds.width + x), value(y1 * bounds.width + x1), tx);
            return Mathf.Lerp(bottom, top, ty);
        }

        private static float Tanh(float x)
        {
            float e = Mathf.Exp(2f * Mathf.Clamp(x, -10f, 10f));
            return (e - 1f) / (e + 1f);
        }

        // The mean of each point and those within `reach` of it either way (a box, cut at the edges):
        // a pass along the rows, then one down the columns.
        private static float[] Average(float[] values, int columns, int rows, int reach)
        {
            var across = new float[values.Length];
            for (int row = 0; row < rows; row++)
                for (int column = 0; column < columns; column++)
                {
                    float sum = 0f;
                    int count = 0;
                    for (int c = Mathf.Max(0, column - reach); c <= Mathf.Min(columns - 1, column + reach); c++, count++) sum += values[row * columns + c];
                    across[row * columns + column] = sum / count;
                }
            var result = new float[values.Length];
            for (int row = 0; row < rows; row++)
                for (int column = 0; column < columns; column++)
                {
                    float sum = 0f;
                    int count = 0;
                    for (int r = Mathf.Max(0, row - reach); r <= Mathf.Min(rows - 1, row + reach); r++, count++) sum += across[r * columns + column];
                    result[row * columns + column] = sum / count;
                }
            return result;
        }

        // 0 near an even tile, rising to 1 a tile and a half from its middle.
        private static float[] Fade(RectInt bounds, bool[] even, int columns, int rows)
        {
            var fade = new float[columns * rows];
            int reach = Mathf.CeilToInt(FadeEnd);
            for (int row = 0; row < rows; row++)
                for (int column = 0; column < columns; column++)
                {
                    Vector2 point = GroundRelief.PointOf(bounds, column, row) - bounds.min;
                    float nearest = float.MaxValue;
                    int tx = Mathf.FloorToInt(point.x), ty = Mathf.FloorToInt(point.y);
                    for (int y = ty - reach; y <= ty + reach; y++)
                        for (int x = tx - reach; x <= tx + reach; x++)
                        {
                            if (x < 0 || y < 0 || x >= bounds.width || y >= bounds.height || !even[y * bounds.width + x]) continue;
                            nearest = Mathf.Min(nearest, Vector2.Distance(point, new Vector2(x + 0.5f, y + 0.5f)));
                        }
                    fade[row * columns + column] = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(FadeStart, FadeEnd, nearest));
                }
            return fade;
        }
    }
}
