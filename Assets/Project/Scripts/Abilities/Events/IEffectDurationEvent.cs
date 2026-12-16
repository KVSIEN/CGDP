namespace CGD.Abilities
{
    // An action event that leaves something lasting on its targets (a buff), so a timeline ability can
    // tell the HUD and enemy visuals how long its effect shows (Ability.EffectDuration).
    public interface IEffectDurationEvent
    {
        // Game seconds what it leaves lasts; 0 = nothing lasting.
        float EffectSeconds { get; }
    }
}
