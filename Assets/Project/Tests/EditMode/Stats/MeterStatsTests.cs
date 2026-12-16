using NUnit.Framework;
using CGD.Items;
using CGD.Meters;
using CGD.Stats;

namespace CGD.Tests
{
    public class MeterStatsTests
    {
        private readonly object _source = new();
        private readonly MeterSettings _base = new(100f, 10f, 0f);

        private static ModifierSet<ItemStat> With(ItemStat stat, StatModifierOp op, float value, object source)
        {
            var set = new ModifierSet<ItemStat>();
            set.Add(stat, new Modifier(op, value, source));
            return set;
        }

        [Test]
        public void ExtraCapacityKeepsTheFilledShare()
        {
            var meter = new Meter(_base);
            meter.Drain(50f);

            meter.ApplyStats(With(ItemStat.StaminaCapacity, StatModifierOp.Additive, 100f, _source), _base,
                ItemStat.StaminaCapacity, ItemStat.None);

            Assert.That(meter.Max, Is.EqualTo(200f));
            Assert.That(meter.Ratio, Is.EqualTo(0.5f).Within(0.001f));
        }

        [Test]
        public void ARegenStatSpeedsUpTheRefill()
        {
            var meter = new Meter(_base);
            meter.Drain(80f);

            meter.ApplyStats(With(ItemStat.StaminaRegen, StatModifierOp.Multiplicative, 1f, _source), _base,
                ItemStat.None, ItemStat.StaminaRegen);
            meter.Tick(1f);

            Assert.That(meter.Current, Is.EqualTo(40f).Within(0.001f)); // 20 left + 20 regen/s
        }

        [Test]
        public void AMeterWithNoStatsNamedIgnoresThem()
        {
            var meter = new Meter(_base);
            meter.ApplyStats(With(ItemStat.StaminaCapacity, StatModifierOp.Additive, 100f, _source), _base,
                ItemStat.None, ItemStat.None);
            Assert.That(meter.Max, Is.EqualTo(100f));
        }

        [Test]
        public void ReapplyingAfterTheSourceEndsRestoresTheBase()
        {
            var meter = new Meter(_base);
            ModifierSet<ItemStat> set = With(ItemStat.StaminaCapacity, StatModifierOp.Additive, 100f, _source);
            meter.ApplyStats(set, _base, ItemStat.StaminaCapacity, ItemStat.None);

            set.RemoveFrom(_source);
            meter.ApplyStats(set, _base, ItemStat.StaminaCapacity, ItemStat.None);

            Assert.That(meter.Max, Is.EqualTo(100f));
        }
    }
}
