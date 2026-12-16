namespace CGD.Combat
{
    // Common damage surface (implemented by HealthManager), so status effects and other
    // cross-cutting systems can resolve damage without caring what they hit.
    public interface IDamageable
    {
        float Armor { get; }
        // Temporary fractional reduction (0..1) applied on top of Armor when resolving
        // damage — e.g. Ice's armor-reduction stacks: the strongest source's. 0 = no reduction.
        float ArmorReductionPercent { get; }
        // Each source keeps its own reduction (0 clears it) and the strongest applies, so one effect
        // ending never cancels another's.
        void SetArmorReduction(object source, float fraction);
        float MaxHealth { get; }
        void TakeDamage(DamageInfo info);
    }
}
