using UnityEngine;

namespace CGD.Combat
{
    // Carries a hit through the single mitigation step shared by weapons, abilities,
    // and status ticks, so every damage source resolves against armor the same way.
    public readonly struct DamageInfo
    {
        // Used by HealthManager's shield-absorption step.
        public const float LightningShieldBonus = 1.5f;

        public readonly float RawDamage;
        public readonly float ArmorPenetration; // 0..1
        public readonly DamageType Type;
        // Applied only when the hit lands on a critical hitbox region (e.g. a weapon's headshot bonus).
        public readonly float CriticalMultiplier;
        public readonly DamageSource Source;
        // Status effects the target may receive from this hit; null for none.
        public readonly StatusEffectApplication[] OnHitEffects;
        // Damage sent back by a Reflector. It can't be reflected again, so two reflecting
        // characters never bounce a hit between them forever.
        public readonly bool IsReflected;
        // Rolled crits and status boosts from the attacker's gear (perks).
        public readonly HitBonuses Bonuses;
        // Who set a sourceless hit in motion, e.g. whoever applied the burn a fire tick comes
        // from. Only kill credit reads it: the hit itself still comes from no one, so ticks
        // don't give the burner away or trigger their on-hit perks.
        public readonly DamageSource Instigator;
        // Goes under armour plating straight to health (a bleed: it runs beneath the bones).
        // A character that lives on its plating takes it on the plating all the same.
        public readonly bool BypassesPlating;
        // Passes through a shield untouched (poison is in the blood, a ward can't stop it).
        public readonly bool BypassesShield;
        // Landed on the part of a blade that bites hardest (a BladeProfile zone above 1×), so
        // feedback can tell the player their spacing paid off. Its extra damage is already in RawDamage.
        public readonly bool IsSweetSpot;

        public DamageInfo(float rawDamage, float armorPenetration = 0f, DamageType type = DamageType.Physical,
            float criticalMultiplier = 1f, DamageSource source = default, StatusEffectApplication[] onHitEffects = null,
            bool isReflected = false, HitBonuses bonuses = default, DamageSource instigator = default,
            bool bypassesPlating = false, bool bypassesShield = false, bool isSweetSpot = false)
        {
            RawDamage          = rawDamage;
            ArmorPenetration   = Mathf.Clamp01(armorPenetration);
            Type               = type;
            CriticalMultiplier = criticalMultiplier;
            Source             = source;
            OnHitEffects       = onHitEffects;
            IsReflected        = isReflected;
            Bonuses            = bonuses;
            Instigator         = instigator;
            BypassesPlating    = bypassesPlating;
            BypassesShield     = bypassesShield;
            IsSweetSpot        = isSweetSpot;
        }

        // Whom the damage counts for: the hit's source, or else whoever instigated it.
        public DamageSource Credited => Source.Team != Team.None ? Source : Instigator;

        // Rescales the hit while keeping every other property. For damage that only learns
        // its multiplier after the DamageInfo was built, such as a projectile that resolves
        // range falloff at the moment of impact.
        public DamageInfo WithDamageScale(float scale) =>
            new(RawDamage * scale, ArmorPenetration, Type, CriticalMultiplier, Source, OnHitEffects, IsReflected, Bonuses, Instigator, BypassesPlating, BypassesShield, IsSweetSpot);

        // The same hit carrying other on-hit effects (an ability's own plus what a Surge spend adds).
        public DamageInfo WithOnHitEffects(StatusEffectApplication[] effects) =>
            new(RawDamage, ArmorPenetration, Type, CriticalMultiplier, Source, effects, IsReflected, Bonuses, Instigator, BypassesPlating, BypassesShield, IsSweetSpot);

        public DamageInfo AsSweetSpot() =>
            new(RawDamage, ArmorPenetration, Type, CriticalMultiplier, Source, OnHitEffects, IsReflected, Bonuses, Instigator, BypassesPlating, BypassesShield, true);

        public DamageInfo AsReflected() =>
            new(RawDamage, ArmorPenetration, Type, CriticalMultiplier, Source, OnHitEffects, true, Bonuses, Instigator, BypassesPlating, BypassesShield, IsSweetSpot);

        // Effective Armor = Armor × (1 − Armor Penetration%)
        // Effective Damage = Raw Damage × (100 / (100 + Effective Armor))
        // `trueShare` (0..1, the Curse on the target) is the part of the hit that lands as true
        // damage: armour does nothing against it.
        public float ResolveDamage(float armor, float trueShare = 0f)
        {
            if (Type == DamageType.True) return RawDamage;

            float cursed         = RawDamage * Mathf.Clamp01(trueShare);
            float effectiveArmor = Mathf.Max(0f, armor) * (1f - ArmorPenetration);
            return cursed + (RawDamage - cursed) * (100f / (100f + effectiveArmor));
        }
    }
}
