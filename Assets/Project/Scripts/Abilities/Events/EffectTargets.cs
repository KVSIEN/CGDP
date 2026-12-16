namespace CGD.Abilities
{
    // Who an effect event reaches.
    public enum EffectTargets
    {
        // The caster.
        Self,
        // Whoever this timeline's hit events have struck so far (a debuff or mark on what the blow landed on).
        Struck,
        // Whoever its TargetSelector picks (allies round the caster, the enemy under the crosshair).
        Selected,
    }
}
