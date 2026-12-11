using UnityEngine;
using CGD.Algorithms;

namespace CGD.Level
{
    // A vista layer's ridgeline when it has no silhouette of its own (VistaLayer): fractal noise
    // sampled round a circle, so the ridge comes back to where it started with no seam however far
    // round the player looks, and the same seed always gives the same hills. Heights are shares of
    // the layer's height, from its Floor (the lowest saddle) to 1.
    public static class VistaRidge
    {
        public const int Width = 1024, TextureHeight = 128;

        // The ridge's height at `columns` points evenly round the ring, column 0 at angle 0.
        public static float[] Heights(VistaLayer layer, int columns = Width)
        {
            var noise = new FractalNoise(new ValueNoise(layer.Seed), octaves: 5, persistence: layer.Roughness);
            // A circle whose circumference holds about `Peaks` noise features.
            float radius = layer.Peaks / (2f * Mathf.PI);
            var heights = new float[columns];
            for (int x = 0; x < columns; x++)
            {
                float angle = 2f * Mathf.PI * x / columns;
                float n = noise.Sample(Mathf.Cos(angle) * radius, Mathf.Sin(angle) * radius) * 0.5f + 0.5f;
                heights[x] = Mathf.Lerp(layer.Floor, 1f, Mathf.Clamp01(n));
            }
            return heights;
        }

        // The ridge as a strip: solid (alpha 1) up to the ridge, clear above, a pixel of softening
        // on the edge; a little lighter toward the crest, so a range reads as lit from above.
        public static Texture2D ToTexture(VistaLayer layer)
        {
            float[] heights = Heights(layer);
            var texture = new Texture2D(Width, TextureHeight, TextureFormat.RGBA32, false)
            {
                name = $"VistaRidge ({layer.Name})",
                wrapModeU = TextureWrapMode.Repeat,
                wrapModeV = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
            };
            var pixels = new Color[Width * TextureHeight];
            for (int y = 0; y < TextureHeight; y++)
            {
                float v = (y + 0.5f) / TextureHeight;
                float shade = Mathf.Lerp(0.8f, 1f, v);
                for (int x = 0; x < Width; x++)
                {
                    float alpha = Mathf.Clamp01((heights[x] - v) * TextureHeight + 0.5f);
                    pixels[y * Width + x] = new Color(shade, shade, shade, alpha);
                }
            }
            texture.SetPixels(pixels);
            texture.Apply(false, true);
            return texture;
        }
    }
}
