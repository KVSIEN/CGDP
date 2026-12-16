using UnityEngine;

namespace CGD.Player
{
    // The slide's rules, apart from the body that performs it: how fast it launches, how it
    // loses speed and bends, and when it ends. PlayerMovement feeds it the velocity relative to
    // the ground and applies what it returns.
    public sealed class SlideMotion
    {
        // A slide needs this share of sprint speed to start.
        public const float StartSpeedShare = 0.75f;

        private readonly PlayerMovementSettings _settings;
        private float _timeLeft;

        public SlideMotion(PlayerMovementSettings settings) => _settings = settings;

        public bool IsActive { get; private set; }

        public bool CanStart(float speed, float speedScale) =>
            speed >= _settings.SprintSpeed * StartSpeedShare * speedScale;

        // The velocity the slide launches with: along the way the player is moving (or `fallback`
        // when standing still), at sprint speed plus the boost at least.
        public Vector3 Start(Vector3 velocity, Vector3 fallback, float speedScale)
        {
            IsActive  = true;
            _timeLeft = _settings.SlideDuration;

            Vector3 direction = velocity.sqrMagnitude > 0.01f ? velocity.normalized : fallback;
            float speed = Mathf.Max(velocity.magnitude, _settings.SprintSpeed * speedScale)
                        + _settings.SlideBoost * speedScale;
            return direction * speed;
        }

        // Constant friction, so the slide keeps its pace and then runs out. A held direction
        // (`wish`, unit or zero) bends it.
        public Vector3 Step(Vector3 velocity, Vector3 wish, float dt)
        {
            if (wish.sqrMagnitude > 0.01f)
                velocity = Vector3.RotateTowards(velocity, wish, _settings.SlideSteer * Mathf.Deg2Rad * dt, 0f);

            return Vector3.MoveTowards(velocity, Vector3.zero, _settings.SlideDeceleration * dt);
        }

        // Ticks the timer; ends the slide when it runs out, gets too slow, or the player lets go
        // of crouch or leaves the ground.
        public void Tick(float speed, bool crouchHeld, bool grounded, float dt)
        {
            if (!IsActive) return;

            _timeLeft -= dt;
            if (_timeLeft <= 0f || speed < _settings.SlideMinSpeed || !crouchHeld || !grounded)
                IsActive = false;
        }

        public void Stop() => IsActive = false;
    }
}
