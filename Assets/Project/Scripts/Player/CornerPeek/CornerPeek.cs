using UnityEngine;

namespace CGD.Player
{
    // The automatic tactical lean: while aiming with the crosshair on or just beside a nearby
    // wall edge, the eye slides out past the edge toward the open side and the view tilts with
    // it. The shift is real, not cosmetic: shots leave from the leaned eye, so the player can
    // fire around the corner they're peeking. What counts as a corner is the probe's call
    // (CornerProbe); this decides when to lean and how far.
    //
    // Steadiness against a busy scene:
    // - Detection always looks from the upright eye, so leaning never feeds back into itself.
    // - A lean holds for HoldTime after its corner stops qualifying, and only then may it go
    //   to the other side, so an edge flickering in and out of view doesn't shake the camera.
    // - Room beside the eye is followed smoothly: something moving in eases the lean back, and
    //   only one closer than EyeRadius cuts it short at once, so the eye never ends up inside it.
    public sealed class CornerPeek
    {
        private readonly CornerPeekTuning _tuning;
        private readonly ICornerProbe     _probe;

        private int   _side;      // -1 left, 0 upright, +1 right
        private float _holdTimer;
        private float _lean;      // smoothed, -1 (full left) .. 1 (full right)
        private float _leanVelocity;
        private float _room;      // smoothed distance the eye may move toward the lean
        private float _roomVelocity;

        public CornerPeek(CornerPeekTuning tuning, ICornerProbe probe)
        {
            _tuning = tuning;
            _probe  = probe;
            _room   = tuning.LeanDistance;
        }

        // World-space shift to add to the upright eye.
        public Vector3 EyeOffset { get; private set; }
        // Camera roll in degrees (Euler z), following the actual shift: leaning right rolls clockwise.
        public float Roll { get; private set; }

        public void Tick(Vector3 eye, float yaw, bool aiming, float deltaTime)
        {
            bool look = aiming && _tuning.Enabled;
            if (!look && _side == 0 && _lean == 0f) return;

            CornerSample sample = _probe.Sample(eye, yaw, look);
            UpdateSide(sample, look, deltaTime);

            _lean = Mathf.SmoothDamp(_lean, _side, ref _leanVelocity, _tuning.SmoothTime, Mathf.Infinity, deltaTime);
            if (_side == 0 && Mathf.Abs(_lean) < 0.001f)
            {
                Straighten();
                return;
            }

            ApplyOffset(sample, deltaTime);
        }

        private void UpdateSide(CornerSample sample, bool look, float deltaTime)
        {
            if (!look)
            {
                _side = 0;
                return;
            }

            int found = FindCorner(sample);
            if (found != 0 && (found == _side || _side == 0))
            {
                _side      = found;
                _holdTimer = _tuning.HoldTime;
                return;
            }

            // The current corner lapsed (or never was): hold, then follow what's there now.
            _holdTimer -= deltaTime;
            if (_holdTimer > 0f) return;

            _side      = found;
            _holdTimer = found != 0 ? _tuning.HoldTime : 0f;
        }

        // Prefers the side already leaned to, so two qualifying sides don't take turns.
        private int FindCorner(CornerSample sample)
        {
            int first = _side != 0 ? _side : 1;
            if (sample.IsCorner(first))  return first;
            if (sample.IsCorner(-first)) return -first;
            return 0;
        }

        private void ApplyOffset(CornerSample sample, float deltaTime)
        {
            int   side = _lean > 0f ? 1 : -1;
            float gap  = sample.Gap(side);

            float freeRoom = Mathf.Clamp(gap - _tuning.WallPadding, 0f, _tuning.LeanDistance);
            _room = Mathf.SmoothDamp(_room, freeRoom, ref _roomVelocity, _tuning.SmoothTime, Mathf.Infinity, deltaTime);

            float hardLimit = Mathf.Max(0f, gap - _tuning.EyeRadius);
            float distance  = Mathf.Min(Mathf.Abs(_lean) * _tuning.LeanDistance, Mathf.Min(_room, hardLimit));

            EyeOffset = sample.Right * (side * distance);
            Roll      = -side * (distance / _tuning.LeanDistance) * _tuning.Roll;
        }

        private void Straighten()
        {
            _lean         = 0f;
            _leanVelocity = 0f;
            _room         = _tuning.LeanDistance;
            _roomVelocity = 0f;
            EyeOffset     = Vector3.zero;
            Roll          = 0f;
        }
    }
}
