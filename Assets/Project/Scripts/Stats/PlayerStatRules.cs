using UnityEngine;
using CGD.Items;

namespace CGD.Stats
{
    // The acting and stealth stats as scales, with their floors (see MovementStatRules for
    // movement). Systems ask here for "how long does this cast take" instead of reading the
    // stat and clamping it themselves. Each takes the character's CharacterStats, or null for
    // a plain character.
    public static class PlayerStatRules
    {
        private const float MinTimeScale = 0.1f;
        private const float MaxCooldownReduction = 0.75f;

        // Multiplies a cast's or use's authored time.
        public static float CastTime(CharacterStats stats)    => stats.Scale(ItemStat.CastTime,    MinTimeScale);
        public static float ItemUseTime(CharacterStats stats) => stats.Scale(ItemStat.ItemUseTime, MinTimeScale);

        // Multiplies an ability's cooldown: CooldownReduction from gear and buffs (0.1 = 10% shorter),
        // capped at 75% so a cooldown never vanishes.
        public static float CooldownScale(CharacterStats stats) =>
            1f - Mathf.Clamp(stats.Resolve(ItemStat.CooldownReduction, 0f), 0f, MaxCooldownReduction);

        // How long drawing a weapon takes: its own draw time with the wielder's DrawTime (seconds)
        // added, times the SwapTime scale (armor, perks, buffs, abilities), never negative.
        public static float SwapDuration(CharacterStats stats, float weaponDrawTime) =>
            Mathf.Max(0f, stats.Resolve(ItemStat.DrawTime, weaponDrawTime)) * stats.Scale(ItemStat.SwapTime, 0f);

        public static float HealingPower(CharacterStats stats) => stats.Scale(ItemStat.HealingPower, 0f);
        public static float ThrowSpeed(CharacterStats stats)   => stats.Scale(ItemStat.ThrowSpeed,   0.25f);

        // Scales the damage of every ability cast (and a tome's), on top of its own scaling.
        public static float AbilityPower(CharacterStats stats) => stats.Scale(ItemStat.AbilityPower, 0f);

        // Multiplies a hold-to-interact's time.
        public static float InteractTime(CharacterStats stats) => stats.Scale(ItemStat.InteractTime, MinTimeScale);

        // Multiplies how fast the view moves into and out of aiming.
        public static float AimSpeed(CharacterStats stats) => stats.Scale(ItemStat.AimSpeed, 0.25f);

        // Silent and invisible are possible, so no floor above 0.
        public static float Noise(CharacterStats stats)      => stats.Scale(ItemStat.Noise,      0f);
        public static float Visibility(CharacterStats stats) => stats.Scale(ItemStat.Visibility, 0f);
    }
}
