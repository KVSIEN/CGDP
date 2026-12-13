using System;
using UnityEngine;

namespace CGD.Combat
{
    // Turning toward the nearest character the shot can hurt, within a cone ahead of it.
    [Serializable]
    public class ProjectileHoming
    {
        [Tooltip("Degrees per second it can turn toward its target (0 = no homing)")]
        [Min(0f)] public float TurnRate = 0f;
        [Tooltip("Metres it looks for a target within")]
        [Min(0f)] public float Range = 20f;
        [Tooltip("Half-angle in degrees of the cone ahead it looks in (180 = all round)")]
        [Range(0f, 180f)] public float Cone = 60f;
        [Tooltip("Seconds of straight flight before it starts seeking")]
        [Min(0f)] public float Delay = 0.1f;

        public bool Enabled => TurnRate > 0f && Range > 0f;
    }
}
