using System;

namespace CGD.Abilities
{
    [Flags]
    public enum RestoreKinds
    {
        None    = 0,
        Health  = 1 << 0,
        Shield  = 1 << 1,
        Plating = 1 << 2,
    }
}
