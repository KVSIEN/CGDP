using UnityEngine;
using CGD.Core;

namespace CGD.Level
{
    // How generation follows a faction's priorities in its fight rooms: concealment props and the
    // faction's hazards are scaled by their priorities' 60-30-10 shares (ConceptShare), and the structure and the furnishing are each tried
    // from a few seeds, keeping the try whose measured traits miss the priorities least. A
    // furnishing that misses is then refined (RoomPlanRefiner): its cover moved about until it fits.
    // Try 0 is the room's own seed and only a strictly better try replaces it, so a room that
    // already fits is built exactly as it always was.
    public static class RoomTraitFit
    {
        // What a trait off its level costs at least, however close it is to the wanted one.
        private const float LevelOffGap = 0.01f;

        // Rooms that hold enemies: the ones a faction's priorities are about.
        public static bool IsFightRoom(RoomContentRule rule) => rule != null && rule.EnemyCount.Max > 0;

        public static bool Steers(RoomContentRule rule, FactionDesign design) => design != null && IsFightRoom(rule);

        // How many tries a room gets: several for a fight room a faction design holds, else one.
        public static int TriesFor(LevelRoom room, RoomContentRule rule, FactionDesign design, LevelBuildSettings settings) =>
            room.Landmark == null && Steers(rule, design) ? System.Math.Max(1, settings.PriorityTries) : 1;

        // The seed of one try: the room's own seed first, then seeds derived from it.
        public static Seed Try(Seed seed, int attempt) => attempt == 0 ? seed : seed.Derive("try").Derive(attempt);

        // Levels off target, summed over the traits, and one more when the room offers too little
        // or too much of them all together (MixBudget): 0 is a perfect fit. `countProps` false, for
        // a bare structure, judges only its cover's amount against what its share of the budget
        // asks for, since concealment and hazards come with its props; `countHazards` false leaves
        // hazards out of the mix's levels, for a design that places none.
        public static int Miss(RoomTraitReading reading, RoomTraitPriorities wanted, bool countProps = true, bool countHazards = true)
        {
            if (!countProps) return Outside(reading.UnitsOf(RoomTrait.Cover), CoverTarget(wanted)) > 0f ? 1 : 0;

            int miss = Off(reading, wanted, RoomTrait.Concealment) + Off(reading, wanted, RoomTrait.Cover);
            if (countHazards) miss += Off(reading, wanted, RoomTrait.Hazards);
            return Outside(reading.TotalUnits, RoomTraitMeasure.MixBudget) > 0f ? miss + 1 : miss;
        }

        // How far a room is from its priorities, as Miss but smooth: a trait off by a level counts
        // between 0 and 1 for how close it is to the wanted level, then 1 more for each further
        // level, and an amount outside its target by how far. It is 0 exactly when Miss is 0, so a
        // search can follow it where Miss, which only changes when a trait crosses a band, gives it
        // nothing to follow.
        public static float Gap(RoomTraitReading reading, RoomTraitPriorities wanted, bool countProps = true, bool countHazards = true)
        {
            if (!countProps) return AmountGap(reading.UnitsOf(RoomTrait.Cover), CoverTarget(wanted));

            float gap = TraitGap(reading, wanted, RoomTrait.Concealment) + TraitGap(reading, wanted, RoomTrait.Cover);
            if (countHazards) gap += TraitGap(reading, wanted, RoomTrait.Hazards);
            return gap + AmountGap(reading.TotalUnits, RoomTraitMeasure.MixBudget);
        }

        // The units of cover a room's share of the budget asks for.
        private static float CoverTarget(RoomTraitPriorities wanted) => ConceptShare.Of(wanted.Of(RoomTrait.Cover)) * RoomTraitMeasure.MixBudget;

        // How far `amount` lies outside MixSlack times either way of `target`, against the target; 0 within.
        private static float Outside(float amount, float target)
        {
            float low = target / RoomTraitMeasure.MixSlack, high = target * RoomTraitMeasure.MixSlack;
            return amount < low ? (low - amount) / target : amount > high ? (amount - high) / target : 0f;
        }

        private static float AmountGap(float amount, float target)
        {
            float outside = Outside(amount, target);
            return outside > 0f ? outside + LevelOffGap : 0f;
        }

        // The stream a try's furnishing is refined with (RoomPlanRefiner): its own, so refining
        // draws nothing from the one the furnishing was planned with.
        public static RandomStream Refinement(Seed attemptSeed) => attemptSeed.Derive("refine").Stream();

        private static int Off(RoomTraitReading reading, RoomTraitPriorities wanted, RoomTrait trait) =>
            System.Math.Abs((int)reading.LevelOf(trait) - (int)wanted.Of(trait));

        // The distance from the room's position on the trait's scale to the wanted level's band,
        // plus a little while the level is still wrong: a position on a band's edge belongs to the
        // next level, and a gap of 0 must mean no miss.
        private static float TraitGap(RoomTraitReading reading, RoomTraitPriorities wanted, RoomTrait trait)
        {
            int target = (int)wanted.Of(trait);
            if ((int)reading.LevelOf(trait) == target) return 0f;

            float position = reading.PositionOf(trait);
            float distance = position < target ? target - position : position - (target + 1);
            return Mathf.Max(distance, 0f) + LevelOffGap;
        }
    }
}
