using UnityEngine;
using CGD.Core;

namespace CGD.Algorithms
{
    // Hydraulic erosion: rain running downhill, picking up ground where it speeds up and dropping
    // it where it slows, so gullies are cut into slopes and fans of silt spread at their feet.
    //
    // How it works (droplet erosion, after Hans Theobald Beyer's "Implementation of a method for
    // hydraulic erosion", 2015): each droplet lands at a random spot and runs for a number of steps.
    // At each step it reads the slope under it (bilinear, from the four samples round it), turns
    // toward downhill (keeping some of its old heading: `inertia`), and moves one sample's width.
    // How much sediment it can carry grows with how fast it falls and how much water it holds. Over
    // its capacity, it drops a share of the excess; under it, it takes a share of the shortfall from
    // the ground it left (never more than the drop it just made, so it never digs a hole deeper than
    // the slope). Ground is taken from and given to the four samples round the droplet by their
    // bilinear weights. Water evaporates a little each step; a droplet that runs off the grid or
    // dries up leaves what it carries where it stopped.
    //
    // Why it's useful: thermal erosion softens; this carves. A few thousand droplets over a small
    // heightfield turn smooth noise hills into weathered land with drainage that reads as real.
    // Ground is moved, never made: the total only falls by what droplets carry off the edge.
    // Deterministic for a given random stream.
    public static class HydraulicErosion
    {
        [System.Serializable]
        public struct Settings
        {
            [Tooltip("Droplets per sample of the grid: more carves deeper")]
            [Min(0f)] public float DropletsPerSample;
            [Tooltip("Steps each droplet runs at most")]
            [Min(1)] public int Lifetime;
            [Tooltip("How much of its old heading a droplet keeps each step (0 = always straight downhill)")]
            [Range(0f, 1f)] public float Inertia;
            [Tooltip("Sediment a droplet can carry per unit of fall, speed and water")]
            [Min(0f)] public float Capacity;
            [Tooltip("Share of the shortfall taken from the ground each step")]
            [Range(0f, 1f)] public float ErodeRate;
            [Tooltip("Share of the excess dropped each step")]
            [Range(0f, 1f)] public float DepositRate;
            [Tooltip("Share of the water lost each step")]
            [Range(0f, 1f)] public float Evaporation;

            public static Settings Default => new()
            {
                DropletsPerSample = 1.5f,
                Lifetime = 30,
                Inertia = 0.1f,
                Capacity = 4f,
                ErodeRate = 0.3f,
                DepositRate = 0.3f,
                Evaporation = 0.02f,
            };
        }

        private const float MinCapacity = 0.01f;
        private const float Gravity = 4f;

        public static void Apply(float[] heights, int columns, int rows, Settings settings, RandomStream random)
        {
            if (columns < 2 || rows < 2) return;
            int droplets = Mathf.RoundToInt(settings.DropletsPerSample * columns * rows);
            for (int i = 0; i < droplets; i++)
                Run(heights, columns, rows, settings, random.Range(0f, columns - 1), random.Range(0f, rows - 1));
        }

        private static void Run(float[] heights, int columns, int rows, Settings settings, float x, float y)
        {
            float dirX = 0f, dirY = 0f, speed = 1f, water = 1f, sediment = 0f;
            for (int step = 0; step < settings.Lifetime; step++)
            {
                (float height, float gradX, float gradY) = Sample(heights, columns, x, y);
                dirX = dirX * settings.Inertia - gradX * (1f - settings.Inertia);
                dirY = dirY * settings.Inertia - gradY * (1f - settings.Inertia);
                float length = Mathf.Sqrt(dirX * dirX + dirY * dirY);
                if (length < 1e-6f) break;
                dirX /= length;
                dirY /= length;

                float fromX = x, fromY = y;
                x += dirX;
                y += dirY;
                if (x < 0f || y < 0f || x > columns - 1 || y > rows - 1)
                {
                    // Off the grid: what it carries goes with it.
                    break;
                }

                float fall = Sample(heights, columns, x, y).height - height;
                float capacity = Mathf.Max(-fall * speed * water * settings.Capacity, MinCapacity);
                if (sediment > capacity || fall > 0f)
                {
                    // Uphill, it fills the dip it stopped in (no more than the rise); otherwise drops a share of the excess.
                    float drop = fall > 0f ? Mathf.Min(fall, sediment) : (sediment - capacity) * settings.DepositRate;
                    sediment -= drop;
                    Spread(heights, columns, fromX, fromY, drop);
                }
                else
                {
                    float take = Mathf.Min((capacity - sediment) * settings.ErodeRate, -fall);
                    sediment += take;
                    Spread(heights, columns, fromX, fromY, -take);
                }

                speed = Mathf.Sqrt(Mathf.Max(0f, speed * speed - fall * Gravity));
                water *= 1f - settings.Evaporation;
                if (water < 0.01f) break;
            }
        }

        // The height at a point between samples, and its slope, from the four samples round it.
        private static (float height, float gradX, float gradY) Sample(float[] heights, int columns, float x, float y)
        {
            int cx = Mathf.Min((int)x, columns - 2), cy = (int)y;
            int rows = heights.Length / columns;
            cy = Mathf.Min(cy, rows - 2);
            float u = x - cx, v = y - cy;
            int i = cy * columns + cx;
            float nw = heights[i], ne = heights[i + 1], sw = heights[i + columns], se = heights[i + columns + 1];
            float gradX = (ne - nw) * (1f - v) + (se - sw) * v;
            float gradY = (sw - nw) * (1f - u) + (se - ne) * u;
            float height = nw * (1f - u) * (1f - v) + ne * u * (1f - v) + sw * (1f - u) * v + se * u * v;
            return (height, gradX, gradY);
        }

        // Adds `amount` (negative to take) to the four samples round a point by their bilinear weights.
        private static void Spread(float[] heights, int columns, float x, float y, float amount)
        {
            int rows = heights.Length / columns;
            int cx = Mathf.Min((int)x, columns - 2), cy = Mathf.Min((int)y, rows - 2);
            float u = x - cx, v = y - cy;
            int i = cy * columns + cx;
            heights[i]               += amount * (1f - u) * (1f - v);
            heights[i + 1]           += amount * u * (1f - v);
            heights[i + columns]     += amount * (1f - u) * v;
            heights[i + columns + 1] += amount * u * v;
        }
    }
}
