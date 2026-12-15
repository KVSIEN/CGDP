using CGD.Algorithms;
using UnityEngine;

namespace CGD.Level
{
    // How rolling ground is coloured, as weights the ground mesh carries in its vertex colours for
    // its shader (CGD/Level/Ground Blend): heather in red, rock in green, earth in blue, the rest grass.
    // Worked out where the land is known rather than painted: rock on steep faces (a cliff's) and
    // on the highest ground (the mountains' tops), earth along the paths (tiles kept as walkway),
    // heather up the hillsides, broken up by a noise so no band runs straight.
    public static class GroundBlend
    {
        // Tiles across a patch of the noise that breaks the bands up.
        private const float PatchSize = 3f;
        private static readonly INoise2D Patches = new SimplexNoise(7);

        // Weights at a point (tile units) whose surface faces `normal`, at `level` (fractional) in a
        // room whose ground rises to `highest`.
        public static Color At(RoomStructure structure, Vector2 point, Vector3 normal, float level, int highest)
        {
            float patch = Patches.Sample(point.x / PatchSize, point.y / PatchSize) * 0.5f;
            float height = highest > 0 ? level / highest : 0f;
            float slope = 1f - Mathf.Clamp01(normal.y);

            float rock = Mathf.Max(Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.12f, 0.3f, slope)),
                                   Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.7f, 0.95f, height + patch * 0.25f)));
            float earth = PathAt(structure, point) * (1f - rock);
            float heather = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.3f, 0.55f, height + patch * 0.35f)) * (1f - rock) * (1f - earth);
            return new Color(heather, rock, earth, 0f);
        }

        // A cliff's face: bare rock.
        public static Color Face => new(0f, 1f, 0f, 0f);

        // How much a point is on a path: the share of walkway among the four tile middles round it,
        // blended between them, firmed up so a path has an edge.
        private static float PathAt(RoomStructure structure, Vector2 point)
        {
            float fx = point.x - 0.5f, fy = point.y - 0.5f;
            int x = Mathf.FloorToInt(fx), y = Mathf.FloorToInt(fy);
            float tx = fx - x, ty = fy - y;
            float Walked(int column, int row) => structure.Has(new Vector2Int(column, row), RoomTileTags.Walkway) ? 1f : 0f;
            float share = Mathf.Lerp(Mathf.Lerp(Walked(x, y), Walked(x + 1, y), tx), Mathf.Lerp(Walked(x, y + 1), Walked(x + 1, y + 1), tx), ty);
            return Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.3f, 0.7f, share));
        }
    }
}
