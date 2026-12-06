using UnityEngine;

namespace CGD.Level
{
    // A room's RoomTraitMeasure scores, and each trait's level by the measure's bands. Besides
    // the three traits it keeps how narrow the room is and its longest lane: they no longer set
    // a level, but the Room Lab's checks and sweeps still read them.
    public readonly struct RoomTraitReading
    {
        // How far through a level's band a score reads at most, so a position never reaches the next level's.
        private const float Almost = 0.999f;

        public RoomTraitReading(float concealedShare, float narrowShare, int longestLane, RectInt lane, bool laneHasCover,
                                float coveredShare = 0f, float hazardShare = 0f)
        {
            ConcealedShare = concealedShare;
            NarrowShare    = narrowShare;
            LongestLane    = longestLane;
            Lane           = lane;
            LaneHasCover   = laneHasCover;
            CoveredShare   = coveredShare;
            HazardShare    = hazardShare;
        }

        // Shares of the walkable floor, 0–1.
        public float   ConcealedShare { get; }
        public float   CoveredShare   { get; }
        public float   HazardShare    { get; }
        public float   NarrowShare    { get; }
        // Tiles, and the strip they make.
        public int     LongestLane    { get; }
        public RectInt Lane           { get; }
        public bool    LaneHasCover   { get; }

        public TraitPriority LevelOf(RoomTrait trait) => (TraitPriority)(int)Mathf.Floor(PositionOf(trait));

        // Where a trait's score lies on a scale of levels: Low is 0 up to 1, Medium 1 up to 2,
        // High 2 up to 3, with the score's progress through its band as the fraction. The level
        // is the whole part. A position says how close a room is to the next level, which the
        // level alone can't: it is what lets generation tell a nearly-right room from a far-off one.
        public float PositionOf(RoomTrait trait) => trait switch
        {
            RoomTrait.Concealment => SharePosition(ConcealedShare, RoomTraitMeasure.ConcealmentHighShare),
            RoomTrait.Hazards     => SharePosition(HazardShare, RoomTraitMeasure.HazardHighShare),
            _                     => CoveredShare < RoomTraitMeasure.CoverMediumShare ? Along(CoveredShare, 0f, RoomTraitMeasure.CoverMediumShare)
                                   : CoveredShare < RoomTraitMeasure.CoverHighShare
                                       ? 1f + Along(CoveredShare, RoomTraitMeasure.CoverMediumShare, RoomTraitMeasure.CoverHighShare)
                                       : 2f + Along(CoveredShare, RoomTraitMeasure.CoverHighShare, 1f),
        };

        // Props a few of which make a room: none is Low, any at all Medium, `high` and up High.
        private static float SharePosition(float share, float high) =>
            share <= 0f ? 0f
            : share < high ? 1f + Along(share, 0f, high)
            : 2f + Along(share, high, 2f * high);

        private static float Along(float value, float from, float to) => Mathf.Min((value - from) / (to - from), Almost);
    }
}
