using System;
using UnityEngine;
using CGD.Audio;

namespace CGD.Combat
{
    // The area a projectile hurts when it goes off. The damage is the launch's own; a character
    // struck directly by the round isn't hit a second time by its blast.
    [Serializable]
    public class ProjectileBlast
    {
        [Tooltip("Metres around where it goes off that are hurt (0 = the launch's own blast radius, if any)")]
        [Min(0f)] public float Radius = 0f;
        [Tooltip("Share of the damage dealt at the rim; 1 = the same everywhere")]
        [Range(0f, 1f)] public float EdgeDamage = 1f;
        [Tooltip("Explosion impulse given to loose rigidbodies inside the blast (0 = none)")]
        [Min(0f)] public float PushForce = 0f;

        [Header("Feedback")]
        public SoundBank Sound;
        [Tooltip("Metres the blast can be heard by enemies (0 = silent)")]
        [Min(0f)] public float NoiseRadius = 0f;
        [Range(0f, 1f)] public float CameraTrauma = 0f;
        [Min(0f)] public float ShakeRadius = 15f;

        public float RadiusOr(float launchRadius) => Radius > 0f ? Radius : launchRadius;
    }
}
