using System;
using UnityEngine;

namespace CGD.Combat
{
    // Smaller rounds a projectile scatters when it goes off (a cluster bomb's bomblets, a splitting
    // bolt). They spread in a cone away from the surface it struck, or along its flight when it went
    // off in the air, and carry the parent's damage, source, hit mask and on-hit effects.
    // A cluster round can cluster again, a few generations deep at most.
    [Serializable]
    public class ProjectileCluster
    {
        [Tooltip("Prefab with a Projectile component for each round (empty = no cluster)")]
        public GameObject Prefab;
        [Tooltip("How each round behaves (empty = the prefab's own profile)")]
        public ProjectileProfile Profile;
        [Min(0)] public int Count = 0;
        [Tooltip("m/s each round leaves at")]
        [Min(0f)] public float Speed = 12f;
        [Tooltip("Half-angle in degrees of the cone they scatter in (180 = every way)")]
        [Range(0f, 180f)] public float Spread = 60f;
        [Tooltip("Share of the parent's damage each round deals")]
        [Min(0f)] public float DamageShare = 0.25f;
        [Tooltip("Metres of blast around each round (0 = none, unless its profile has one)")]
        [Min(0f)] public float BlastRadius = 0f;
        [Min(0.05f)] public float Lifetime = 3f;

        public bool Enabled => Prefab != null && Count > 0;
    }
}
