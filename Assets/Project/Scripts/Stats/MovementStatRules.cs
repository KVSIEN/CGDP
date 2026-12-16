using UnityEngine;
using CGD.Items;

namespace CGD.Stats
{
    // How the movement stats on a character's modifiers become scales: base 1, with a floor so
    // a stack of debuffs slows a character without ever freezing or reversing them. The one
    // place these floors live, so the player and enemies read MovementSpeed the same way.
    public static class MovementStatRules
    {
        private const float MinSpeedScale = 0.1f;
        private const float MinScale      = 0.25f;

        public static float Speed(ModifierSet<ItemStat> stats)         => StatReading.Scale(stats, ItemStat.MovementSpeed, MinSpeedScale);
        public static float JumpHeight(ModifierSet<ItemStat> stats)    => StatReading.Scale(stats, ItemStat.JumpHeight,    MinScale);
        public static float DodgeDistance(ModifierSet<ItemStat> stats) => StatReading.Scale(stats, ItemStat.DodgeDistance, MinScale);
        public static float DodgeCooldown(ModifierSet<ItemStat> stats) => StatReading.Scale(stats, ItemStat.DodgeCooldown, MinSpeedScale);

        // True for the stats MovementModifiers resolves, so it only recomputes when one of them changes.
        public static bool Affects(ItemStat stat) => stat is ItemStat.MovementSpeed or ItemStat.JumpHeight
            or ItemStat.DodgeDistance or ItemStat.DodgeCooldown or ItemStat.ClimbSpeed or ItemStat.SlowResistance;

        // A slow (1 = none, 0 = stopped) after the character's SlowResistance. A hard stop stays a
        // stop only for someone with no resistance; resistance is the gear's whole point.
        public static float Slow(ModifierSet<ItemStat> stats, float slow)
        {
            float resistance = stats == null ? 0f : Mathf.Clamp01(stats.Apply(ItemStat.SlowResistance, 0f));
            return 1f - (1f - slow) * (1f - resistance);
        }

        public static float ClimbSpeed(ModifierSet<ItemStat> stats)    => StatReading.Scale(stats, ItemStat.ClimbSpeed,    MinScale);
    }
}
