using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using CGD.Items;
using CGD.Stats;

namespace CGD.Tests
{
    public class TimedBuffTests
    {
        private GameObject _owner;
        private CharacterStats _stats;
        private StatModifierPreset _preset;

        [SetUp]
        public void SetUp()
        {
            _owner  = new GameObject("Stats");
            _stats  = _owner.AddComponent<CharacterStats>();
            _preset = ScriptableObject.CreateInstance<StatModifierPreset>();
            SetField("_modifiers", new[] { new StatModifier(ItemStat.Damage, StatModifierOp.Additive, 5f) });
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(_owner);
            Object.DestroyImmediate(_preset);
        }

        private void SetField(string name, object value) =>
            typeof(StatModifierPreset).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic).SetValue(_preset, value);

        [Test]
        public void ReapplyingAPlainPresetStacksAsBefore()
        {
            _stats.AddTimed(_preset, 5f);
            _stats.AddTimed(_preset, 5f);

            Assert.That(_stats.Resolve(ItemStat.Damage, 10f), Is.EqualTo(20f));
        }

        [Test]
        public void AStrengthScalesTheBuffsChangesAndLeavesTheShapeAlone()
        {
            _stats.AddTimed(_preset, 5f, 2f);

            Assert.That(_stats.Resolve(ItemStat.Damage, 10f), Is.EqualTo(20f));
        }

        [Test]
        public void AStrengthOfOneIsThePlainBuff()
        {
            _stats.AddTimed(_preset, 5f, 1f);

            Assert.That(_stats.Resolve(ItemStat.Damage, 10f), Is.EqualTo(15f));
        }

        [Test]
        public void AScaledRecastOfARefreshingPresetReplacesTheRunningCopy()
        {
            SetField("_refreshWhenReapplied", true);

            _stats.AddTimed(_preset, 5f, 1f);
            _stats.AddTimed(_preset, 5f, 3f);

            Assert.That(_stats.Resolve(ItemStat.Damage, 10f), Is.EqualTo(25f));
        }

        [Test]
        public void ReapplyingARefreshingPresetRestartsItInsteadOfStacking()
        {
            SetField("_refreshWhenReapplied", true);

            TimedModifier first  = _stats.AddTimed(_preset, 5f);
            first.Remaining      = 1f;
            TimedModifier second = _stats.AddTimed(_preset, 5f);

            Assert.That(second, Is.SameAs(first));
            Assert.That(first.Remaining, Is.EqualTo(5f));
            Assert.That(_stats.Resolve(ItemStat.Damage, 10f), Is.EqualTo(15f));
        }

        [Test]
        public void ARefreshingPresetCanBeAppliedAgainOnceItEnded()
        {
            SetField("_refreshWhenReapplied", true);

            _stats.AddTimed(_preset, 5f).End();
            _stats.AddTimed(_preset, 5f);

            Assert.That(_stats.Resolve(ItemStat.Damage, 10f), Is.EqualTo(15f));
        }
    }
}
