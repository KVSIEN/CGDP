using UnityEngine;
using CGD.Impacts;

namespace CGD.Combat
{
    // Lands one hit a timeline's hit event found, whether straight away or after its hit group
    // picked it, so both paths deal, report and record a hit the same way.
    public static class ActionHits
    {
        public static void Apply(ActionContext ctx, Collider collider, IDamageable target, DamageInfo info,
                                 Vector3 point, Vector3 normal, bool pointHit, bool reportImpact)
        {
            if (pointHit) Hitbox.ApplyHit(collider, info, point);
            else          target.TakeDamage(info);

            if (reportImpact)
            {
                Vector3 facing = normal.sqrMagnitude > 0.0001f ? normal.normalized : -ctx.Forward;
                ImpactEvents.Report(point, facing, collider, ImpactKind.Melee);
            }
            ctx.RecordHit(target);
        }

        public static void Apply(ActionContext ctx, in OfferedHit hit) =>
            Apply(ctx, hit.Collider, hit.Target, hit.Info, hit.Point, hit.Normal, hit.PointHit, hit.ReportImpact);
    }
}
