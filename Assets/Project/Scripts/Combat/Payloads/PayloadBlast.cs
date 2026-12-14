using System;
using UnityEngine;
using CGD.Audio;

namespace CGD.Combat
{
    // A payload's explosion. The damage is whatever set the payload off carries (a round's hit, a
    // barrel's own damage); a character struck directly by the round isn't hit a second time.
    [Serializable]
    public class PayloadBlast
    {
        [Tooltip("Metres around where it goes off that are hurt (0 = whatever set it off decides, e.g. a launch's blast radius)")]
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
        [Tooltip("Pooled prefab with an ExplosionFlash (Prefabs/VFX/ExplosionFlash), swelling to the blast radius. Empty = none")]
        public GameObject Flash;
        public Color FlashColor = new(1f, 0.6f, 0.2f, 0.8f);

        public float RadiusOr(float fallback) => Radius > 0f ? Radius : fallback;

        // The explosion at `hit`, `radius` wide; scenery in the hit mask shelters whoever is wholly behind it.
        public ExplosionRequest Request(in PayloadHit hit, Vector3 centre, float radius) => new()
        {
            Centre       = centre,
            Radius       = radius,
            Damage       = hit.Damage,
            EdgeFalloff  = 1f - EdgeDamage,
            HitMask      = hit.HitMask,
            CoverMask    = hit.HitMask,
            Ignore       = hit.Owner,
            Spared       = hit.Spared,
            PushForce    = PushForce,
            Sound        = Sound,
            NoiseRadius  = NoiseRadius,
            CameraTrauma = CameraTrauma,
            ShakeRadius  = ShakeRadius,
            Flash        = Flash,
            FlashColor   = FlashColor,
        };
    }
}
