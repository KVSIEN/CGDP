using CGD.Targeting;

namespace CGD.Abilities
{
    // An action event that picks its targets with a selector, so a timeline ability can answer what
    // a hand-written one did: where its hitbox is (enemy visuals), whether it depends on where the
    // caster aims (an enemy turns to its target first) and what it gives back (a support ally
    // goes only to those short of it).
    public interface IAbilityTargeting
    {
        TargetArea Area { get; }
        bool ChecksAim { get; }
        // What it gives each target back; None for an event that only hurts.
        RestoreKinds Restores { get; }
    }
}
