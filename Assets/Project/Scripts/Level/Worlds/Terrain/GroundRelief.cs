using UnityEngine;

namespace CGD.Level
{
    // Detail finer than rolling ground's whole levels: an offset in metres at every point of a
    // lattice PerTile samples to a tile (the ground mesh's 1 m grid on 3 m tiles), blended between
    // them. Kept small (well under half a level), so a tile still reads as the level it is to every
    // planner; the mesh, the NavMesh baked from it and whatever stands on the ground follow it.
    // Immutable, so a copied structure shares it.
    public sealed class GroundRelief
    {
        public const int PerTile = 3;

        private readonly RectInt _bounds;
        private readonly float[] _offsets;
        private readonly int _columns, _rows;

        // `offsets`: row-major over the lattice of (bounds.width * PerTile + 1) × (bounds.height * PerTile + 1) points.
        public GroundRelief(RectInt bounds, float[] offsets)
        {
            _bounds  = bounds;
            _columns = ColumnsOf(bounds);
            _rows    = RowsOf(bounds);
            if (offsets.Length != _columns * _rows) throw new System.ArgumentException("One offset per lattice point.", nameof(offsets));
            _offsets = (float[])offsets.Clone();
            foreach (float offset in _offsets) Largest = Mathf.Max(Largest, Mathf.Abs(offset));
        }

        public static int ColumnsOf(RectInt bounds) => bounds.width * PerTile + 1;
        public static int RowsOf(RectInt bounds) => bounds.height * PerTile + 1;

        // Where a lattice point is, in tile units (tile corners are whole numbers).
        public static Vector2 PointOf(RectInt bounds, int column, int row) =>
            new(bounds.xMin + (float)column / PerTile, bounds.yMin + (float)row / PerTile);

        // The largest offset either way, in metres.
        public float Largest { get; }

        // The offset at a point in tile units, blended from the lattice points round it (clamped to the room's bounds).
        public float OffsetAt(Vector2 point)
        {
            float x = Mathf.Clamp((point.x - _bounds.xMin) * PerTile, 0f, _columns - 1);
            float y = Mathf.Clamp((point.y - _bounds.yMin) * PerTile, 0f, _rows - 1);
            int cx = Mathf.Min((int)x, _columns - 2), cy = Mathf.Min((int)y, _rows - 2);
            float u = x - cx, v = y - cy;
            int i = cy * _columns + cx;
            float bottom = Mathf.Lerp(_offsets[i], _offsets[i + 1], u);
            float top = Mathf.Lerp(_offsets[i + _columns], _offsets[i + _columns + 1], u);
            return Mathf.Lerp(bottom, top, v);
        }
    }
}
