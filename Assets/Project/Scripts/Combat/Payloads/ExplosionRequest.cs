using UnityEngine;
using CGD.Audio;

namespace CGD.Combat
{
    // One explosion, fully resolved by whoever sets it off (a grenade, a projectile's payload,
    // a trap, a kamikaze), for Explosion.Detonate. Grouped so a dozen floats can't be transposed
    // silently at the call site; fields left unset mean "none".
    public struct ExplosionRequest
    {
        public Vector3     Centre;
        public float       Radius;
        // What a target right at the centre takes; it carries the source, type and status effects.
        public DamageInfo  Damage;
        // Share of the damage lost by the rim, lerped by distance: 0 = the same everywhere, 1 = nothing at the rim.
        public float       EdgeFalloff;
        public LayerMask   HitMask;
        // Scenery that shelters a target wholly behind it (AreaHits); empty = the blast reaches through walls.
        public LayerMask   CoverMask;
        // A body the blast never reaches (the one that set it off).
        public Transform   Ignore;
        // A target it leaves alone, already hit some other way (the one a round struck directly).
        public IDamageable Spared;
        // A target that would take no damage and no status is left alone rather than hit for nothing.
        public bool        SkipHarmless;

        // Explosion impulse on loose rigidbodies inside it (0 = none), sparing PushExempt.
        public float       PushForce;
        public Rigidbody   PushExempt;

        public SoundBank   Sound;
        public float       NoiseRadius;
        public float       CameraTrauma;
        public float       ShakeRadius;
        // A pooled ExplosionFlash prefab swelling to the blast radius, FlashOffset from the centre.
        public GameObject  Flash;
        public Color       FlashColor;
        public Vector3     FlashOffset;
    }
}
