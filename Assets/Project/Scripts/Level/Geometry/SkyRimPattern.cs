using CGD.Algorithms;
using UnityEngine;

namespace CGD.Level
{
    // The lowest band of a world's sky dome breaking up, so the sky gives the ship away: the band
    // is cut into shards (a Voronoi pattern that wraps once round the dome), seams of light run
    // between them, and toward the rim more and more shards have fallen away, showing the hull
    // plating behind; the shards still up are a shade off the sky round them, as a projection
    // that doesn't quite meet itself. Above the band the sky is untouched.
    //
    // Plain C# over the dome's texture coordinates (SkyDomeShape: around 0 to 1, elevation 0 at the
    // rim to 1 at the crown), so SkyDomeBuilder draws it into the dome's texture with no shader.
    public sealed class SkyRimPattern
    {
        // Shards once round the dome, and rows of them up the band.
        private const int Across = 28, Up = 3;
        // Seam width, in shard widths, at the rim; it thins to nothing at the band's top.
        private const float SeamWidth = 0.06f;
        // Plating panels once round the dome, and up the band.
        private const int PanelsAcross = 96, PanelsUp = 6;

        private readonly float _band;
        private readonly uint _seed;

        // `band`: the share of the dome's height, from the rim, that breaks up (0 = none).
        public SkyRimPattern(float band, int seed)
        {
            _band = Mathf.Clamp01(band);
            _seed = unchecked((uint)seed);
        }

        public float Band => _band;

        // What shows at a point: `sky` (the sky's own colour there), the `hull` behind it, or a `seam`.
        public Color ColourAt(float around, float elevation, Color sky, Color hull, Color seam)
        {
            if (_band <= 0f || elevation >= _band) return sky;

            float up = elevation / _band;
            float x = Mathf.Repeat(around, 1f) * Across, y = up * Up;
            Nearest(x, y, out Vector2Int cell, out float edge);

            if (edge < SeamWidth * (1f - up)) return seam;
            // Shards fall more often the nearer the rim they hang.
            float fallen = Mathf.Pow(1f - (cell.y + 0.5f) / Up, 1.5f) * 0.75f;
            if (CoordinateHash.Value01(cell.x, cell.y, _seed) < fallen) return Plating(around, up, hull);
            return Color.Lerp(sky, hull, 0.06f + 0.08f * CoordinateHash.Value01(cell.x, cell.y, _seed + 1));
        }

        // The hull's plates: its colour, a little darker along the joins between panels.
        private static Color Plating(float around, float up, Color hull)
        {
            float u = Mathf.Repeat(around * PanelsAcross, 1f), v = Mathf.Repeat(up * PanelsUp, 1f);
            bool join = u < 0.06f || v < 0.08f;
            return join ? hull * 0.6f : hull;
        }

        // The shard a point is in, and how far it is from the next shard's edge (the gap between
        // the nearest and second nearest shard point), in shard widths.
        private void Nearest(float x, float y, out Vector2Int cell, out float edge)
        {
            int cx = Mathf.FloorToInt(x), cy = Mathf.FloorToInt(y);
            float first = float.MaxValue, second = float.MaxValue;
            cell = default;
            for (int dy = -1; dy <= 1; dy++)
                for (int dx = -1; dx <= 1; dx++)
                {
                    int column = cx + dx, row = cy + dy;
                    if (row < 0 || row >= Up) continue;
                    // Wrapped round, so the last shards meet the first.
                    int wrapped = ((column % Across) + Across) % Across;
                    var point = new Vector2(column + CoordinateHash.Value01(wrapped, row, _seed + 2), row + CoordinateHash.Value01(wrapped, row, _seed + 3));
                    float distance = Vector2.Distance(new Vector2(x, y), point);
                    if (distance < first)
                    {
                        second = first;
                        first = distance;
                        cell = new Vector2Int(wrapped, row);
                    }
                    else if (distance < second) second = distance;
                }
            edge = second - first;
        }
    }
}
