using System;
using UnityEngine;

namespace CGD.Combat
{
    // Smaller rounds a projectile scatters when it goes off (a cluster bomb's bomblets, a splitting
    // bolt). They spread in a cone away from the surface it struck, or along its flight when it went
    // off in the air, and carry the parent's damage, source, hit mask and on-hit effects.
    // A cluster round can cluster again, a few generations deep at most. Part of a Payload.
    [Serializable]
    public class ProjectileCluster
    {
        // Clusters of clusters stop here, so a profile that scatters copies of itself can't run away.
        private const int   MaxGeneration = 3;
        private const float SpawnGap      = 0.15f;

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

        // Its rounds, scattered from `centre` away from the surface it went off against (or along
        // its heading in the air). They leave no zone of their own: the parent's already marks the spot.
        public void Scatter(in PayloadHit hit, Vector3 centre)
        {
            if (!Enabled || hit.Generation >= MaxGeneration) return;

            Vector3 axis = hit.OnSurface ? hit.Normal : hit.Heading;
            if (axis.sqrMagnitude < 0.0001f) axis = Vector3.up;

            for (int i = 0; i < Count; i++)
            {
                Vector3 direction = ConeDirection(axis.normalized, Spread);
                Projectile.Spawn(Prefab, centre + direction * SpawnGap, new ProjectileLaunch
                {
                    Damage      = hit.Damage.WithDamageScale(DamageShare),
                    Velocity    = direction * Speed,
                    Gravity     = hit.Gravity,
                    Lifetime    = Lifetime,
                    MaxDistance = Mathf.Infinity,
                    HitMask     = hit.HitMask,
                    HitRadius   = hit.HitRadius,
                    BlastRadius = BlastRadius,
                    Falloff     = DamageFalloff.None,
                    Profile     = Profile,
                    Generation  = hit.Generation + 1,
                });
            }
        }

        // A direction spread evenly over a cone of `halfAngle` degrees around `axis`.
        private static Vector3 ConeDirection(Vector3 axis, float halfAngle)
        {
            float cos  = Mathf.Lerp(1f, Mathf.Cos(halfAngle * Mathf.Deg2Rad), UnityEngine.Random.value);
            float sin  = Mathf.Sqrt(Mathf.Max(0f, 1f - cos * cos));
            float turn = UnityEngine.Random.value * Mathf.PI * 2f;
            var local  = new Vector3(Mathf.Cos(turn) * sin, Mathf.Sin(turn) * sin, cos);
            return Quaternion.FromToRotation(Vector3.forward, axis) * local;
        }
    }
}
