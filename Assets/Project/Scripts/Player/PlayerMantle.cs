using UnityEngine;

namespace CGD.Player
{
    // Pulls the player up onto a ledge when PlayerMovement asks (TryStart). Uses the
    // movement's settings and camera, so the two can't be set up differently.
    //
    // A ledge's height is counted from the ground the player last stood on, not from where a
    // jump has carried them, so jumping first never reaches a ledge taller than Mantle Max
    // Height: one floor level (1 m) can be climbed, a door-high wall or a railed ledge can't.
    [RequireComponent(typeof(Rigidbody))]
    [RequireComponent(typeof(CapsuleCollider))]
    [RequireComponent(typeof(PlayerMovement))]
    // Runs before PlayerMovement's default execution order so IsMantling reflects
    // this frame's transition before PlayerMovement checks it in the same FixedUpdate.
    [DefaultExecutionOrder(-100)]
    public class PlayerMantle : MonoBehaviour
    {
        private const float ArriveDistance = 0.08f;
        // Lifting a bit faster than stepping forward makes the pull-up feel snappy.
        private const float LiftSpeedMultiplier = 1.5f;
        // Slack on top of the expected duration before a blocked mantle is abandoned.
        private const float TimeoutMultiplier = 2f;

        private bool _isMantling;

        public bool IsMantling => _isMantling;

        private Rigidbody _rb;
        private CapsuleCollider _col;
        private PlayerMovement _movement;

        private PlayerMovementSettings Settings => _movement.Settings;

        private Vector3 _liftTarget;
        private Vector3 _target;
        private bool _inLiftPhase;
        private float _speed;
        private Vector3 _exitDirection;
        private float _timer;
        // Feet height the last time the player stood on the ground.
        private float _groundY;

        private void Awake()
        {
            _rb       = GetComponent<Rigidbody>();
            _col      = GetComponent<CapsuleCollider>();
            _movement = GetComponent<PlayerMovement>();
            _groundY  = _rb.position.y;
        }

        private void OnDisable() => Cancel();

        // Stops a mantle where it is and gives the body back to physics.
        public void Cancel()
        {
            if (!_isMantling) return;
            _isMantling     = false;
            _rb.isKinematic = false;
        }

        private void FixedUpdate()
        {
            if (!_isMantling)
            {
                if (_movement.IsGrounded) _groundY = _rb.position.y;
                return;
            }

            _timer -= Time.fixedDeltaTime;

            Vector3 target = _inLiftPhase ? _liftTarget : _target;
            float dist     = Vector3.Distance(_rb.position, target);

            if (_inLiftPhase && dist < ArriveDistance)
            {
                _inLiftPhase = false;
                return;
            }

            if ((!_inLiftPhase && dist < ArriveDistance) || _timer <= 0f)
            {
                Finish();
                return;
            }

            float speed = _inLiftPhase ? _speed * LiftSpeedMultiplier : _speed;
            _rb.MovePosition(Vector3.MoveTowards(_rb.position, target, speed * Time.fixedDeltaTime));
        }

        // Starts a mantle if there's a ledge within the mantleable height range in front
        // of the camera with room to stand on top. Returns whether a mantle started.
        public bool TryStart()
        {
            if (_isMantling) return false;

            Vector3 forward = Vector3.ProjectOnPlane(_movement.CameraTransform.forward, Vector3.up).normalized;
            if (!TryFindLedge(forward, out Vector3 wallPoint, out float ledgeY)) return false;

            float height = ledgeY - _rb.position.y;
            if (height < Settings.MantleMinHeight || ReachFromGround(ledgeY) > Settings.MantleMaxHeight) return false;

            Vector3 target = new Vector3(
                wallPoint.x + forward.x * Settings.MantleStepOver,
                ledgeY,
                wallPoint.z + forward.z * Settings.MantleStepOver);
            if (!HasStandingRoom(target)) return false;

            Begin(target, height, forward);
            return true;
        }

        // How far above the ground the player last stood on the ledge is (from the feet, while standing).
        private float ReachFromGround(float ledgeY) =>
            ledgeY - (_movement.IsGrounded ? _rb.position.y : _groundY);

        private bool TryFindLedge(Vector3 forward, out Vector3 wallPoint, out float ledgeY)
        {
            wallPoint = default;
            ledgeY    = 0f;

            // Sweep the full mantleable height range so the wall is detected whether
            // the player is at ground level or has already risen near the ledge top.
            Vector3 origin    = _rb.position;
            Vector3 sweepBase = origin + Vector3.up * (_col.radius + 0.05f);
            Vector3 sweepTop  = origin + Vector3.up * Settings.MantleMaxHeight;
            if (!Physics.CapsuleCast(sweepBase, sweepTop, _col.radius * 0.4f, forward,
                    out RaycastHit wallHit, Settings.MantleReach, Settings.GroundMask, QueryTriggerInteraction.Ignore))
                return false;

            // Cast down from just above the max height, slightly past the wall face, to find the ledge top.
            Vector3 castFrom = new Vector3(
                wallHit.point.x + forward.x * 0.05f,
                origin.y + Settings.MantleMaxHeight + 0.2f,
                wallHit.point.z + forward.z * 0.05f);
            if (!Physics.Raycast(castFrom, Vector3.down, out RaycastHit ledgeHit,
                    Settings.MantleMaxHeight + 0.5f, Settings.GroundMask, QueryTriggerInteraction.Ignore))
                return false;

            wallPoint = wallHit.point;
            ledgeY    = ledgeHit.point.y;
            return true;
        }

        private bool HasStandingRoom(Vector3 feet)
        {
            float radius = _col.radius * 0.95f;
            Vector3 bottom = feet + Vector3.up * (radius + 0.05f);
            Vector3 top    = feet + Vector3.up * Mathf.Max(_col.height - radius, radius + 0.05f);
            return !Physics.CheckCapsule(bottom, top, radius, Settings.GroundMask, QueryTriggerInteraction.Ignore);
        }

        // Phase 1 lifts straight up alongside the wall to ledge height, phase 2 steps forward
        // onto the ledge. Kinematic during the move so physics can't push the player back
        // through the wall face.
        private void Begin(Vector3 target, float height, Vector3 forward)
        {
            _exitDirection = forward;
            _liftTarget  = new Vector3(_rb.position.x, target.y, _rb.position.z);
            _target      = target;
            _inLiftPhase = true;
            _speed       = GetSpeed(height);

            float liftDistance = Vector3.Distance(_rb.position, _liftTarget);
            float stepDistance = Vector3.Distance(_liftTarget, _target);
            float expectedTime = liftDistance / (_speed * LiftSpeedMultiplier) + stepDistance / _speed;
            _timer = expectedTime * TimeoutMultiplier;

            _rb.linearVelocity = Vector3.zero;
            _rb.isKinematic    = true;
            _isMantling        = true;
        }

        private void Finish()
        {
            _rb.position       = _target;
            _rb.isKinematic    = false;
            _rb.linearVelocity = _exitDirection * Settings.MantleExitSpeed;
            _isMantling        = false;
        }

        private float GetSpeed(float height)
        {
            float t = Mathf.InverseLerp(Settings.MantleMinHeight, Settings.MantleMaxHeight, height);
            return Mathf.Max(0.01f, Settings.MantleSpeed * Settings.MantleSpeedByHeight.Evaluate(t) * _movement.Modifiers.ClimbSpeed);
        }
    }
}
