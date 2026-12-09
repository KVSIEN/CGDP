using UnityEngine;

namespace CGD.Algorithms
{
    // Thermal erosion: loose ground sliding down slopes too steep for it to rest on, as scree
    // gathers at the foot of a cliff.
    //
    // How it works: each pass looks at every sample and its four side neighbours. Wherever the
    // drop to a neighbour is more than `talus` (the steepest the ground rests at), a share of the
    // excess slides down to it, split among the lower neighbours by how far each lies below the
    // limit. All moves are worked out from the grid as it stood at the start of the pass and
    // applied together, so the result doesn't depend on the order samples are visited, and no
    // ground is made or lost. A few passes soften sharp peaks and knife-edged ridges into slopes
    // with skirts of debris below them.
    //
    // Why it's useful: noise-made terrain looks like noise; a few passes of this make it look
    // weathered. It is cheap on a small grid, deterministic, and never raises the highest sample
    // or lowers the lowest. (Hydraulic erosion, water carving gullies, is the other classic.)
    public static class ThermalErosion
    {
        // `rate`: the share (0..1) of each excess moved in one pass; 0.5 settles quickly without overshoot.
        public static void Apply(float[] heights, int columns, int rows, float talus, int passes, float rate = 0.5f)
        {
            var moved = new float[heights.Length];
            for (int pass = 0; pass < passes; pass++)
            {
                System.Array.Clear(moved, 0, moved.Length);
                for (int row = 0; row < rows; row++)
                    for (int column = 0; column < columns; column++)
                        Spill(heights, moved, columns, rows, column, row, talus, rate);
                for (int i = 0; i < heights.Length; i++) heights[i] += moved[i];
            }
        }

        private static void Spill(float[] heights, float[] moved, int columns, int rows, int column, int row, float talus, float rate)
        {
            int index = row * columns + column;
            float height = heights[index], total = 0f, steepest = 0f;
            foreach (Vector2Int step in GridNeighbours.Four)
            {
                int c = column + step.x, r = row + step.y;
                if (c < 0 || r < 0 || c >= columns || r >= rows) continue;
                float excess = height - heights[r * columns + c] - talus;
                if (excess <= 0f) continue;
                total += excess;
                steepest = Mathf.Max(steepest, excess);
            }
            if (total <= 0f) return;

            // Half the steepest excess at most leaves, so the sample never ends below a neighbour it fed.
            float leaving = steepest * rate * 0.5f;
            moved[index] -= leaving;
            foreach (Vector2Int step in GridNeighbours.Four)
            {
                int c = column + step.x, r = row + step.y;
                if (c < 0 || r < 0 || c >= columns || r >= rows) continue;
                float excess = height - heights[r * columns + c] - talus;
                if (excess > 0f) moved[r * columns + c] += leaving * excess / total;
            }
        }
    }
}
