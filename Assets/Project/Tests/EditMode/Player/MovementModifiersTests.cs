using NUnit.Framework;
using CGD.Items;
using CGD.Player;
using CGD.Stats;

namespace CGD.Tests
{
    public class MovementModifiersTests
    {
        private readonly object _source = new();

        private static MovementModifiers Resolve(ModifierSet<ItemStat> stats, float slow = 1f)
        {
            var modifiers = new MovementModifiers(stats, () => slow);
            modifiers.Refresh();
            return modifiers;
        }

        [Test]
        public void WithNothingOnThePlayerEverythingIsPlain()
        {
            MovementModifiers m = Resolve(new ModifierSet<ItemStat>());
            Assert.That(new[] { m.Speed, m.JumpHeight, m.DodgeDistance, m.DodgeCooldown, m.ClimbSpeed }, Is.All.EqualTo(1f));
        }

        [Test]
        public void WithoutStatsOnlyTheSlowApplies()
        {
            Assert.That(Resolve(null, 0.5f).Speed, Is.EqualTo(0.5f));
            Assert.That(Resolve(null, 0.5f).JumpHeight, Is.EqualTo(1f));
        }

        [Test]
        public void EachStatScalesOnlyItsOwnMovement()
        {
            var stats = new ModifierSet<ItemStat>();
            stats.Add(ItemStat.JumpHeight, new Modifier(StatModifierOp.Multiplicative, 0.25f, _source));
            stats.Add(ItemStat.DodgeCooldown, new Modifier(StatModifierOp.Multiplicative, -0.3f, _source));

            MovementModifiers m = Resolve(stats);
            Assert.That(m.JumpHeight, Is.EqualTo(1.25f).Within(0.001f));
            Assert.That(m.DodgeCooldown, Is.EqualTo(0.7f).Within(0.001f));
            Assert.That(m.Speed, Is.EqualTo(1f));
            Assert.That(m.DodgeDistance, Is.EqualTo(1f));
        }

        [Test]
        public void TheSlowStacksOnTopOfTheSpeedStat()
        {
            var stats = new ModifierSet<ItemStat>();
            stats.Add(ItemStat.MovementSpeed, new Modifier(StatModifierOp.Multiplicative, 0.2f, _source));
            Assert.That(Resolve(stats, 0.5f).Speed, Is.EqualTo(0.6f).Within(0.001f));
        }

        [Test]
        public void ADebuffStackNeverFreezesOrReversesThePlayer()
        {
            var stats = new ModifierSet<ItemStat>();
            stats.Add(ItemStat.MovementSpeed, new Modifier(StatModifierOp.Multiplicative, -5f, _source));
            stats.Add(ItemStat.JumpHeight, new Modifier(StatModifierOp.Multiplicative, -5f, _source));

            MovementModifiers m = Resolve(stats);
            Assert.That(m.Speed, Is.GreaterThan(0f));
            Assert.That(m.JumpHeight, Is.GreaterThan(0f));
        }

        [Test]
        public void SlowResistanceWeakensASlowAndImmunityIgnoresIt()
        {
            var stats = new ModifierSet<ItemStat>();
            Assert.That(Resolve(stats, 0.4f).Speed, Is.EqualTo(0.4f).Within(0.001f));

            stats.Add(ItemStat.SlowResistance, new Modifier(StatModifierOp.Additive, 0.5f, _source));
            Assert.That(Resolve(stats, 0.4f).Speed, Is.EqualTo(0.7f).Within(0.001f));

            stats.Add(ItemStat.SlowResistance, new Modifier(StatModifierOp.Additive, 2f, _source));
            Assert.That(Resolve(stats, 0f).Speed, Is.EqualTo(1f).Within(0.001f));
        }

        [Test]
        public void SlowResistanceDoesNothingWithoutASlow()
        {
            var stats = new ModifierSet<ItemStat>();
            stats.Add(ItemStat.SlowResistance, new Modifier(StatModifierOp.Additive, 0.5f, _source));
            Assert.That(Resolve(stats).Speed, Is.EqualTo(1f));
        }

        [Test]
        public void RemovingTheSourceRestoresThePlayer()
        {
            var stats = new ModifierSet<ItemStat>();
            stats.Add(ItemStat.ClimbSpeed, new Modifier(StatModifierOp.Multiplicative, 0.5f, _source));
            MovementModifiers m = Resolve(stats);
            Assert.That(m.ClimbSpeed, Is.EqualTo(1.5f).Within(0.001f));

            stats.RemoveFrom(_source);
            m.Refresh();
            Assert.That(m.ClimbSpeed, Is.EqualTo(1f));
        }

        [Test]
        public void AMovementStatChangeIsPickedUpWithoutARefresh()
        {
            var stats = new ModifierSet<ItemStat>();
            var m = new MovementModifiers(stats, () => 1f);
            Assert.That(m.Speed, Is.EqualTo(1f));

            stats.Add(ItemStat.MovementSpeed, new Modifier(StatModifierOp.Multiplicative, 0.5f, _source));
            Assert.That(m.Speed, Is.EqualTo(1.5f).Within(0.001f));

            stats.RemoveFrom(_source);
            Assert.That(m.Speed, Is.EqualTo(1f));
        }

        [Test]
        public void ValuesAreCachedUntilASourceChanges()
        {
            float slow = 1f;
            var stats = new ModifierSet<ItemStat>();
            var m = new MovementModifiers(stats, () => slow);
            Assert.That(m.Speed, Is.EqualTo(1f));

            slow = 0.5f;
            stats.Add(ItemStat.Damage, new Modifier(StatModifierOp.Additive, 5f, _source));
            Assert.That(m.Speed, Is.EqualTo(1f), "an unrelated stat and an unannounced slow change nothing");

            m.MarkDirty();
            Assert.That(m.Speed, Is.EqualTo(0.5f));
        }

        [Test]
        public void DisposingStopsListening()
        {
            var stats = new ModifierSet<ItemStat>();
            var m = new MovementModifiers(stats, () => 1f);
            Assert.That(m.JumpHeight, Is.EqualTo(1f));
            m.Dispose();

            stats.Add(ItemStat.JumpHeight, new Modifier(StatModifierOp.Multiplicative, 1f, _source));
            Assert.That(m.JumpHeight, Is.EqualTo(1f));
        }
    }
}
