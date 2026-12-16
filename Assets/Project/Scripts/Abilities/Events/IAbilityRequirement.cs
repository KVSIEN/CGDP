namespace CGD.Abilities
{
    // An action event the ability cannot be cast without: unlike an IAbilityGate, whose "yes" from any one
    // event is enough, a requirement that isn't met makes the whole timeline ability unusable (a discharge
    // needs a shield to spend, a burrow something to surface with), so its charge is kept.
    public interface IAbilityRequirement
    {
        bool IsMet(AbilityContext caster);
    }
}
