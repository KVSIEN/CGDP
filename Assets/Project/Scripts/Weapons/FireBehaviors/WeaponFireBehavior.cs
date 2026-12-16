using System.Collections.Generic;
using UnityEngine;
using CGD.Combat;
using CGD.Impacts;

namespace CGD.Weapons
{
    public abstract class WeaponFireBehavior : ScriptableObject
    {
        // Shared by every Magnetized shot; shots resolve one at a time on the main thread.
        private static readonly List<IDamageable> PiercedTargets = new();

        public abstract void Execute(FireContext ctx);

        // The one place a fire behavior turns weapon stats into a DamageInfo. Falloff for
        // hitscan and pellets goes through the damageScale; projectiles pass 1f and carry
        // the info forward until impact.
        protected static DamageInfo BuildDamageInfo(in FireContext ctx, float damageScale = 1f)
        {
            WeaponData d = ctx.Data;
            return new DamageInfo(ctx.Damage * damageScale, ctx.ArmorPenetration, d.DamageType,
                                  ctx.CriticalMultiplier, ctx.Source, d.OnHitEffects, bonuses: ctx.Bonuses);
        }

        // A weapon's range stats as a curve, so a shot resolved instantly and one resolved
        // mid-flight by a projectile scale damage by distance the same way.
        protected static DamageFalloff FalloffOf(in FireContext ctx)
        {
            float scale = Scale(ctx.RangeScale);
            return new(ctx.Data.RangeOptimal * scale, ctx.Data.RangeFalloffEnd * scale, ctx.Data.DamageFalloffMin);
        }

        protected static float MaxRangeOf(in FireContext ctx) => ctx.Data.EffectiveMaxRange * Scale(ctx.RangeScale);

        // Launch speed for this shot: the weapon's (charge included) times its speed scale.
        protected static float ProjectileSpeedOf(in FireContext ctx) =>
            ctx.Data.GetProjectileSpeed(ctx.Charge) * Scale(ctx.ProjectileSpeedScale);

        // How one round of this shot flies: the weapon's own ballistics at the shot's charge.
        // Every round of a shot flies the same, so a multi-round behavior builds this once.
        protected static ProjectileShot ShotOf(in FireContext ctx, Projectile prefab)
        {
            WeaponData d = ctx.Data;
            return new ProjectileShot(prefab, ProjectileSpeedOf(ctx), d.GetProjectileGravity(ctx.Charge),
                                      d.ProjectileLifetime, d.ProjectileInstantHitTime);
        }

        // Scales left unset (0) count as 1, so a context built without them fires as authored.
        private static float Scale(float scale) => scale > 0f ? scale : 1f;

        protected static void FireHitscanRay(in FireContext ctx, Vector3 direction)
        {
            if (ctx.PierceDamageKept > 0f)
            {
                FirePiercingRay(ctx, direction);
                return;
            }

            float range  = MaxRangeOf(ctx);
            bool  didHit = ShotRay.Cast(ctx.Origin, direction, out RaycastHit hit, range, ctx.Data.HitMask);

            if (ctx.DebugDraw)
                DrawShot(ctx, didHit ? hit.point : DebugOrigin(ctx) + direction * range, didHit);

            if (didHit) ApplyHitDamage(hit, ctx);
        }

        // Magnetized: one instant ray that hits every target along it once (an enemy's head and
        // body hitboxes count as one), each keeping less damage than the last, and stops at the
        // first thing it can't damage.
        private static void FirePiercingRay(in FireContext ctx, Vector3 direction)
        {
            float range = MaxRangeOf(ctx);
            var   trace = new ShotTrace(ctx.Origin, direction, range, ctx.Data.HitMask);

            DamageFalloff falloff = FalloffOf(ctx);
            float kept = 1f;
            float end  = range;
            PiercedTargets.Clear();

            while (trace.Next(out RaycastHit hit))
            {
                IDamageable target = Hitbox.FindDamageable(hit.collider);
                if (target != null && PiercedTargets.Contains(target)) continue;

                ImpactEvents.Report(hit.point, hit.normal, hit.collider, ImpactKind.Bullet, ctx.Source);
                if (target == null)
                {
                    end = hit.distance;
                    break;
                }

                PiercedTargets.Add(target);
                Hitbox.ApplyHit(hit.collider, BuildDamageInfo(ctx, falloff.Evaluate(hit.distance) * kept), hit.point);
                kept *= ctx.PierceDamageKept;
            }

            if (ctx.DebugDraw)
                DrawShot(ctx, ctx.Origin + direction * end, PiercedTargets.Count > 0 || end < range);
            PiercedTargets.Clear();
        }

        // The debug line of a hitscan shot, from the muzzle when there is one.
        private static Vector3 DebugOrigin(in FireContext ctx) => ctx.Muzzle != null ? ctx.Muzzle.position : ctx.Origin;

        private static void DrawShot(in FireContext ctx, Vector3 end, bool didHit) =>
            Debug.DrawLine(DebugOrigin(ctx), end, didHit ? ctx.DebugHitColor : ctx.DebugMissColor, ctx.DebugLineDuration);

        protected static void ApplyHitDamage(RaycastHit hit, in FireContext ctx)
        {
            float falloff = FalloffOf(ctx).Evaluate(hit.distance);
            Hitbox.ApplyHit(hit.collider, BuildDamageInfo(ctx, falloff), hit.point);
            ImpactEvents.Report(hit.point, hit.normal, hit.collider, ImpactKind.Bullet, ctx.Source);
        }

        // Resolves one round in two stages. The stretch it would cross within a frame or two
        // resolves as a plain raycast, so point-blank fire registers on the frame the trigger
        // breaks; past that the shot becomes a real projectile that sweeps its own path each
        // frame. Both stages run along the same ray and share one falloff curve, so where a
        // shot happens to change hands is invisible to the player.
        protected static void FireProjectileShot(in FireContext ctx, Vector3 direction, in ProjectileShot shot)
        {
            if (!shot.IsValid) return;

            // Magnetized: no flight at all — the round arrives instantly, in a straight line.
            if (ctx.PierceDamageKept > 0f)
            {
                FirePiercingRay(ctx, direction);
                return;
            }

            float maxRange     = MaxRangeOf(ctx);
            float instantRange = Mathf.Min(shot.Speed * shot.InstantHitTime, maxRange);

            if (instantRange > 0f &&
                ShotRay.Cast(ctx.Origin, direction, out RaycastHit hit, instantRange, ctx.Data.HitMask))
            {
                ApplyHitDamage(hit, ctx);
                return;
            }

            // Nothing that close, so hand the rest of the flight to a projectile starting where
            // the raycast stopped — the two stages neither overlap nor leave a gap.
            Vector3 origin = ctx.Origin + direction * instantRange;
            Projectile.Spawn(shot.Prefab.gameObject, origin, new ProjectileLaunch
            {
                Damage            = BuildDamageInfo(ctx),
                Velocity          = direction * shot.Speed,
                Gravity           = shot.Gravity,
                Lifetime          = shot.Lifetime,
                MaxDistance       = maxRange,
                HitMask           = ctx.Data.HitMask,
                Falloff           = FalloffOf(ctx),
                DistanceTravelled = instantRange,
            });
        }
    }
}
