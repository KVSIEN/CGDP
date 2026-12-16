using UnityEngine;
using CGD.Interaction;

namespace CGD.Player
{
    // What is under the player's feet: whether they stand on something, the body they stand on (a
    // lift's cab, a moving platform) and how fast it moves, and the slope under them. PlayerMovement
    // asks once per physics step (Check) and reads the answers.
    public sealed class GroundProbe
    {
        private readonly CapsuleCollider _collider;
        private readonly Transform _body;
        private readonly PlayerMovementSettings _settings;

        private Rigidbody _groundBody;

        public GroundProbe(CapsuleCollider collider, Transform body, PlayerMovementSettings settings)
        {
            _collider = collider;
            _body     = body;
            _settings = settings;
        }

        public bool IsGrounded { get; private set; }

        // The lift under the player's feet, if they stand on one (its body is kinematic, so its
        // velocity is the lift's to tell).
        public Lift Lift { get; private set; }

        // How fast the ground under the player moves: a lift's cab, or a moving body's.
        public Vector3 Velocity =>
            Lift != null ? Lift.Velocity : _groundBody != null ? _groundBody.linearVelocity : Vector3.zero;

        // Casts down from the capsule and remembers what it found. Whether the player is grounded.
        public bool Check()
        {
            // Cast from capsule centre — SphereCast returns false when the sphere overlaps at origin.
            Vector3 capsuleCenter = _body.position + _collider.center;
            float castRadius      = _collider.radius * 0.9f;
            float castDistance    = _collider.height * 0.5f - castRadius + _settings.GroundCheckDistance;

            IsGrounded = Physics.SphereCast(capsuleCenter, castRadius, Vector3.down, out RaycastHit hit,
                castDistance, _settings.GroundMask, QueryTriggerInteraction.Ignore);

            Stand(IsGrounded ? hit.rigidbody : null);
            return IsGrounded;
        }

        // Walks along gentle slopes instead of into them.
        public Vector3 AlongSlope(Vector3 direction)
        {
            if (!IsGrounded || !Physics.Raycast(_body.position + Vector3.up * 0.1f, Vector3.down,
                    out RaycastHit slopeHit, 0.4f, _settings.GroundMask, QueryTriggerInteraction.Ignore))
                return direction;

            float angle = Vector3.Angle(slopeHit.normal, Vector3.up);
            if (angle <= 1f || angle >= _settings.MaxSlopeAngle) return direction;
            return Vector3.ProjectOnPlane(direction, slopeHit.normal).normalized;
        }

        private void Stand(Rigidbody body)
        {
            if (body == _groundBody) return;
            _groundBody = body;
            Lift = body != null && body.TryGetComponent(out Lift lift) ? lift : null;
        }
    }
}
