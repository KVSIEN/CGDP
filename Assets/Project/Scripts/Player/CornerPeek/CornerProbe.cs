using UnityEngine;

namespace CGD.Player
{
    // Finds corners with raycasts from the upright eye along the level view.
    //
    // A corner on one side is a near wall facing the player on the crosshair, or a few degrees
    // to the other side of it, while a ray from where the leaned eye would be, pointing the
    // same way, carries on well past that wall. A wall the player runs alongside doesn't count
    // — it doesn't face them — and neither does a flat wall straight ahead, which blocks the
    // leaned ray too.
    //
    // Only fixed scenery shapes a corner: an enemy or a rolling crate in front isn't a wall
    // to peek past, and one standing just round the corner doesn't hide the open side. The
    // room beside the eye counts everything, so the lean never pushes the eye into anything.
    public sealed class CornerProbe : ICornerProbe
    {
        private readonly CornerPeekTuning    _tuning;
        private readonly SelfIgnoringRaycast _rays;

        public CornerProbe(CornerPeekTuning tuning, SelfIgnoringRaycast rays)
        {
            _tuning = tuning;
            _rays   = rays;
        }

        public CornerSample Sample(Vector3 eye, float yaw, bool lookForCorners)
        {
            Quaternion heading = Quaternion.Euler(0f, yaw, 0f);
            Vector3 forward = heading * Vector3.forward;
            Vector3 right   = heading * Vector3.right;

            float gapLeft  = Gap(eye, -right);
            float gapRight = Gap(eye, right);
            bool cornerLeft  = lookForCorners && IsCorner(eye, forward, right, -1, gapLeft);
            bool cornerRight = lookForCorners && IsCorner(eye, forward, right,  1, gapRight);
            return new CornerSample(right, gapLeft, gapRight, cornerLeft, cornerRight);
        }

        private bool IsCorner(Vector3 eye, Vector3 forward, Vector3 right, int side, float gap)
        {
            float room = Mathf.Min(_tuning.LeanDistance, gap - _tuning.WallPadding);
            if (room < _tuning.LeanDistance * _tuning.MinRoom) return false;

            Vector3 beside = Quaternion.AngleAxis(-side * _tuning.EdgeAngle, Vector3.up) * forward;
            float wall = Mathf.Min(FacingWallDistance(eye, forward), FacingWallDistance(eye, beside));
            if (wall > _tuning.Range) return false;

            return !_rays.CastScenery(eye + right * (side * room), forward, wall + _tuning.OpenMargin, out _);
        }

        // How far ahead scenery that faces the player is, or infinity when there's none in range.
        private float FacingWallDistance(Vector3 eye, Vector3 direction)
        {
            if (!_rays.CastScenery(eye, direction, _tuning.Range, out RaycastHit hit)) return Mathf.Infinity;
            return Vector3.Dot(hit.normal, -direction) >= _tuning.FacingMin ? hit.distance : Mathf.Infinity;
        }

        // Looks one padding further than a full lean, so the lean can ease back before it's needed.
        private float Gap(Vector3 eye, Vector3 direction)
        {
            float reach = _tuning.LeanDistance + _tuning.WallPadding;
            return _rays.Cast(eye, direction, reach, out RaycastHit hit) ? hit.distance : Mathf.Infinity;
        }
    }
}
