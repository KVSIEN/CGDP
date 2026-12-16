using UnityEngine;
using CGD.Combat;
using CGD.Core;
using CGD.Input;
using CGD.Settings;
using CGD.Stats;

namespace CGD.Player
{
    // Walking, sprinting and sliding on the ground and in the air.
    public partial class PlayerMovement
    {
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

            ApplyHorizontalVelocity(_ground.AlongSlope(_moveDirection) * TargetSpeed(), CurrentAcceleration());

            if (_moveDirection.magnitude > 0.1f)
                TryClimbStep();
        }

        // The most a jump carries: a sprint plus a slide's boost. Keeps a dash or a blast from setting the pace of the whole jump.
        private float MaxTakeoffSpeed => (_settings.SprintSpeed + _settings.SlideBoost) * _modifiers.Speed;

        private void ApplyAirVelocity()
        {
            Vector3 next = AirSteering.Step(HorizontalVelocity, _moveDirection, TargetSpeed(), _takeoffSpeed,
                _settings.Acceleration * _settings.AirControl, _settings.AirDrag, Time.fixedDeltaTime);
            _rb.linearVelocity = new Vector3(next.x, _rb.linearVelocity.y, next.z);
        }

        // The slide's own rules (SlideMotion), applied relative to the ground so a moving platform
        // carries the slider along.
        private void ApplySlideFriction()
        {
            Vector3 ground = GroundVelocity;
            var platformVelocity = new Vector3(ground.x, 0f, ground.z);
            Vector3 slide = _slide.Step(HorizontalVelocity - platformVelocity, _moveDirection, Time.fixedDeltaTime);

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
            return stanceSpeed * _modifiers.Speed;
        }

        private float CurrentAcceleration()
        {
            if (!IsGrounded) return _settings.Acceleration * _settings.AirControl;
            return _moveDirection.magnitude > 0.01f ? _settings.Acceleration : _settings.Deceleration;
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
    }
}
