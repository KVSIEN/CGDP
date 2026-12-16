namespace CGD.Abilities
{
    // An action event that knows whether the caster could use it at all (a heal needs someone hurt, a
    // reflect needs a Reflector, a blink a way to teleport), so a timeline ability can stay unusable,
    // and keep its charge, when nothing in it would do anything. The same job CanExecute does for a
    // hand-written ability.
    public interface IAbilityGate
    {
        // True: it could act now. False: it couldn't. Null: no opinion (it depends on what earlier events
        // strike, or on who is around when it goes off).
        bool? CanAct(AbilityContext caster);
    }
}
