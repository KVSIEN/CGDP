using UnityEngine;

namespace CGD.Combat
{
    // Finds who a projectile seeks or reacts to: the nearest living character its shot can hurt.
    // Props and other plain damageables are never targets. One shared buffer: queries run on the
    // main thread one at a time.
    public static class ProjectileTargeting
    {
        private static readonly Collider[] Overlap = new Collider[48];

        // The nearest such character within `range` and within `cone` degrees of `forward`
        // (180 = any direction), through the collider of it nearest `position`. `ignore` is the
        // shooter's own body.
        public static bool TryFind(Vector3 position, Vector3 forward, float range, float cone, LayerMask mask,
                                   DamageSource source, Transform ignore, out Collider target)
        {
            target = null;
            int   count   = Physics.OverlapSphereNonAlloc(position, range, Overlap, mask, QueryTriggerInteraction.Ignore);
            float minDot  = Mathf.Cos(cone * Mathf.Deg2Rad);
            bool  anyWay  = cone >= 180f || forward.sqrMagnitude < 0.0001f;
            float nearest = float.MaxValue;

            for (int i = 0; i < count; i++)
            {
                Collider candidate = Overlap[i];
                if (ignore != null && candidate.transform.IsChildOf(ignore)) continue;
                if (!IsHostile(candidate, source)) continue;

                Vector3 toward   = candidate.bounds.center - position;
                float   distance = toward.sqrMagnitude;
                if (distance >= nearest) continue;
                if (!anyWay && Vector3.Dot(forward.normalized, toward.normalized) < minDot) continue;

                nearest = distance;
                target  = candidate;
            }
            return target != null;
        }

        // Still worth chasing: alive and hurtable by the shot.
        public static bool IsHostile(Collider collider, DamageSource source) =>
            collider != null && collider.gameObject.activeInHierarchy &&
            Hitbox.FindDamageable(collider) is HealthManager health && !health.IsDead && health.CanBeDamagedBy(source);
    }
}
