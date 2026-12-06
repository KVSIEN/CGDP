using UnityEngine;

namespace CGD.Player
{
    // The automatic tactical lean: while aiming with the crosshair on or just beside a nearby
    // wall edge, the eye slides out past the edge toward the open side and the view tilts with
    // it. The shift is real, not cosmetic: shots leave from the leaned eye, so the player can
    // fire around the corner they're peeking.
    //
    // A corner is a near wall facing the player on the crosshair (or a few degrees to one side
    // of it) while a ray from where the leaned eye would be, pointing the same way, carries on
    // well past that wall. A wall the player runs alongside doesn't count — it doesn't face
    // them — and neither does a flat wall straight ahead, which blocks the leaned ray too.
    // Detection always probes from the upright eye, so leaning never feeds back into itself.
    public sealed class CornerPeek
    {
        private readonly PlayerCameraSettings _settings;
        private readonly SelfIgnoringRaycast  _rays;

        private int   _side;      // -1 left, 0 upright, +1 right
        private float _holdTimer;
        private float _lean;      // smoothed, -1 (full left) .. 1 (full right)
        private float _leanVelocity;

        public CornerPeek(PlayerCameraSettings settings, SelfIgnoringRaycast rays)
        {
            _settings = settings;
            _rays     = rays;
        }

        // World-space shift to add to the upright eye.
        public Vector3 EyeOffset { get; private set; }
        // Camera roll in degrees (Euler z): leaning right rolls clockwise.
        public float Roll => -_lean * _settings.PeekRoll;

        public void Tick(Vector3 eye, float yaw, bool aiming, float deltaTime)
        {
            Quaternion facing = Quaternion.Euler(0f, yaw, 0f);
            Vector3 forward = facing * Vector3.forward;
            Vector3 right   = facing * Vector3.right;

            UpdateSide(eye, forward, right, aiming && _settings.PeekEnabled, deltaTime);

            _lean = Mathf.SmoothDamp(_lean, _side, ref _leanVelocity, _settings.PeekSmoothTime, Mathf.Infinity, deltaTime);
            if (_side == 0 && Mathf.Abs(_lean) < 0.001f)
            {
                _lean         = 0f;
                _leanVelocity = 0f;
                EyeOffset     = Vector3.zero;
                return;
            }

            // Re-checked every frame so strafing into a wall mid-lean never pushes the eye into it.
            float side     = Mathf.Sign(_lean);
            float distance = Mathf.Min(Mathf.Abs(_lean) * _settings.PeekLeanDistance, Clearance(eye, right * side));
            EyeOffset = right * (side * distance);
        }

        // Holds the chosen side for a moment after the corner stops qualifying, so a lean
        // doesn't flicker as the crosshair brushes along an edge.
        private void UpdateSide(Vector3 eye, Vector3 forward, Vector3 right, bool active, float deltaTime)
        {
            int found = active ? FindOpenSide(eye, forward, right) : 0;
            if (found != 0)
            {
                _side      = found;
                _holdTimer = _settings.PeekHoldTime;
                return;
            }

            _holdTimer -= deltaTime;
            if (!active || _holdTimer <= 0f) _side = 0;
        }

        private int FindOpenSide(Vector3 eye, Vector3 forward, Vector3 right)
        {
            // Prefer the side already leaned to, so two qualifying sides don't swap back and forth.
            int first = _side != 0 ? _side : 1;
            if (CanPeek(eye, forward, right, first))  return first;
            if (CanPeek(eye, forward, right, -first)) return -first;
            return 0;
        }

        private bool CanPeek(Vector3 eye, Vector3 forward, Vector3 right, int side)
        {
            float lean = Clearance(eye, right * side);
            if (lean < _settings.PeekLeanDistance * _settings.PeekMinRoom) return false;

            // The wall in front: on the crosshair, or just to the far side of it from the lean.
            Vector3 beside = Quaternion.AngleAxis(-side * _settings.PeekEdgeAngle, Vector3.up) * forward;
            float wall = Mathf.Min(FacingWallDistance(eye, forward), FacingWallDistance(eye, beside));
            if (wall > _settings.PeekRange) return false;

            float needed = wall + _settings.PeekOpenMargin;
            return !_rays.Cast(eye + right * (side * lean), forward, needed, out _);
        }

        // How far ahead a wall that faces the player is, or infinity when there's none in range.
        private float FacingWallDistance(Vector3 eye, Vector3 direction)
        {
            if (!_rays.Cast(eye, direction, _settings.PeekRange, out RaycastHit hit)) return Mathf.Infinity;
            return Vector3.Dot(hit.normal, -direction) >= _settings.PeekFacingMin ? hit.distance : Mathf.Infinity;
        }

        // How far the eye can move along `direction` (a unit vector) before it comes too close to a wall.
        private float Clearance(Vector3 eye, Vector3 direction)
        {
            float reach = _settings.PeekLeanDistance + _settings.PeekWallPadding;
            if (!_rays.Cast(eye, direction, reach, out RaycastHit hit)) return _settings.PeekLeanDistance;
            return Mathf.Max(0f, hit.distance - _settings.PeekWallPadding);
        }
    }
}
