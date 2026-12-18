using System.Collections.Generic;
using UnityEngine;
using CGD.Core;
using CGD.Items;
using CGD.Meters;
using CGD.Perks;

namespace CGD.Weapons
{
    // Rolls a melee category into a concrete weapon. Damage, attack speed and armour
    // penetration follow the quality roll (the weapon's power); reach, stamina cost and
    // guard stay uniformly random (its character). Same category, tier and seed → the
    // same weapon. Its seed layers reroll on their own, as a firearm's do (see WeaponGenerator).
    public static class MeleeWeaponGenerator
    {
        public const string CharacterLayer = "melee";

        public static readonly IReadOnlyList<string> Layers =
            new[] { ItemRoll.QualityLayer, ItemRoll.StatsLayer, CharacterLayer, PerkPool.PerksLayer };

        public static MeleeWeaponInstance Generate(MeleeCategoryData cat) => Generate(cat, cat.Roll());

        public static MeleeWeaponInstance Generate(MeleeCategoryData cat, Seed seed) => Generate(cat, cat.Roll(cat.Tier, seed));

        public static MeleeWeaponInstance Generate(MeleeCategoryData cat, ItemRoll roll)
        {
            var d = ScriptableObject.CreateInstance<MeleeWeaponData>();
            RandomStream random = roll.StreamFor(CharacterLayer);

            float damage = roll.Sample(ItemStat.Damage, cat.Damage);
            float pen    = Mathf.Clamp01(roll.Sample(ItemStat.ArmorPenetration, cat.ArmorPenetration));
            float reach  = Mathf.Max(0.1f, cat.Reach.EvaluateClamped(random));

            d.WeaponName = random.Pick(cat.Names);
            d.LightCombo = new MeleeAttackStep[cat.LightCombo.Length];
            for (int i = 0; i < cat.LightCombo.Length; i++)
                d.LightCombo[i] = Scale(cat.LightCombo[i], damage, reach, pen);
            d.HeavyAttack        = Scale(cat.HeavyAttack, damage, reach, pen);
            d.Bash               = Scale(cat.Bash, damage, reach, pen);
            d.HeavyFinishers     = new OptionalMeleeAttack[cat.HeavyFinishers?.Length ?? 0];
            for (int i = 0; i < d.HeavyFinishers.Length; i++)
                d.HeavyFinishers[i] = Scale(cat.HeavyFinishers[i], damage, reach, pen);
            d.AirAttack          = Scale(cat.AirAttack, damage, reach, pen);
            d.DodgeAttack        = Scale(cat.DodgeAttack, damage, reach, pen);
            d.DodgeAttackWindow  = cat.DodgeAttackWindow;
            d.SprintAttack       = Scale(cat.SprintAttack, damage, reach, pen);
            d.HeavyHoldThreshold = cat.HeavyHoldThreshold;
            d.ComboResetTime     = cat.ComboResetTime;
            d.WeaveWindow        = cat.WeaveWindow;
            d.HitMask            = cat.HitMask;
            d.NoiseRadius        = cat.NoiseRadius;

            d.AttackSpeed            = Mathf.Max(0.1f, roll.Sample(ItemStat.FireRate, cat.AttackSpeed));
            d.StaminaCost            = new MeterCost { Meter = cat.StaminaMeter, Amount = Mathf.Max(0f, cat.StaminaCost.EvaluateClamped(random)) };
            d.HeavyStaminaMultiplier = cat.HeavyStaminaMultiplier;

            GuardSettings guard = cat.Guard;
            guard.BlockDamageMultiplier = Mathf.Clamp01(cat.BlockDamageMultiplier.EvaluateClamped(random));
            guard.ParryWindow           = Mathf.Max(0f, cat.ParryWindow.EvaluateClamped(random));
            d.CanGuard     = true;
            d.Guard        = guard;
            d.ParryReflect = cat.ParryReflect;

            return new MeleeWeaponInstance(cat, roll, d);
        }

        private static OptionalMeleeAttack Scale(OptionalMeleeAttack template, float damage, float reach, float pen) =>
            template?.Step == null ? new OptionalMeleeAttack()
                             : new OptionalMeleeAttack { Enabled = template.Enabled, Step = Scale(template.Step, damage, reach, pen) };

        private static MeleeAttackStep Scale(MeleeAttackStep template, float damage, float reach, float pen)
        {
            MeleeAttackStep step = template.Clone();
            step.Damage           = template.Damage * damage;
            step.Range            = template.Range * reach;
            step.ArmorPenetration = Mathf.Clamp01(template.ArmorPenetration + pen);
            return step;
        }
    }
}
