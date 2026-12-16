using System;

namespace CGD.Items
{
    // Per-stat facts the roller needs but that don't belong on the enum itself.
    //
    // LowerIsBetter is the one that makes authoring work: ranges are written as the
    // raw quantity they measure (reload 2.2-3.0 seconds, recoil 0.9-1.5), so for
    // those stats a *good* roll has to land near Min rather than Max. The roller
    // deals in desirability and inverts here, which keeps every category asset
    // readable as plain numbers.
    public static class ItemStatTraits
    {
        // Length of an array indexed by (int)stat: one past the highest value, not the number of
        // values, since the enum has gaps (an array sized by the count was too short for the last stat).
        public static readonly int Count = CountStats();

        private static int CountStats()
        {
            int highest = 0;
            foreach (ItemStat stat in Enum.GetValues(typeof(ItemStat)))
                highest = Math.Max(highest, (int)stat);
            return highest + 1;
        }

        public static bool LowerIsBetter(ItemStat stat) => stat switch
        {
            ItemStat.ReloadTime => true,
            ItemStat.Recoil     => true,
            ItemStat.Spread     => true,
            ItemStat.DrawTime   => true,
            ItemStat.Sway       => true,
            // Multipliers where less is better, so gear rolling them lands its best value at Min.
            ItemStat.SwapTime      => true,
            ItemStat.CastTime      => true,
            ItemStat.ItemUseTime   => true,
            ItemStat.InteractTime  => true,
            ItemStat.DodgeCooldown => true,
            ItemStat.Noise         => true,
            ItemStat.Visibility    => true,
            _                   => false,
        };

        // Converts a 0..1 desirability into a 0..1 position inside the stat's range.
        public static float ToRangePosition(ItemStat stat, float desirability) =>
            LowerIsBetter(stat) ? 1f - desirability : desirability;
    }
}
