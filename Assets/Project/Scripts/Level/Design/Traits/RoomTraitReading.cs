using UnityEngine;
using CGD.Core;

namespace CGD.Level
{
    // A room's RoomTraitMeasure scores, and its mix of the three traits. Each trait's share of the
    // floor is turned into units on its own scale (RoomTraitMeasure.FullShareOf: so much floor is
    // one full unit of it), and a trait's level is its part of the room's units, by the 60-30-10
    // rule (ConceptShare): about a tenth Low, three tenths Medium, six tenths High. Besides the
    // traits it keeps how narrow the room is and its longest lane: they set no level, but the
    // Room Lab's checks and sweeps still read them.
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

        public float ShareOf(RoomTrait trait) => trait switch
        {
            RoomTrait.Concealment => ConcealedShare,
            RoomTrait.Cover       => CoveredShare,
            _                     => HazardShare,
        };

        // The trait's amount on its own scale: 1 is its full share of the floor.
        public float UnitsOf(RoomTrait trait) => ShareOf(trait) / RoomTraitMeasure.FullShareOf(trait);

        // All three traits' units together: how much the room offers, whatever the mix.
        public float TotalUnits => UnitsOf(RoomTrait.Concealment) + UnitsOf(RoomTrait.Cover) + UnitsOf(RoomTrait.Hazards);

        // The trait's part of the room's units, 0–1 (0 in a room that offers none of them).
        public float MixOf(RoomTrait trait)
        {
            float total = TotalUnits;
            return total > 0f ? UnitsOf(trait) / total : 0f;
        }

        public TraitPriority LevelOf(RoomTrait trait) => (TraitPriority)(int)Mathf.Floor(PositionOf(trait));

        // Where a trait's part of the mix lies on a scale of levels: Low is 0 up to 1, Medium 1 up
        // to 2, High 2 up to 3, with its progress through its band as the fraction. The level is the
        // whole part. A position says how close a room is to the next level, which the level alone
        // can't: it is what lets generation tell a nearly-right room from a far-off one.
        public float PositionOf(RoomTrait trait)
        {
            float mix = MixOf(trait);
            return mix < ConceptShare.LowTop    ? Along(mix, 0f, ConceptShare.LowTop)
                 : mix < ConceptShare.MediumTop ? 1f + Along(mix, ConceptShare.LowTop, ConceptShare.MediumTop)
                 : 2f + Along(mix, ConceptShare.MediumTop, 1f);
        }

        private static float Along(float value, float from, float to) => Mathf.Min((value - from) / (to - from), Almost);
    }
}
