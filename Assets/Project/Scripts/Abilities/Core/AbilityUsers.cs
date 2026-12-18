using System;

namespace CGD.Abilities
{
    // Who an ability can be cast by. An ability needs parts only one kind of caster has (an enemy's
    // relocator, the player's reflector), so most work for both and a few for one only.
    [Flags]
    public enum AbilityUsers
    {
        None   = 0,
        Player = 1,
        Enemy  = 2,
        Anyone = Player | Enemy,
    }
}
