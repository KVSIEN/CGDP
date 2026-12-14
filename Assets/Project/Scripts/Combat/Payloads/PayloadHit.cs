using UnityEngine;

namespace CGD.Combat
{
    // Where, how hard and on whose behalf a payload goes off.
    public struct PayloadHit
    {
        public Vector3     Point;
        // The surface it went off against (zero in the air): the blast centre sits just off it and
        // a cluster scatters away from it.
        public Vector3     Normal;
        // The way it was travelling: a cluster scatters along it when there is no surface.
        public Vector3     Heading;
        // The hit it deals at the centre: source, type, status effects included.
        public DamageInfo  Damage;
        public LayerMask   HitMask;
        // The body that set it off, which its blast never reaches (a shooter, an exploding barrel itself).
        public Transform   Owner;
        // A target already hit some other way, which its blast leaves alone.
        public IDamageable Spared;
        // Blast radius when the payload's own is 0 (a launch's BlastRadius).
        public float       FallbackRadius;
        // Passed on to cluster rounds: their drop, thickness, and how many clusters deep they are.
        public float       Gravity;
        public float       HitRadius;
        public int         Generation;

        public bool OnSurface => Normal.sqrMagnitude > 0.0001f;
    }
}
