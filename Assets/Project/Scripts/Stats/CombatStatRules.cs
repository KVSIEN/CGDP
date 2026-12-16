using UnityEngine;
using CGD.Items;

namespace CGD.Stats
{
    // The offensive stats as the values an attack uses, with their floors and caps (movement is
    // in MovementStatRules, acting and stealth in PlayerStatRules). Guns, melee and enemies pass
    // the value their own data and attachments give, and get it back with the character's buffs
    // and debuffs applied: the one place a reload can't reach zero or a hit's armor penetration
    // can't pass 100%. Each takes the character's CharacterStats, or null for a plain character.
    public static class CombatStatRules
    {
        private const float MinSpeed = 0.1f;

        // `basis` (from the weapon or attack) with the character's modifiers applied to each part.
        public static HitStats Hit(CharacterStats stats, HitStats basis) => new(
            stats.Resolve(ItemStat.Damage, basis.Damage),
            Mathf.Clamp01(stats.Resolve(ItemStat.ArmorPenetration, basis.ArmorPenetration)),
            Mathf.Max(1f, stats.Resolve(ItemStat.CritDamage, basis.CriticalMultiplier)),
            stats.Resolve(ItemStat.CritChance, basis.CritChance),
            stats.Resolve(ItemStat.StatusChance, basis.StatusChance),
            stats.Resolve(ItemStat.StatusDamage, basis.StatusDamage));

        // Rounds per minute; a weapon always fires.
        public static float FireRate(CharacterStats stats, float roundsPerMinute) =>
            Mathf.Max(1f, stats.Resolve(ItemStat.FireRate, roundsPerMinute));

        // How fast a melee attack plays (1 = as authored): divides its phases.
        public static float AttackSpeed(CharacterStats stats, float speed) =>
            Mathf.Max(MinSpeed, stats.Resolve(ItemStat.FireRate, speed));

        public static float ReloadTime(CharacterStats stats, float seconds) =>
            Mathf.Max(MinSpeed, stats.Resolve(ItemStat.ReloadTime, seconds));

        // Scales of the weapon's own range and projectile speed (base 1).
        public static float RangeScale(CharacterStats stats, float scale) =>
            Mathf.Max(MinSpeed, stats.Resolve(ItemStat.Range, scale));

        public static float ProjectileSpeedScale(CharacterStats stats, float scale) =>
            Mathf.Max(MinSpeed, stats.Resolve(ItemStat.ProjectileSpeed, scale));

        // Perks can take recoil and spread away entirely, but never make them negative.
        public static float RecoilScale(CharacterStats stats, float scale) =>
            Mathf.Max(0f, stats.Resolve(ItemStat.Recoil, scale));

        public static float SpreadScale(CharacterStats stats, float scale) =>
            Mathf.Max(0f, stats.Resolve(ItemStat.Spread, scale));
    }
}
