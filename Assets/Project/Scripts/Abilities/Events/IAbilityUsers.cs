namespace CGD.Abilities
{
    // An action event that only works for some casters (a relocation needs an enemy's relocator, a
    // reflect the player's reflector). A timeline ability is usable by whoever every one of its events
    // allows, so gear can never hand the player an ability that would silently do nothing.
    public interface IAbilityUsers
    {
        AbilityUsers Users { get; }
    }
}
