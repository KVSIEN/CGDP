using UnityEngine;
using CGD.Combat;
using CGD.Core;
using CGD.Input;
using CGD.Settings;
using CGD.Stats;

namespace CGD.Player
{
    // Jumping, gravity and the fall-speed cap.
    public partial class PlayerMovement
    {
        private void HandleJump()
        {
            if (!_jumpBuffer.IsReady && !_coyote.IsReady)
            {
                // Off a rising lift the jump starts from its speed, so the cab doesn't catch the jumper up.
                float v = Mathf.Sqrt(2f * _settings.JumpHeight * _modifiers.JumpHeight * -Physics.gravity.y * _settings.GravityScale);
                _rb.linearVelocity = VelocityWithY(v + Mathf.Max(0f, GroundVelocity.y));
                _jumpBuffer.Reset();
                _coyote.Reset();
                _jumpedThisStep = true;
            }
        }

        private void ApplyGravity()
        {
            if (IsGrounded)
            {
                // Keep a small constant downward velocity so the player stays pressed
                // onto slopes. Only applied when already moving down so jumps are unaffected.
                if (_ground.Lift == null)
                {
                    if (_rb.linearVelocity.y < 0f)
                        _rb.linearVelocity = VelocityWithY(GroundPress);
                    return;
                }

                // On a lift the same, measured against the cab: the rider moves with it up or
                // down (faster down than the press alone would carry them) unless they jumped.
                if (!_jumpedThisStep)
                    _rb.linearVelocity = VelocityWithY(_ground.Lift.Velocity.y + GroundPress);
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
    }
}
