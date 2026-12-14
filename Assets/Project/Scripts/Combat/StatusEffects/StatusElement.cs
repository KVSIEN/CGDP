namespace CGD.Combat
{
    // The kind of status an effect is, whatever asset it is: Ice, Cryo and Void Frost are all
    // Frost; Lightning and Shock are both Shock. Gameplay tags respond to a kind rather than to each
    // asset, so a new fire effect is covered by every tag that already reacts to Fire.
    // Values are serialized as numbers: append new kinds, never reorder.
    public enum StatusElement
    {
        None    = 0,
        Fire    = 1,
        Frost   = 2,
        Shock   = 3,
        Toxic   = 4,
        Bleed   = 5,
        Drain   = 6,
        Curse   = 7,
        Jam     = 8,
        // Holding the body back: stuns, dazes, slows, grabs and latches.
        Control = 9,
    }
}
