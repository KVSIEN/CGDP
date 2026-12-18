using System.Collections.Generic;
using UnityEngine;
using CGD.Combat;
using CGD.Core;
using CGD.Items;
using CGD.Meters;
using CGD.Stats;

namespace CGD.Weapons
{
    // One melee weapon (a Rapier, a Claymore) or a broad type (dagger), rolled into individual
    // weapons like a WeaponCategoryData. Each asset is free to be its own weapon: its moveset,
    // ranges, grip, guard and on-hit effects are all its own, and Type only tags what kind of
    // weapon it is (for loot filters and shops). The moveset is authored once as template
    // steps; each roll scales them: step Damage values are relative (1 = the rolled Damage),
    // step Range is multiplied by the rolled Reach. Duplicate a similar weapon to start a new one.
    // Light weapons trade damage for speed, reach and a long parry window; heavy ones hit
    // hard and pierce armour but swing slowly and parry poorly.
    [CreateAssetMenu(fileName = "MeleeCategory", menuName = "CGD/Weapons/Melee Category")]
    public class MeleeCategoryData : WeaponCategory
    {
        [Header("Identity")]
        public MeleeWeaponType Type;
        public string[] Names = { "Blade" };

        [Header("Moveset (template)")]
        [Tooltip("Light combo; Damage is relative to the rolled Damage")]
        public MeleeAttackStep[] LightCombo = { new() { Damage = 1f } };
        [Tooltip("Hold-to-charge heavy attack; Damage is relative to the rolled Damage")]
        public MeleeAttackStep HeavyAttack = new() { Damage = 2.5f };
        [Tooltip("Guard bash (Melee key, or Attack while guarding) — its start parries; Damage is relative to the rolled Damage")]
        public MeleeAttackStep Bash = new() { Damage = 0.5f, WindupTime = 0.04f, ActiveTime = 0.1f, RecoveryTime = 0.35f, CancelFrom = 1f,
                                              HitShape = MeleeHitShape.Thrust, Range = 1.6f, Radius = 0.5f };
        [Tooltip("Heavy finishers by the light step they follow (entry 0 = light → heavy); entries left off use the Heavy Attack. Damage is relative to the rolled Damage")]
        public OptionalMeleeAttack[] HeavyFinishers = { };
        [Tooltip("Opens a combo in mid-air; Damage is relative to the rolled Damage")]
        public OptionalMeleeAttack AirAttack    = new();
        [Tooltip("Opens a combo just after a dodge; Damage is relative to the rolled Damage")]
        public OptionalMeleeAttack DodgeAttack  = new();
        [Min(0f)] public float     DodgeAttackWindow = 0.4f;
        [Tooltip("Opens a combo while sprinting; Damage is relative to the rolled Damage")]
        public OptionalMeleeAttack SprintAttack = new();
        public float HeavyHoldThreshold = 0.35f;
        public float ComboResetTime     = 1.2f;
        [Tooltip("Seconds the next combo step stays open after a dodge, parry, ability or weapon switch")]
        public float WeaveWindow        = 2.5f;

        [Header("Rolls")]
        [Tooltip("Damage of a 1× step")]
        public FloatRange Damage           = new(20f, 30f);
        [Tooltip("Swing speed multiplier: above 1 = faster wind-up, strike and recovery")]
        public FloatRange AttackSpeed      = new(1f, 1f);
        [Tooltip("× every step's range")]
        public FloatRange Reach            = new(1f, 1f);
        public FloatRange ArmorPenetration = new(0f, 0f);

        [Header("Stamina")]
        [Tooltip("Meter the swings cost. Characters without it swing for free")]
        public MeterDefinition StaminaMeter;
        [Tooltip("Per light attack")]
        public FloatRange StaminaCost = new(8f, 12f);
        public float      HeavyStaminaMultiplier = 2f;

        [Header("Guard")]
        [Tooltip("Share of a blocked hit that still gets through (lower = sturdier guard)")]
        public FloatRange    BlockDamageMultiplier = new(0.3f, 0.3f);
        [Tooltip("Seconds from the start of a bash in which a hit is parried")]
        public FloatRange    ParryWindow           = new(0.2f, 0.2f);
        [Tooltip("Arc, stamina per blocked damage and parry stun (Block Damage and Parry Window are rolled above)")]
        public GuardSettings Guard                 = GuardSettings.Default;
        [Tooltip("Optional: what a parry does with the parried hit (see ReflectProfile)")]
        public ReflectProfile ParryReflect;

        [Header("Offhand")]
        [Tooltip("One-handed types only: what holding it in the offhand costs the main-hand gun")]
        public StatModifier[] OffhandPenalty =
        {
            new(ItemStat.Spread, StatModifierOp.Multiplicative, 0.25f),
            new(ItemStat.Recoil, StatModifierOp.Multiplicative, 0.25f),
        };

        public LayerMask HitMask = ~0;
        [Tooltip("How far away enemies hear a swing (0 = silent)")]
        public float NoiseRadius = 8f;

        public override WeaponItem Generate(ItemRoll roll) => MeleeWeaponGenerator.Generate(this, roll);

        public override IReadOnlyList<string> SeedLayers => MeleeWeaponGenerator.Layers;
    }
}
