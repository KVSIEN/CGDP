using System.Collections.Generic;
using UnityEngine;

namespace CGD.Enemies
{
    // The ground an enemy calls home: one or more floor-plan rectangles (a room's bounds, or
    // the bounds of every room of a faction's territory), kept in the level's own space so a
    // moved or turned level carries them along. On a level of stacked decks each rectangle also
    // has the heights it covers (its deck's storey), so the room under or over it isn't home.
    // Pure geometry — what the enemy does about leaving it is the faction's TerritoryDoctrine and
    // EnemyRouting.
    public sealed class HomeZone
    {
        private static readonly Vector2 AnyHeight = new(float.NegativeInfinity, float.PositiveInfinity);

        private readonly Rect[]    _areas;
        // Per area, the heights it covers in the level's space (x: bottom, y: top).
        private readonly Vector2[] _heights;
        private readonly Transform _space;

        // `heightsInSpace`: each area's bottom and top (x, y) in the space; null = any height.
        public HomeZone(IReadOnlyList<Rect> areasInSpace, Transform space, IReadOnlyList<Vector2> heightsInSpace = null)
        {
            _areas   = new Rect[areasInSpace.Count];
            _heights = new Vector2[areasInSpace.Count];
            for (int i = 0; i < _areas.Length; i++)
            {
                _areas[i]   = areasInSpace[i];
                _heights[i] = heightsInSpace != null ? heightsInSpace[i] : AnyHeight;
            }
            _space = space;
        }

        // Metres from the nearest area to the point on the floor plan (0 while inside one).
        public float DistanceOutside(Vector3 point) => DistanceOutside(_space.InverseTransformPoint(point), out _);

        public bool Contains(Vector3 point) => DistanceOutside(point) <= 0f;

        // The point itself while it is within `margin` of the zone, otherwise the nearest spot
        // that is.
        public Vector3 Clamp(Vector3 point, float margin)
        {
            Vector3 local = _space.InverseTransformPoint(point);
            if (DistanceOutside(local, out int nearest) <= margin) return point;

            Rect area = _areas[nearest];
            local.x = Mathf.Clamp(local.x, area.xMin - margin, area.xMax + margin);
            local.z = Mathf.Clamp(local.z, area.yMin - margin, area.yMax + margin);
            local.y = Mathf.Clamp(local.y, _heights[nearest].x, _heights[nearest].y);
            return _space.TransformPoint(local);
        }

        private float DistanceOutside(Vector3 local, out int nearest)
        {
            float best = float.MaxValue;
            nearest = 0;
            for (int i = 0; i < _areas.Length; i++)
            {
                Rect area = _areas[i];
                float dx = Mathf.Max(area.xMin - local.x, 0f, local.x - area.xMax);
                float dz = Mathf.Max(area.yMin - local.z, 0f, local.z - area.yMax);
                float dy = Mathf.Max(_heights[i].x - local.y, 0f, local.y - _heights[i].y);
                float distance = Mathf.Sqrt(dx * dx + dy * dy + dz * dz);
                if (distance >= best) continue;
                best    = distance;
                nearest = i;
            }
            return best;
        }
    }
}
