using System;

namespace CGD.Abilities
{
    // Which parts of an effect event a cast's power (resource scaling and Ability Power) multiplies.
    // Chosen per event, so one timeline can heal for more while its buff stays the same.
    [Flags]
    public enum PowerScaling
    {
        None = 0,
        // Health, shield and plating given back.
        Restore = 1 << 0,
        // How long the timed stat buff lasts.
        BuffTime = 1 << 1,
        // How big the buff's changes are (flat and percentage modifiers; an override stays as set).
        BuffStrength = 1 << 2,
    }
}
