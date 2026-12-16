using UnityEngine;

namespace CGD.Player
{
    // How the player's horizontal velocity changes while airborne. A jump carries the speed it
    // took off with (sprinting needs the ground, so without this a sprint jump would fall back
    // to walking pace mid-air); input only steers it, and with none it glides on under light drag.
    // Speed past the take-off speed (a blast, a jump pad) bleeds off toward it as it always did.
    public static class AirSteering
    {
        // `wish` is the unit input direction, or zero. `rate` is the exponential ease rate (1/s).
        public static Vector3 Step(Vector3 velocity, Vector3 wish, float stanceSpeed, float takeoffSpeed,
                                   float rate, float drag, float dt)
        {
            bool steering = wish.sqrMagnitude > 0.0001f;
            Vector3 target = steering
                ? wish * Mathf.Max(stanceSpeed, takeoffSpeed)
                : Vector3.ClampMagnitude(velocity, takeoffSpeed);

            float ease = 1f - Mathf.Exp(-rate * dt);
            Vector3 next = Vector3.Lerp(velocity, target, ease);
            return steering ? next : next * Mathf.Exp(-drag * dt);
        }
    }
}
