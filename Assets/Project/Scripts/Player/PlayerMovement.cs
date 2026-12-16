using UnityEngine;
using CGD.Combat;
using CGD.Input;
using CGD.Interaction;
using CGD.Items;
using CGD.Meters;
using CGD.Settings;
using CGD.Stats;

namespace CGD.Player
{
    // Owns the player's Rigidbody and movement settings: walking, sprinting, crouch and
    // slide, jumping and gravity. The dodge (PlayerDodge) and mantle (PlayerMantle) are
    // exclusive motions layered on top: while either drives the body this stands aside,
    // and both are cancelled whenever movement stops (death) or the player is teleported.
    [RequireComponent(typeof(Rigidbody))]
    [RequireComponent(typeof(CapsuleCollider))]
    [RequireComponent(typeof(PlayerInputHandler))]
    [RequireComponent(typeof(Stunnable))]
    [RequireComponent(typeof(PlayerDodge))]
    [RequireComponent(typeof(PlayerMantle))]
    [DisallowMultipleComponent]
    public class PlayerMovement : MonoBehaviour
    {
        private const float MantleForwardInputThreshold = 0.5f;
        // m/s down the player is held at while grounded, so they stay on slopes and moving floors.
        private const float GroundPress = -2f;

        [SerializeField] private PlayerMovementSettings _settings;
        [SerializeField] private Transform _cameraTransform;
        [SerializeField] private Transform _playerMesh;

        [SerializeField] private bool _isGrounded;
        [SerializeField] private bool _isCrouching;
        [SerializeField] private bool _isSprinting;
        [SerializeField] private bool _isSliding;

        public bool IsGrounded  => _isGrounded;
        public bool IsCrouching => _isCrouching;
        public bool IsSprinting => _isSprinting;
        public bool IsSliding   => _isSliding;
        public bool IsMantling  => _mantle.IsMantling;
        public bool IsClimbing  => _climb.IsClimbing;
        public Vector3 Velocity => _rb.linearVelocity;

        // Shared gate for abilities/actions that shouldn't run during an exclusive
        // movement state (mid-mantle the Rigidbody is kinematic; mid-dodge-roll it's
        // forcibly overwritten each FixedUpdate), so neither would have any real effect.
        public bool CanAct => !IsMantling && !IsClimbing && !_dodge.IsCommitted && !IsStunned;

        public bool IsStunned => _stunnable.IsStunned;

        public Vector3 MoveDirection   => _moveDirection;
        // The view the player moves relative to; shared with the mantle and abilities.
        public Transform CameraTransform => _cameraTransform;
        public PlayerMovementSettings Settings => _settings;

        private Rigidbody _rb;
        private CapsuleCollider _col;
        private PlayerInputHandler _input;
        private PlayerDodge _dodge;
        private PlayerMantle _mantle;
        private LadderClimb _climb;
        private Stunnable _stunnable;
        private CharacterStats _stats;
        private MeterSet _meters;

        private float _coyoteTimer;
        private float _jumpBufferTimer;
        private float _mantleBufferTimer;
        // Aiming or firing dropped the sprint; it stays down until Sprint is let go and pressed
        // again, so holding Sprint through a fight doesn't break into a run (and cancel a reload)
        // the moment the shooting stops.
        private bool _sprintInterrupted;
        private bool _slideQueued;
        private float _slideTimer;
        private Vector3 _slideDirection;
        private Vector3 _moveDirection;
        private Rigidbody _groundRb;
        // The lift under the player's feet, if they stand on one (its body is kinematic, so its
        // velocity is the lift's to tell).
        private Lift _groundLift;
        private bool _jumpedThisStep;
        // Horizontal speed the player had on the ground, kept through a jump (see AirSteering).
        private float _takeoffSpeed;
        private PhysicsMaterial _noFriction;

        // MovementSpeed from gear and buffs, on a base of 1 (+0.08 = 8% faster).
        private float SpeedMultiplier => _stats != null ? Mathf.Max(0.1f, _stats.Apply(ItemStat.MovementSpeed, 1f)) : 1f;

        private void Awake()
        {
            _rb     = GetComponent<Rigidbody>();
            _col    = GetComponent<CapsuleCollider>();
            _input  = GetComponent<PlayerInputHandler>();
            _dodge  = GetComponent<PlayerDodge>();
            _mantle = GetComponent<PlayerMantle>();
            _climb  = new LadderClimb(_rb);
            _stunnable = GetComponent<Stunnable>();
            _stats     = GetComponentInParent<CharacterStats>();
            TryGetComponent(out _meters);

            _rb.freezeRotation = true;
            _rb.interpolation = RigidbodyInterpolation.Interpolate;
            _rb.collisionDetectionMode = CollisionDetectionMode.Continuous;

            // Prevents wall contact from dampening vertical velocity.
            _col.material = _noFriction = new PhysicsMaterial("PlayerNoFriction")
            {
                staticFriction  = 0f,
                dynamicFriction = 0f,
                bounciness      = 0f,
                frictionCombine = PhysicsMaterialCombine.Minimum,
                bounceCombine   = PhysicsMaterialCombine.Minimum,
            };

            SetColliderHeight(_settings.StandHeight);
        }

        // While this drives the body, gravity is its own (per-state scales). Disabled — the
        // player is dead, or a cutscene has control — the dodge and mantle stop with it and
        // the body drops under ordinary gravity rather than hanging where it was.
        private void OnEnable() => _rb.useGravity = false;

        private void OnDisable()
        {
            StopExclusiveMotion();
            _rb.useGravity     = true;
            _rb.linearVelocity = new Vector3(0f, Mathf.Min(0f, _rb.linearVelocity.y), 0f);
            _isSprinting = false;
            _isSliding   = false;
        }

        private void OnDestroy()
        {
            if (_noFriction != null) Destroy(_noFriction);
        }

        private void StopExclusiveMotion()
        {
            _dodge.Cancel();
            _mantle.Cancel();
            _climb.Stop();
            _mantleBufferTimer = 0f;
            _jumpBufferTimer   = 0f;
        }

        private void Update()
        {
            if (_input.GetAction(GameAction.Jump))
            {
                _jumpBufferTimer = _settings.JumpBufferTime;
                if (IsHoldingForward)
                    _mantleBufferTimer = _settings.MantleBufferTime;
            }

            _jumpBufferTimer -= Time.deltaTime;

            if (!_input.GetAction(GameAction.Sprint)) _sprintInterrupted = false;

            // Sprinting from a toggled crouch stands the player up (once there's headroom).
            if (_input.WasPressed(GameAction.Sprint) && IsCrouching && !IsSliding)
                _input.ClearToggle(GameAction.Crouch);

            if (_input.WasPressed(GameAction.Crouch) && IsGrounded && GameSettings.Current.SlideEnabled)
            {
                Vector3 hv = HorizontalVelocity;
                if (hv.magnitude >= _settings.SprintSpeed * 0.75f)
                    _slideQueued = true;
            }
        }

        private void FixedUpdate()
        {
            _jumpedThisStep = false;
            HandleCrouch();
            CheckGround();

            // On a ladder its climb drives the body (LadderClimb); Jump lets go.
            if (IsClimbing)
            {
                _climb.Tick(_input.MoveInput.y, _jumpBufferTimer > 0f, Time.fixedDeltaTime);
                _jumpBufferTimer = 0f;
                return;
            }

            // Before the jump so a mantleable ledge takes priority over jumping in place.
            if (CanAct) TryMantle();
            if (IsMantling) return;

            if (!IsStunned)
            {
                HandleSlide();
                HandleMovement();
                HandleJump();
            }
            else if (_stunnable.IsKnockedBack)
            {
                Vector3 push = _stunnable.KnockbackVelocity;
                _rb.linearVelocity = new Vector3(push.x, _rb.linearVelocity.y, push.z);
            }

            ApplyGravity();
            ClampFallSpeed();
        }

        private bool IsHoldingForward => _input.MoveInput.y > MantleForwardInputThreshold;

        private Vector3 HorizontalVelocity => new Vector3(_rb.linearVelocity.x, 0f, _rb.linearVelocity.z);
        private Vector3 VelocityWithY(float y) => new Vector3(_rb.linearVelocity.x, y, _rb.linearVelocity.z);

        private void CheckGround()
        {
            // Cast from capsule centre — SphereCast returns false when the sphere overlaps at origin.
            Vector3 capsuleCenter = transform.position + _col.center;
            float castRadius      = _col.radius * 0.9f;
            float castDistance    = _col.height * 0.5f - castRadius + _settings.GroundCheckDistance;

            _isGrounded = Physics.SphereCast(capsuleCenter, castRadius, Vector3.down, out RaycastHit hit,
                castDistance, _settings.GroundMask, QueryTriggerInteraction.Ignore);

            if (IsGrounded)
            {
                _coyoteTimer = _settings.CoyoteTime;
                SetGround(hit.rigidbody);
            }
            else
            {
                _coyoteTimer -= Time.fixedDeltaTime;
                SetGround(null);
            }
        }

        private void SetGround(Rigidbody body)
        {
            if (body == _groundRb) return;
            _groundRb = body;
            _groundLift = body != null && body.TryGetComponent(out Lift lift) ? lift : null;
        }

        // How fast the ground under the player moves: a lift's cab, or a moving body's.
        private Vector3 GroundVelocity =>
            _groundLift != null ? _groundLift.Velocity : _groundRb != null ? _groundRb.linearVelocity : Vector3.zero;

        // Jump while holding forward starts a mantle. The request stays buffered for a moment
        // so a jump that falls short can still catch a ledge it rises up to.
        private void TryMantle()
        {
            _mantleBufferTimer -= Time.fixedDeltaTime;
            if (_mantleBufferTimer <= 0f || !IsHoldingForward) return;
            if (!_mantle.TryStart()) return;

            _mantleBufferTimer = 0f;
            _jumpBufferTimer   = 0f;
            _isSliding         = false;
        }

        private void HandleSlide()
        {
            if (_slideQueued && IsGrounded)
            {
                _isSliding = true;
                _slideTimer = _settings.SlideDuration;
                Vector3 horiz = HorizontalVelocity;
                _slideDirection = horiz.magnitude > 0.1f
                    ? horiz.normalized
                    : Vector3.ProjectOnPlane(_cameraTransform.forward, Vector3.up).normalized;
                float boostedSpeed = Mathf.Max(horiz.magnitude, _settings.SprintSpeed) + _settings.SlideBoost;
                _rb.linearVelocity = new Vector3(
                    _slideDirection.x * boostedSpeed,
                    _rb.linearVelocity.y,
                    _slideDirection.z * boostedSpeed);
            }
            _slideQueued = false;

            if (!IsSliding) return;

            _slideTimer -= Time.fixedDeltaTime;

            Vector3 current = HorizontalVelocity;
            if (_slideTimer <= 0f
                || current.magnitude < _settings.SlideMinSpeed
                || !_input.GetAction(GameAction.Crouch)
                || !IsGrounded)
            {
                _isSliding = false;
            }
        }

        private void HandleMovement()
        {
            Vector2 rawInput = _input.MoveInput;

            // Kept current even while the dodge drives the velocity: steerable dodge stages
            // turn toward it.
            _moveDirection = rawInput.magnitude > 0.01f ? CameraRelative(rawInput) : Vector3.zero;

            // The dodge sets the velocity itself while it moves the player.
            if (_dodge.IsDrivingMovement) return;

            if (IsGrounded) _takeoffSpeed = Mathf.Min(HorizontalVelocity.magnitude, MaxTakeoffSpeed);

            // Aiming (or guarding, the same input) holds the sprint down like firing does.
            if (_input.GetAction(GameAction.AimDownSights)) InterruptSprint();

            _isSprinting = _input.GetAction(GameAction.Sprint) && !_sprintInterrupted
                        && rawInput.magnitude > 0.1f && !IsCrouching && IsGrounded && !IsSliding
                        && _settings.SprintCost.TryDrain(_meters, Time.fixedDeltaTime);

            if (IsSliding)
            {
                ApplySlideFriction();
                return;
            }

            if (!IsGrounded)
            {
                ApplyAirVelocity();
                return;
            }

            ApplyHorizontalVelocity(SlopeAdjusted(_moveDirection) * TargetSpeed(), CurrentAcceleration());

            if (_moveDirection.magnitude > 0.1f)
                TryClimbStep();
        }

        // The most a jump carries: a sprint plus a slide's boost. Keeps a dash or a blast from setting the pace of the whole jump.
        private float MaxTakeoffSpeed => (_settings.SprintSpeed + _settings.SlideBoost) * SpeedMultiplier;

        private void ApplyAirVelocity()
        {
            Vector3 next = AirSteering.Step(HorizontalVelocity, _moveDirection, TargetSpeed(), _takeoffSpeed,
                _settings.Acceleration * _settings.AirControl, _settings.AirDrag, Time.fixedDeltaTime);
            _rb.linearVelocity = new Vector3(next.x, _rb.linearVelocity.y, next.z);
        }

        // Constant friction, so the slide keeps its pace and then runs out. A held direction bends
        // it, which keeps it a way to move through a room and not only a way to stop.
        private void ApplySlideFriction()
        {
            Vector3 ground = GroundVelocity;
            var platformVelocity = new Vector3(ground.x, 0f, ground.z);
            Vector3 slide = HorizontalVelocity - platformVelocity;

            if (_moveDirection.sqrMagnitude > 0.01f)
            {
                float maxRadians = _settings.SlideSteer * Mathf.Deg2Rad * Time.fixedDeltaTime;
                slide = Vector3.RotateTowards(slide, _moveDirection, maxRadians, 0f);
            }

            slide = Vector3.MoveTowards(slide, Vector3.zero, _settings.SlideDeceleration * Time.fixedDeltaTime);
            Vector3 horizontal = slide + platformVelocity;
            _rb.linearVelocity = new Vector3(horizontal.x, _rb.linearVelocity.y, horizontal.z);
        }

        private Vector3 CameraRelative(Vector2 input)
        {
            Vector3 forward = Vector3.ProjectOnPlane(_cameraTransform.forward, Vector3.up).normalized;
            Vector3 right = Vector3.ProjectOnPlane(_cameraTransform.right, Vector3.up).normalized;
            return (forward * input.y + right * input.x).normalized;
        }

        private float TargetSpeed()
        {
            float stanceSpeed = IsCrouching ? _settings.CrouchSpeed
                : IsSprinting ? _settings.SprintSpeed
                : _settings.WalkSpeed;
            if (_input.GetAction(GameAction.AimDownSights))
                stanceSpeed = Mathf.Min(stanceSpeed, _settings.AdsWalkSpeed);
            return stanceSpeed * _stunnable.SpeedMultiplier * SpeedMultiplier;
        }

        private float CurrentAcceleration()
        {
            if (!IsGrounded) return _settings.Acceleration * _settings.AirControl;
            return _moveDirection.magnitude > 0.01f ? _settings.Acceleration : _settings.Deceleration;
        }

        // Walks along gentle slopes instead of into them.
        private Vector3 SlopeAdjusted(Vector3 direction)
        {
            if (!IsGrounded || !Physics.Raycast(transform.position + Vector3.up * 0.1f, Vector3.down,
                    out RaycastHit slopeHit, 0.4f, _settings.GroundMask, QueryTriggerInteraction.Ignore))
                return direction;

            float angle = Vector3.Angle(slopeHit.normal, Vector3.up);
            if (angle <= 1f || angle >= _settings.MaxSlopeAngle) return direction;
            return Vector3.ProjectOnPlane(direction, slopeHit.normal).normalized;
        }

        // Eases the horizontal velocity toward a target relative to the ground the player
        // stands on, so a moving platform carries them along.
        private void ApplyHorizontalVelocity(Vector3 target, float rate)
        {
            Vector3 ground = GroundVelocity;
            var platformVelocity = new Vector3(ground.x, 0f, ground.z);

            float t = 1f - Mathf.Exp(-rate * Time.fixedDeltaTime);
            Vector3 horizontal = Vector3.Lerp(HorizontalVelocity - platformVelocity, target, t) + platformVelocity;
            _rb.linearVelocity = new Vector3(horizontal.x, _rb.linearVelocity.y, horizontal.z);
        }

        private void TryClimbStep()
        {
            Vector3 lower = transform.position + Vector3.up * 0.05f;
            if (!Physics.Raycast(lower, _moveDirection, _settings.StepCheckDistance, _settings.GroundMask, QueryTriggerInteraction.Ignore))
                return;

            Vector3 upper = transform.position + Vector3.up * (_settings.MaxStepHeight + 0.05f);
            if (Physics.Raycast(upper, _moveDirection, _settings.StepCheckDistance, _settings.GroundMask, QueryTriggerInteraction.Ignore))
                return;

            _rb.position = Vector3.MoveTowards(_rb.position,
                _rb.position + Vector3.up * _settings.MaxStepHeight,
                _settings.StepClimbSpeed * Time.fixedDeltaTime);
        }

        private void HandleJump()
        {
            if (_jumpBufferTimer > 0f && _coyoteTimer > 0f)
            {
                // Off a rising lift the jump starts from its speed, so the cab doesn't catch the jumper up.
                float v = Mathf.Sqrt(2f * _settings.JumpHeight * -Physics.gravity.y * _settings.GravityScale);
                _rb.linearVelocity = VelocityWithY(v + Mathf.Max(0f, GroundVelocity.y));
                _jumpBufferTimer = 0f;
                _coyoteTimer = 0f;
                _jumpedThisStep = true;
            }
        }

        private void ApplyGravity()
        {
            if (IsGrounded)
            {
                // Keep a small constant downward velocity so the player stays pressed
                // onto slopes. Only applied when already moving down so jumps are unaffected.
                if (_groundLift == null)
                {
                    if (_rb.linearVelocity.y < 0f)
                        _rb.linearVelocity = VelocityWithY(GroundPress);
                    return;
                }

                // On a lift the same, measured against the cab: the rider moves with it up or
                // down (faster down than the press alone would carry them) unless they jumped.
                if (!_jumpedThisStep)
                    _rb.linearVelocity = VelocityWithY(_groundLift.Velocity.y + GroundPress);
                return;
            }

            _rb.AddForce(Physics.gravity * GetGravityScale() * _rb.mass, ForceMode.Force);
        }

        // Picks a gravity multiplier based on what the player is doing mid-air.
        // Heavier fall, lighter short-hop, or neutral rise all use different scales.
        private float GetGravityScale()
        {
            if (_rb.linearVelocity.y < 0f)
                return _settings.FallGravityScale;
            if (!_input.IsHeld(GameAction.Jump) && _rb.linearVelocity.y > 0f)
                return _settings.LowJumpGravityScale;
            return _settings.GravityScale;
        }

        private void ClampFallSpeed()
        {
            if (_rb.linearVelocity.y < -_settings.MaxFallSpeed)
                _rb.linearVelocity = VelocityWithY(-_settings.MaxFallSpeed);
        }

        private void HandleCrouch()
        {
            bool want = IsSliding || _input.GetAction(GameAction.Crouch);

            if (want && !IsCrouching)
                _isCrouching = true;
            else if (!want && IsCrouching && CanStandUp())
                _isCrouching = false;

            float targetHeight = IsCrouching ? _settings.CrouchHeight : _settings.StandHeight;
            float current = _col.height;
            float next = Mathf.MoveTowards(current, targetHeight, _settings.CrouchTransitionSpeed * Time.fixedDeltaTime);

            if (Mathf.Approximately(next, current)) return;

            SetColliderHeight(next);
        }

        private bool CanStandUp()
        {
            float radius = _col.radius * 0.9f;
            float checkDist = _settings.StandHeight - _settings.CrouchHeight - radius;
            Vector3 origin = transform.position + Vector3.up * (_settings.CrouchHeight + radius);
            return !Physics.SphereCast(origin, radius, Vector3.up, out _, checkDist,
                _settings.GroundMask, QueryTriggerInteraction.Ignore);
        }

        private void SetColliderHeight(float height)
        {
            _col.height = height;
            _col.center = Vector3.up * (height * 0.5f);

            if (_playerMesh == null) return;
            // Reposition and squish the mesh so it always sits on the ground (y=0)
            // and matches the collider height visually.
            _playerMesh.localPosition = new Vector3(0f, height * 0.5f, 0f);
            _playerMesh.localScale    = new Vector3(1f, height / _settings.StandHeight, 1f);
        }

        // Stops the sprint now. While Sprint is held it stays stopped until the key is pressed
        // again; a toggled sprint is simply switched off.
        public void InterruptSprint()
        {
            _isSprinting = false;
            if (!_input.GetAction(GameAction.Sprint)) return;

            _sprintInterrupted = true;
            _input.ClearToggle(GameAction.Sprint);
        }

        // Takes hold of a ladder (LadderGrip), when nothing else is driving the body. Whether it did.
        public bool StartClimb(Ladder ladder)
        {
            if (ladder == null || !CanAct) return false;
            StopExclusiveMotion();
            _isSliding = false;
            _climb.Start(ladder, _settings.ClimbSpeed);
            return true;
        }

        public void AddImpulse(Vector3 force) => _rb.AddForce(force, ForceMode.Impulse);

        // Moves the player instantly and clears any carried momentum (e.g. on respawn). A
        // dodge or mantle in progress ends, so neither carries on from the old position.
        public void Teleport(Vector3 position)
        {
            StopExclusiveMotion();
            _rb.position        = position;
            transform.position  = position;
            _rb.linearVelocity  = Vector3.zero;
            _rb.angularVelocity = Vector3.zero;
        }
    }
}
