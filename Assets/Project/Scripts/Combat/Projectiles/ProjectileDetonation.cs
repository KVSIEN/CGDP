using System.Collections.Generic;
using UnityEngine;
using CGD.Audio;
using CGD.CameraEffects;
using CGD.Core;

namespace CGD.Combat
{
    // What happens where a projectile goes off: its blast, the lingering zone its launch carries,
    // and the cluster of smaller rounds its profile scatters. Shared buffers: blasts resolve one
    // at a time on the main thread.
    public static class ProjectileDetonation
    {
        // Clusters of clusters stop here, so a profile that scatters copies of itself can't run away.
        private const int MaxGeneration = 3;
        private const float ClusterSpawnGap = 0.15f;

        private static readonly AreaHits Blast = new(32);
        private static readonly HashSet<Rigidbody> Pushed = new();

        // `normal` is the surface it struck (zero when it went off in the air); `heading` is the
        // way it was flying. `direct` is the character it struck, which its blast spares. `owner`
        // is the shooter's body, which its blast never reaches.
        public static void GoOff(in ProjectileLaunch launch, ProjectileProfile profile, Vector3 point, Vector3 normal,
                                 Vector3 heading, IDamageable direct, Transform owner)
        {
            bool    onSurface = normal.sqrMagnitude > 0.0001f;
            Vector3 centre    = onSurface ? point + normal * 0.1f : point;

            float radius = profile.Blast.RadiusOr(launch.BlastRadius);
            if (radius > 0f) Explode(launch, profile.Blast, centre, radius, direct, owner);

            LeaveZone(launch, point);
            Scatter(launch, profile.Cluster, centre, onSurface ? normal : heading);
        }

        // Hurts everyone else within the radius unless scenery shields them, so a round that lands
        // beside its target still counts.
        private static void Explode(in ProjectileLaunch launch, ProjectileBlast blast, Vector3 centre, float radius,
                                    IDamageable direct, Transform owner)
        {
            Blast.Gather(centre, radius, launch.HitMask, coverMask: launch.HitMask, ignore: owner);

            foreach (AreaHit hit in Blast.Hits)
            {
                if (hit.Target == direct) continue;
                DamageInfo info = blast.EdgeDamage < 1f
                    ? launch.Damage.WithDamageScale(Mathf.Lerp(1f, blast.EdgeDamage, hit.Distance / radius))
                    : launch.Damage;
                hit.Target.TakeDamage(info);
            }

            Push(centre, radius, blast.PushForce);

            blast.Sound.TryPlay(centre);
            if (blast.NoiseRadius > 0f)  Noise.Emit(centre, blast.NoiseRadius, launch.Damage.Source);
            if (blast.CameraTrauma > 0f) CameraImpulses.Emit(centre, blast.ShakeRadius, blast.CameraTrauma);
        }

        private static void Push(Vector3 centre, float radius, float force)
        {
            if (force <= 0f) return;

            Pushed.Clear();
            for (int i = 0; i < Blast.ColliderCount; i++)
            {
                Rigidbody body = Blast.ColliderAt(i).attachedRigidbody;
                if (body == null || body.isKinematic || !Pushed.Add(body)) continue;
                body.AddExplosionForce(force, centre, radius, 0.3f, ForceMode.Impulse);
            }
        }

        // The patch of ground it leaves (a poison spit's pool), sat on the floor below where it went
        // off, so a round that hits a wall or a body still leaves it underfoot.
        private static void LeaveZone(in ProjectileLaunch launch, Vector3 point)
        {
            if (launch.ZonePrefab == null || launch.Zone == null || launch.Zone.Radius <= 0f) return;

            Vector3 centre = point;
            if (Physics.Raycast(point + Vector3.up * 0.5f, Vector3.down, out RaycastHit ground, 3f, launch.HitMask, QueryTriggerInteraction.Ignore))
                centre = ground.point;

            GameObject go = PrefabPool.Spawn(launch.ZonePrefab, centre + Vector3.up * 0.02f, Quaternion.identity);
            if (go.TryGetComponent(out DamageZone zone))
                zone.Begin(launch.Zone, launch.Zone.Radius, launch.Damage.Source, launch.HitMask, launch.Damage.OnHitEffects);
        }

        // Its cluster rounds, scattered in a cone around `axis`. They leave no zone of their own:
        // the parent's already marks the spot.
        private static void Scatter(in ProjectileLaunch launch, ProjectileCluster cluster, Vector3 centre, Vector3 axis)
        {
            if (!cluster.Enabled || launch.Generation >= MaxGeneration) return;
            if (axis.sqrMagnitude < 0.0001f) axis = Vector3.up;

            for (int i = 0; i < cluster.Count; i++)
            {
                Vector3 direction = ConeDirection(axis.normalized, cluster.Spread);
                Projectile.Spawn(cluster.Prefab, centre + direction * ClusterSpawnGap, new ProjectileLaunch
                {
                    Damage      = launch.Damage.WithDamageScale(cluster.DamageShare),
                    Velocity    = direction * cluster.Speed,
                    Gravity     = launch.Gravity,
                    Lifetime    = cluster.Lifetime,
                    MaxDistance = Mathf.Infinity,
                    HitMask     = launch.HitMask,
                    HitRadius   = launch.HitRadius,
                    BlastRadius = cluster.BlastRadius,
                    Falloff     = DamageFalloff.None,
                    Profile     = cluster.Profile,
                    Generation  = launch.Generation + 1,
                });
            }
        }

        // A direction spread evenly over a cone of `halfAngle` degrees around `axis`.
        private static Vector3 ConeDirection(Vector3 axis, float halfAngle)
        {
            float cos = Mathf.Lerp(1f, Mathf.Cos(halfAngle * Mathf.Deg2Rad), Random.value);
            float sin = Mathf.Sqrt(Mathf.Max(0f, 1f - cos * cos));
            float turn = Random.value * Mathf.PI * 2f;
            var local = new Vector3(Mathf.Cos(turn) * sin, Mathf.Sin(turn) * sin, cos);
            return Quaternion.FromToRotation(Vector3.forward, axis) * local;
        }
    }
}
