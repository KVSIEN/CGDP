using UnityEngine;

namespace CGD.Combat
{
    // A hit an event in a hit group found this tick, held until every event has ticked so the
    // group can pick which of its volumes lands (see HitGroups).
    public readonly struct OfferedHit
    {
        public readonly int         Group;
        public readonly int         Priority;
        public readonly IDamageable Target;
        public readonly Collider    Collider;
        public readonly Vector3     Point;
        public readonly Vector3     Normal;
        public readonly DamageInfo  Info;
        // Through the hitbox struck (regions, headshots) rather than an area hit on the target.
        public readonly bool        PointHit;
        // A melee contact: reported for impact effects.
        public readonly bool        ReportImpact;

        public OfferedHit(int group, int priority, in ShapeHit hit, DamageInfo info, bool pointHit, bool reportImpact)
        {
            Group        = group;
            Priority     = priority;
            Target       = hit.Target;
            Collider     = hit.Collider;
            Point        = hit.Point;
            Normal       = hit.Normal;
            Info         = info;
            PointHit     = pointHit;
            ReportImpact = reportImpact;
        }
    }
}
