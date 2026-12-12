using System.Collections.Generic;
using CGD.Core;
using UnityEngine;

namespace CGD.Level
{
    // Where a ScatterPatch's clusters stand on its rectangle: one in each cell of an even grid
    // sized to the density, set at a random point in its cell, so the patch is filled to its edges
    // without bare holes or clumps. Plain C#.
    public static class ScatterPatchLayout
    {
        // Points across a `size` (metres) rectangle centred on the origin, kept `inset` metres in
        // from its edges, about `density` to a square metre.
        public static List<Vector2> Points(Vector2 size, float density, float inset, RandomStream random)
        {
            var points = new List<Vector2>();
            var inner = new Vector2(Mathf.Max(0f, size.x - 2f * inset), Mathf.Max(0f, size.y - 2f * inset));
            if (density <= 0f) return points;

            float spacing = 1f / Mathf.Sqrt(density);
            int across = Mathf.Max(1, Mathf.RoundToInt(inner.x / spacing));
            int along  = Mathf.Max(1, Mathf.RoundToInt(inner.y / spacing));
            var cell = new Vector2(inner.x / across, inner.y / along);
            Vector2 corner = -inner * 0.5f;
            for (int x = 0; x < across; x++)
                for (int y = 0; y < along; y++)
                    points.Add(corner + new Vector2((x + random.Value) * cell.x, (y + random.Value) * cell.y));
            return points;
        }
    }
}
