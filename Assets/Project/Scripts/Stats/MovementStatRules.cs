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

        public static float Speed(ModifierSet<ItemStat> stats)         => Resolve(stats, ItemStat.MovementSpeed, MinSpeedScale);
        public static float JumpHeight(ModifierSet<ItemStat> stats)    => Resolve(stats, ItemStat.JumpHeight,    MinScale);
        public static float DodgeDistance(ModifierSet<ItemStat> stats) => Resolve(stats, ItemStat.DodgeDistance, MinScale);
        public static float DodgeCooldown(ModifierSet<ItemStat> stats) => Resolve(stats, ItemStat.DodgeCooldown, MinSpeedScale);
        public static float ClimbSpeed(ModifierSet<ItemStat> stats)    => Resolve(stats, ItemStat.ClimbSpeed,    MinScale);

        private static float Resolve(ModifierSet<ItemStat> stats, ItemStat stat, float floor) =>
            stats == null ? 1f : Mathf.Max(floor, stats.Apply(stat, 1f));
    }
}
