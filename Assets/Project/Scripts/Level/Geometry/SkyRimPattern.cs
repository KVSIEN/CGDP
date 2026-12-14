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

        // What shows at a point of the band.
        private enum Piece { Sky, Shard, Seam, Plating }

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
            switch (PieceAt(around, elevation, out Vector2Int cell))
            {
                case Piece.Seam:    return seam;
                case Piece.Plating: return Plating(around, elevation / _band, hull);
                case Piece.Shard:   return Color.Lerp(sky, hull, 0.06f + 0.08f * CoordinateHash.Value01(cell.x, cell.y, _seed + 1));
                default:            return sky;
            }
        }

        // Whether the ship itself shows at a point (a seam, or plating where a shard has fallen)
        // rather than the projected sky: what is projected with the sky, a vista, isn't drawn there.
        public bool ShowsShip(float around, float elevation)
        {
            Piece piece = PieceAt(around, elevation, out _);
            return piece == Piece.Seam || piece == Piece.Plating;
        }

        private Piece PieceAt(float around, float elevation, out Vector2Int cell)
        {
            cell = default;
            if (_band <= 0f || elevation >= _band) return Piece.Sky;

            float up = elevation / _band;
            float x = Mathf.Repeat(around, 1f) * Across, y = up * Up;
            Nearest(x, y, out cell, out float edge);

            if (edge < SeamWidth * (1f - up)) return Piece.Seam;
            // Shards fall more often the nearer the rim they hang.
            float fallen = Mathf.Pow(1f - (cell.y + 0.5f) / Up, 1.5f) * 0.75f;
            return CoordinateHash.Value01(cell.x, cell.y, _seed) < fallen ? Piece.Plating : Piece.Shard;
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
