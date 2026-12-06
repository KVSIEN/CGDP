namespace CGD.Level
{
    // The 60-30-10 rule every faction concept follows (ROOM_GENERATION.md › Realities): within a
    // group of three concepts, a faction gives its High one 60% of the group's share, its Medium
    // one 30% and its Low one 10%. So every faction gets the same total, and a Low concept is a
    // small accent, never absent. Fight rooms aim for this mix of their traits (RoomTraitReading),
    // and a leaning's level is how often it shows (a share of doorways, of elevation picks).
    public static class ConceptShare
    {
        public const float High   = 0.6f;
        public const float Medium = 0.3f;
        public const float Low    = 0.1f;

        // Halfway between neighbouring shares: a measured share below LowTop reads Low, below
        // MediumTop Medium, and above it High.
        public const float LowTop    = (Low + Medium) * 0.5f;
        public const float MediumTop = (Medium + High) * 0.5f;

        public static float Of(TraitPriority level) => level switch
        {
            TraitPriority.High => High,
            TraitPriority.Low  => Low,
            _                  => Medium,
        };

        // A level's share against Medium's: what counts authored at Medium are multiplied by.
        public static float ScaleOf(TraitPriority level) => Of(level) / Medium;
    }
}
