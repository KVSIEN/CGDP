using NUnit.Framework;
using UnityEngine;
using CGD.Items;
using CGD.Stats;

namespace CGD.Tests
{
    public class PlayerStatRulesTests
    {
        private GameObject _owner;
        private CharacterStats _stats;
        private readonly object _source = new();

        [SetUp]
        public void SetUp()
        {
            _owner = new GameObject("Stats");
            _stats = _owner.AddComponent<CharacterStats>();
        }

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(_owner);

        [Test]
        public void ACharacterWithoutStatsIsPlain()
        {
            Assert.That(PlayerStatRules.CastTime(null), Is.EqualTo(1f));
            Assert.That(PlayerStatRules.Noise(null), Is.EqualTo(1f));
            Assert.That(((CharacterStats)null).Resolve(ItemStat.Damage, 12f), Is.EqualTo(12f));
        }

        [Test]
        public void ResolveAppliesEveryModifier()
        {
            _stats.Add(ItemStat.Damage, StatModifierOp.Additive, 5f, _source);
            Assert.That(_stats.Resolve(ItemStat.Damage, 10f), Is.EqualTo(15f));
        }

        [Test]
        public void ABuffMakesCastingAndUsingQuicker()
        {
            _stats.Add(ItemStat.CastTime, StatModifierOp.Multiplicative, -0.4f, _source);
            _stats.Add(ItemStat.ItemUseTime, StatModifierOp.Multiplicative, -0.25f, _source);

            Assert.That(PlayerStatRules.CastTime(_stats), Is.EqualTo(0.6f).Within(0.001f));
            Assert.That(PlayerStatRules.ItemUseTime(_stats), Is.EqualTo(0.75f).Within(0.001f));
        }

        [Test]
        public void TimeNeverReachesZeroButStealthCanBeTotal()
        {
            _stats.Add(ItemStat.CastTime, StatModifierOp.Multiplicative, -5f, _source);
            _stats.Add(ItemStat.Noise, StatModifierOp.Multiplicative, -5f, _source);
            _stats.Add(ItemStat.Visibility, StatModifierOp.Multiplicative, -5f, _source);

            Assert.That(PlayerStatRules.CastTime(_stats), Is.GreaterThan(0f));
            Assert.That(PlayerStatRules.Noise(_stats), Is.EqualTo(0f));
            Assert.That(PlayerStatRules.Visibility(_stats), Is.EqualTo(0f));
        }

        [Test]
        public void HealingPowerAndThrowSpeedScaleFromOne()
        {
            _stats.Add(ItemStat.HealingPower, StatModifierOp.Multiplicative, 0.5f, _source);
            _stats.Add(ItemStat.ThrowSpeed, StatModifierOp.Multiplicative, 0.2f, _source);

            Assert.That(PlayerStatRules.HealingPower(_stats), Is.EqualTo(1.5f).Within(0.001f));
            Assert.That(PlayerStatRules.ThrowSpeed(_stats), Is.EqualTo(1.2f).Within(0.001f));
        }

        [Test]
        public void AbilityPowerInteractTimeAndAimSpeedScaleFromOne()
        {
            _stats.Add(ItemStat.AbilityPower, StatModifierOp.Multiplicative, 0.3f, _source);
            _stats.Add(ItemStat.InteractTime, StatModifierOp.Multiplicative, -0.5f, _source);
            _stats.Add(ItemStat.AimSpeed, StatModifierOp.Multiplicative, 0.25f, _source);

            Assert.That(PlayerStatRules.AbilityPower(_stats), Is.EqualTo(1.3f).Within(0.001f));
            Assert.That(PlayerStatRules.InteractTime(_stats), Is.EqualTo(0.5f).Within(0.001f));
            Assert.That(PlayerStatRules.AimSpeed(_stats), Is.EqualTo(1.25f).Within(0.001f));
            Assert.That(PlayerStatRules.AbilityPower(null), Is.EqualTo(1f));
        }

        [Test]
        public void SwappingScalesTheDrawAndStaysPlainWithoutStats()
        {
            Assert.That(PlayerStatRules.SwapDuration(null, 0.6f), Is.EqualTo(0.6f));

            _stats.Add(ItemStat.SwapTime, StatModifierOp.Additive, -0.25f, _source);
            Assert.That(PlayerStatRules.SwapDuration(_stats, 0.6f), Is.EqualTo(0.45f).Within(0.001f));
        }

        [Test]
        public void SwappingTakesTheWearersDrawTimeInSecondsAndTheScaleOnTop()
        {
            _stats.Add(ItemStat.DrawTime, StatModifierOp.Additive, -0.2f, _source);
            _stats.Add(ItemStat.SwapTime, StatModifierOp.Multiplicative, -0.5f, _source);

            Assert.That(PlayerStatRules.SwapDuration(_stats, 0.6f), Is.EqualTo(0.2f).Within(0.001f));
        }

        [Test]
        public void ASwapCanBeInstantButNeverNegative()
        {
            _stats.Add(ItemStat.DrawTime, StatModifierOp.Additive, -5f, _source);
            Assert.That(PlayerStatRules.SwapDuration(_stats, 0.6f), Is.EqualTo(0f));
        }

        [TestCase(ItemStat.SwapTime)]
        [TestCase(ItemStat.CastTime)]
        [TestCase(ItemStat.ItemUseTime)]
        [TestCase(ItemStat.InteractTime)]
        [TestCase(ItemStat.DodgeCooldown)]
        [TestCase(ItemStat.Noise)]
        [TestCase(ItemStat.Visibility)]
        public void GearRollingAShorterTimeGetsItsBestValueAtTheLowEnd(ItemStat stat) =>
            Assert.That(ItemStatTraits.LowerIsBetter(stat), Is.True);

        [Test]
        public void TheEffectEndsWithItsSource()
        {
            _stats.Add(ItemStat.Noise, StatModifierOp.Multiplicative, -0.5f, _source);
            _stats.RemoveFrom(_source);
            Assert.That(PlayerStatRules.Noise(_stats), Is.EqualTo(1f));
        }
    }
}
