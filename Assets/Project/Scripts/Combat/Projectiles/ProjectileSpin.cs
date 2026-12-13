using System;
using UnityEngine;

namespace CGD.Combat
{
    // Which way a projectile's body points while it flies.
    [Serializable]
    public class ProjectileSpin
    {
        public enum Mode
        {
            // Nose along its flight (a bullet, an arrow, a rocket).
            FaceVelocity,
            // Nose along its flight, rolling around it (a rifled shell, a drill).
            Spiral,
            // Turning end over end about an axis picked at launch (a thrown axe, debris).
            Tumble,
            // Kept as it was spawned (a ball, an orb).
            Fixed,
        }

        public Mode  Facing = Mode.FaceVelocity;
        [Tooltip("Degrees per second it rolls (Spiral) or tumbles (Tumble)")]
        public float Rate = 720f;
    }
}
