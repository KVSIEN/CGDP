using UnityEngine;

namespace CGD.Combat
{
    // One hit after mitigation: how much it took off (shield and health together),
    // whether it was critical, whether it landed on a blade's sweet spot and whether it killed.
    public readonly struct DamageReport
    {
        public DamageReport(HealthManager target, DamageSource source, float amount, Vector3 point, bool isCritical, bool killed, bool isSweetSpot = false)
        {
            Target     = target;
            Source     = source;
            Amount     = amount;
            Point      = point;
            IsCritical = isCritical;
            Killed     = killed;
            IsSweetSpot = isSweetSpot;
        }

        public HealthManager Target     { get; }
        public DamageSource  Source     { get; }
        public float         Amount     { get; }
        public Vector3       Point      { get; }
        public bool          IsCritical { get; }
        public bool          Killed     { get; }
        public bool          IsSweetSpot { get; }
    }
}
