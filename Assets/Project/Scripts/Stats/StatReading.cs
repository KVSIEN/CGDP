using UnityEngine;
using CGD.Items;

namespace CGD.Stats
{
    // How systems read a character's stats without each writing the same null check and floor.
    // A character with no CharacterStats just has its base values.
    public static class StatReading
    {
        // `baseValue` with every modifier on the character applied.
        public static float Resolve(this CharacterStats stats, ItemStat stat, float baseValue) =>
            stats != null ? stats.Apply(stat, baseValue) : baseValue;

        // A stat that scales something of its own (base 1: +0.1 = 10% more), never below `floor`,
        // so a pile of debuffs slows or weakens without stopping or reversing it.
        public static float Scale(this CharacterStats stats, ItemStat stat, float floor) =>
            stats != null ? Scale(stats.Modifiers, stat, floor) : 1f;

        public static float Scale(ModifierSet<ItemStat> modifiers, ItemStat stat, float floor) =>
            modifiers == null ? 1f : Mathf.Max(floor, modifiers.Apply(stat, 1f));
    }
}
