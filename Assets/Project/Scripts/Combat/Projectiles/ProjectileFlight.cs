using System;
using UnityEngine;

namespace CGD.Combat
{
    // How a projectile moves through the air: how heavily it drops, how quickly the air slows it,
    // and whether it pushes itself along like a rocket.
    [Serializable]
    public class ProjectileFlight
    {
        [Tooltip("Multiplier on the launcher's gravity: 0 floats, 2 drops twice as fast")]
        [Min(0f)] public float GravityScale = 1f;
        [Tooltip("m/s² of extra drop on top of the launcher's, so a heavy round falls even from a launcher that fires straight")]
        [Min(0f)] public float ExtraGravity = 0f;
        [Tooltip("Share of its speed the air takes away per second (0 = none; 1 ≈ loses 63% a second). Light, wide rounds want more")]
        [Min(0f)] public float Drag = 0f;

        [Header("Thrust")]
        [Tooltip("m/s² it accelerates along its heading, like a rocket motor (0 = none)")]
        [Min(0f)] public float Thrust = 0f;
        [Tooltip("Seconds the motor burns before it coasts (0 = the whole flight)")]
        [Min(0f)] public float ThrustTime = 0f;
        [Tooltip("Fastest it can go, in m/s (0 = no limit)")]
        [Min(0f)] public float MaxSpeed = 0f;

        public float GravityFor(float launchGravity) => launchGravity * GravityScale + ExtraGravity;
        public bool  ThrustsAt(float age) => Thrust > 0f && (ThrustTime <= 0f || age < ThrustTime);
    }
}
