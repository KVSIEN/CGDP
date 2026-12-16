using UnityEngine;

namespace CGD.Combat
{
    // Whether scenery hides a body from a point: the one cover rule blasts (AreaHits) and hit
    // shapes (ShapeHits) share. A body is looked at from the point at up to five spots: its nearest
    // point, the middle, the top and the two sides as seen from the point. One clear line is
    // enough, so a head over a low wall or a shoulder round a corner is still reached; only a body
    // wholly behind cover is spared. Only scenery is cover (Scenery.IsSolid): characters,
    // breakables and loose physics objects never shield anyone. A wall within CoverGrace of the
    // point doesn't count either, so a body pressed against a wall or in a doorway's edge is still reached.
    // One instance per caller, reused every query, so checking allocates nothing.
    public sealed class CoverCheck
    {
        private const float CoverGrace = 0.25f;
        // Side and top points sit this share of the way out from the body's middle, inside its outline.
        private const float EdgeReach = 0.8f;

        private readonly RaycastHit[] _rays = new RaycastHit[16];

        private Vector3   _from;
        private LayerMask _mask;

        // False without a mask: nothing is cover and every body is exposed.
        public bool IsActive => _mask.value != 0;

        // `mask`: what blocks the line (nothing = it reaches through walls).
        public void Begin(Vector3 from, LayerMask mask)
        {
            _from = from;
            _mask = mask;
        }

        // Nearest point first: most targets in the open are settled by that one line.
        public bool IsExposed(Vector3 nearest, Bounds body)
        {
            if (!IsActive || IsClear(nearest) || IsClear(body.center)) return true;

            Vector3 toBody = body.center - _from;
            toBody.y = 0f;
            Vector3 side = toBody.sqrMagnitude > 0.0001f ? Vector3.Cross(Vector3.up, toBody).normalized : Vector3.right;
            Vector3 extents = body.extents;
            float halfWidth = (Mathf.Abs(side.x) * extents.x + Mathf.Abs(side.z) * extents.z) * EdgeReach;

            return IsClear(body.center + Vector3.up * (extents.y * EdgeReach))
                || IsClear(body.center + side * halfWidth)
                || IsClear(body.center - side * halfWidth);
        }

        private bool IsClear(Vector3 point)
        {
            Vector3 line = point - _from;
            float length = line.magnitude;
            if (length <= CoverGrace) return true;

            int count = Physics.RaycastNonAlloc(_from, line / length, _rays, length - CoverGrace, _mask,
                                                QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
                if (Scenery.IsSolid(_rays[i].collider)) return false;
            return true;
        }
    }
}
