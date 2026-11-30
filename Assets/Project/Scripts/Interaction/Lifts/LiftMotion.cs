using UnityEngine;

namespace CGD.Interaction
{
    // Where a lift's cab is between its two stops and how it gets to the one it is sent to: up or
    // down at Speed, easing in and out at Acceleration so a rider isn't jolted, and holding
    // (stopped dead) while it is told the way down is blocked. Height is metres over the bottom stop.
    public sealed class LiftMotion
    {
        // Within this many metres of a stop, it is there.
        private const float Arrived = 0.005f;

        private readonly float _travel, _speed, _acceleration;
        private float _velocity;

        public LiftMotion(float travel, float speed, float acceleration, int stop = 0)
        {
            _travel       = Mathf.Max(0f, travel);
            _speed        = Mathf.Max(0.01f, speed);
            _acceleration = Mathf.Max(0.01f, acceleration);
            Target        = stop > 0 ? 1 : 0;
            Height        = Target * _travel;
        }

        public float Height   { get; private set; }
        public float Velocity => _velocity;
        // The stop it is going to, or standing at: 0 the bottom, 1 the top.
        public int   Target   { get; private set; }
        public bool  IsMoving => Mathf.Abs(Height - Target * _travel) >= Arrived || _velocity != 0f;
        // The stop it stands at, or -1 between them.
        public int   At       => IsMoving ? -1 : Target;

        public void Send(int stop) => Target = stop > 0 ? 1 : 0;

        // Moves the cab on by `dt`; `blockedBelow`: something is under it, so it won't come down.
        // How far it moved (up positive).
        public float Step(float dt, bool blockedBelow)
        {
            float goal = Target * _travel, left = goal - Height;
            if (Mathf.Abs(left) < Arrived || (left < 0f && blockedBelow))
            {
                if (Mathf.Abs(left) < Arrived) Height = goal;
                _velocity = 0f;
                return 0f;
            }

            // The fastest speed that can still stop in the distance left, capped at Speed.
            float most = Mathf.Min(_speed, Mathf.Sqrt(2f * _acceleration * Mathf.Abs(left)));
            float wanted = Mathf.Sign(left) * most;
            // Sent back the other way mid-trip, it slows to a stop first, then turns.
            _velocity = Mathf.MoveTowards(_velocity, wanted, _acceleration * dt);

            float move = _velocity * dt;
            if (Mathf.Sign(move) == Mathf.Sign(left) && Mathf.Abs(move) >= Mathf.Abs(left))
            {
                move = left;
                _velocity = 0f;
            }
            float before = Height;
            Height = Mathf.Clamp(Height + move, 0f, _travel);
            return Height - before;
        }
    }
}
