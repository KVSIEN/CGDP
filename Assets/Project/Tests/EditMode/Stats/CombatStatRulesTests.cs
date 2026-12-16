using NUnit.Framework;
using UnityEngine;
using CGD.Items;
using CGD.Stats;

namespace CGD.Tests
{
    public class CombatStatRulesTests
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
        public void ACharacterWithoutStatsKeepsTheWeaponsValues()
        {
            Assert.That(CombatStatRules.ReloadTime(null, 2f), Is.EqualTo(2f));
            Assert.That(CombatStatRules.Hit(null, new HitStats(10f, 0.3f, 2f, 0.1f, 0f, 0f)).Damage, Is.EqualTo(10f));
        }

        [Test]
        public void TimesAndRatesNeverReachZero()
        {
            _stats.Add(ItemStat.ReloadTime, StatModifierOp.Multiplicative, -5f, _source);
            _stats.Add(ItemStat.FireRate, StatModifierOp.Multiplicative, -5f, _source);

            Assert.That(CombatStatRules.ReloadTime(_stats, 2f), Is.GreaterThan(0f));
            Assert.That(CombatStatRules.AttackSpeed(_stats, 1f), Is.GreaterThan(0f));
            Assert.That(CombatStatRules.FireRate(_stats, 600f), Is.GreaterThanOrEqualTo(1f));
        }

        [Test]
        public void RecoilAndSpreadCanBeRemovedButNotReversed()
        {
            _stats.Add(ItemStat.Recoil, StatModifierOp.Multiplicative, -5f, _source);
            _stats.Add(ItemStat.Spread, StatModifierOp.Multiplicative, -5f, _source);

            Assert.That(CombatStatRules.RecoilScale(_stats, 1f), Is.EqualTo(0f));
            Assert.That(CombatStatRules.SpreadScale(_stats, 1f), Is.EqualTo(0f));
        }

        [Test]
        public void AHitAppliesEveryModifierWithItsLimits()
        {
            _stats.Add(ItemStat.Damage, StatModifierOp.Additive, 5f, _source);
            _stats.Add(ItemStat.ArmorPenetration, StatModifierOp.Additive, 2f, _source);
            _stats.Add(ItemStat.CritDamage, StatModifierOp.Additive, -5f, _source);
            _stats.Add(ItemStat.StatusChance, StatModifierOp.Additive, 0.25f, _source);

            HitStats hit = CombatStatRules.Hit(_stats, new HitStats(10f, 0.2f, 2f, 0.1f, 0f, 0.3f));

            Assert.That(hit.Damage, Is.EqualTo(15f));
            Assert.That(hit.ArmorPenetration, Is.EqualTo(1f), "capped at 100%");
            Assert.That(hit.CriticalMultiplier, Is.EqualTo(1f), "a crit never weakens a hit");
            Assert.That(hit.CritChance, Is.EqualTo(0.1f).Within(0.0001f));
            Assert.That(hit.StatusChance, Is.EqualTo(0.25f).Within(0.0001f));
            Assert.That(hit.StatusDamage, Is.EqualTo(0.3f).Within(0.0001f));
        }

        [Test]
        public void CooldownReductionIsCappedAtThreeQuarters()
        {
            _stats.Add(ItemStat.CooldownReduction, StatModifierOp.Additive, 0.25f, _source);
            Assert.That(PlayerStatRules.CooldownScale(_stats), Is.EqualTo(0.75f).Within(0.0001f));

            _stats.Add(ItemStat.CooldownReduction, StatModifierOp.Additive, 5f, _source);
            Assert.That(PlayerStatRules.CooldownScale(_stats), Is.EqualTo(0.25f).Within(0.0001f));
            Assert.That(PlayerStatRules.CooldownScale(null), Is.EqualTo(1f));
        }
    }
}
