using UnityEngine;
using CGD.Combat;
using CGD.Core;
using CGD.Input;
using CGD.Interaction;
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
    public partial class PlayerMovement : MonoBehaviour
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

        public bool IsGrounded  => _isGrounded;
        public bool IsCrouching => _isCrouching;
        public bool IsSprinting => _isSprinting;
        public bool IsSliding   => _slide.IsActive;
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
        // What scales this player's movement (stats, slows), shared with the dodge and mantle.
        public MovementModifiers Modifiers => _modifiers;

        private Rigidbody _rb;
        private CapsuleCollider _col;
        private PlayerInputHandler _input;
        private PlayerDodge _dodge;
        private PlayerMantle _mantle;
        private LadderClimb _climb;
        private Stunnable _stunnable;
        private MeterSet _meters;
        private MovementModifiers _modifiers;
        private SlideMotion _slide;

        // Time left to jump after leaving the ground (coyote), and that a jump or mantle press stays
        // wanted, so one made just early still happens.
        private CooldownTimer _coyote;
        private CooldownTimer _jumpBuffer;
        private CooldownTimer _mantleBuffer;
        // Aiming or firing dropped the sprint; it stays down until Sprint is let go and pressed
        // again, so holding Sprint through a fight doesn't break into a run (and cancel a reload)
        // the moment the shooting stops.
        private bool _sprintInterrupted;
        // How long there has been no move input, for ending a toggled sprint.
        private float _stillFor;
        private bool _slideQueued;
        private Vector3 _moveDirection;
        private GroundProbe _ground;
        private bool _jumpedThisStep;
        // Horizontal speed the player had on the ground, kept through a jump (see AirSteering).
        private float _takeoffSpeed;
        private PhysicsMaterial _noFriction;

        private void Awake()
        {
            _rb     = GetComponent<Rigidbody>();
            _col    = GetComponent<CapsuleCollider>();
            _input  = GetComponent<PlayerInputHandler>();
            _dodge  = GetComponent<PlayerDodge>();
            _mantle = GetComponent<PlayerMantle>();
            _climb  = new LadderClimb(_rb);
            _ground = new GroundProbe(_col, transform, _settings);
            _stunnable = GetComponent<Stunnable>();
            _slide     = new SlideMotion(_settings);
            var stats  = GetComponentInParent<CharacterStats>();
            _modifiers = new MovementModifiers(stats != null ? stats.Modifiers : null, () => _stunnable.SpeedMultiplier);
            _stunnable.SpeedChanged += _modifiers.MarkDirty;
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
            _slide.Stop();
        }

        private void OnDestroy()
        {
            if (_noFriction != null) Destroy(_noFriction);
            if (_stunnable != null) _stunnable.SpeedChanged -= _modifiers.MarkDirty;
            _modifiers?.Dispose();
        }

        private void StopExclusiveMotion()
        {
            _dodge.Cancel();
            _mantle.Cancel();
            _climb.Stop();
            _mantleBuffer.Reset();
            _jumpBuffer.Reset();
        }

        private void Update()
        {
            if (_input.GetAction(GameAction.Jump))
            {
                _jumpBuffer.Start(_settings.JumpBufferTime);
                if (IsHoldingForward)
                    _mantleBuffer.Start(_settings.MantleBufferTime);
            }

            _jumpBuffer.Tick(Time.deltaTime);

            if (!_input.GetAction(GameAction.Sprint)) _sprintInterrupted = false;
            EndToggledSprintWhenStill();

            // Sprinting from a toggled crouch stands the player up (once there's headroom).
            if (_input.WasPressed(GameAction.Sprint) && IsCrouching && !IsSliding)
                _input.ClearToggle(GameAction.Crouch);

            if (_input.WasPressed(GameAction.Crouch) && IsGrounded && GameSettings.Current.SlideEnabled)
            {
                if (_slide.CanStart(HorizontalVelocity.magnitude, _modifiers.Speed))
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
                _climb.Tick(_input.MoveInput.y, !_jumpBuffer.IsReady, Time.fixedDeltaTime);
                _jumpBuffer.Reset();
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
            _isGrounded = _ground.Check();

            if (IsGrounded) _coyote.Start(_settings.CoyoteTime);
            else            _coyote.Tick(Time.fixedDeltaTime);
        }

        private Vector3 GroundVelocity => _ground.Velocity;

        // Jump while holding forward starts a mantle. The request stays buffered for a moment
        // so a jump that falls short can still catch a ledge it rises up to.
        private void TryMantle()
        {
            _mantleBuffer.Tick(Time.fixedDeltaTime);
            if (_mantleBuffer.IsReady || !IsHoldingForward) return;
            if (!_mantle.TryStart()) return;

            _mantleBuffer.Reset();
            _jumpBuffer.Reset();
            _slide.Stop();
        }

        private void HandleSlide()
        {
            if (_slideQueued && IsGrounded)
            {
                Vector3 forward = Vector3.ProjectOnPlane(_cameraTransform.forward, Vector3.up).normalized;
                Vector3 launch  = _slide.Start(HorizontalVelocity, forward, _modifiers.Speed);
                _rb.linearVelocity = new Vector3(launch.x, _rb.linearVelocity.y, launch.z);
            }
            _slideQueued = false;

            _slide.Tick(HorizontalVelocity.magnitude, _input.GetAction(GameAction.Crouch), IsGrounded, Time.fixedDeltaTime);
        }

        // Click-to-sprint ends when the player stops moving, as on a controller's stick click, so
        // the next move starts at a walk. Held sprints follow the key and aren't affected.
        private void EndToggledSprintWhenStill()
        {
            if (_input.MoveInput.sqrMagnitude > 0.01f)
            {
                _stillFor = 0f;
                return;
            }

            _stillFor += Time.deltaTime;
            if (_stillFor >= _settings.ToggledSprintStopDelay) _input.ClearToggle(GameAction.Sprint);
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
            _slide.Stop();
            _climb.Start(ladder, _settings.ClimbSpeed * _modifiers.ClimbSpeed);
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
