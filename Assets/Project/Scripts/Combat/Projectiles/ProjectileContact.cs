using System;
using UnityEngine;

namespace CGD.Combat
{
    // What a projectile does when it meets scenery. A character it hits always takes the hit and
    // ends the flight there (unless the launch lets it pierce), whatever this says.
    [Serializable]
    public class ProjectileContact
    {
        public enum Mode
        {
            // Ends its flight where it lands.
            Stop,
            // Rebounds off scenery, slowing with each bounce, until it runs out of bounces.
            Bounce,
            // Stays where it struck, riding along with whatever it stuck to (an arrow, a sticky bomb).
            Stick,
        }

        public Mode On = Mode.Stop;
        [Tooltip("Bounces before the next contact stops it (Bounce)")]
        [Min(0)] public int MaxBounces = 3;
        [Tooltip("Share of its speed kept after each bounce (Bounce)")]
        [Range(0f, 1f)] public float Bounciness = 0.6f;
        [Tooltip("Hit rigidbodies get this impulse along its flight on contact (0 = none)")]
        [Min(0f)] public float ImpactForce = 0f;
    }
}
