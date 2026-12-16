namespace CGD.Stats
{
    // What one hit carries before it lands: its damage and how it is rolled, armor-piercing,
    // critical and status strength.
    public readonly struct HitStats
    {
        public HitStats(float damage, float armorPenetration, float criticalMultiplier,
                        float critChance, float statusChance, float statusDamage)
        {
            Damage             = damage;
            ArmorPenetration   = armorPenetration;
            CriticalMultiplier = criticalMultiplier;
            CritChance         = critChance;
            StatusChance       = statusChance;
            StatusDamage       = statusDamage;
        }

        public float Damage             { get; }
        // 0..1
        public float ArmorPenetration   { get; }
        // Never below 1: a crit doesn't weaken a hit.
        public float CriticalMultiplier { get; }
        public float CritChance         { get; }
        public float StatusChance       { get; }
        public float StatusDamage       { get; }
    }
}
