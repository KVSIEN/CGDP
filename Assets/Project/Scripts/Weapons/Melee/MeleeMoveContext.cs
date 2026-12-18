namespace CGD.Weapons
{
    // What the wielder is doing as an attack starts, for the moves that only open from it.
    public readonly struct MeleeMoveContext
    {
        public readonly bool  Airborne;
        public readonly bool  Sprinting;
        // Seconds since the last dodge ended (infinity = none yet).
        public readonly float SinceDodge;

        public MeleeMoveContext(bool airborne, bool sprinting, float sinceDodge)
        {
            Airborne   = airborne;
            Sprinting  = sprinting;
            SinceDodge = sinceDodge;
        }

        public static MeleeMoveContext Standing => new(false, false, float.PositiveInfinity);
    }
}
