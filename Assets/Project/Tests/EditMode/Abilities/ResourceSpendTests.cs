using NUnit.Framework;
using CGD.Abilities;

namespace CGD.Tests
{
    public class ResourceSpendTests
    {
        [Test]
        public void WithoutAMaximumItSpendsJustTheCost()
        {
            Assert.That(ResourceSpend.Amount(available: 1f, cost: 0.2f, maxSpend: 0.2f), Is.EqualTo(0.2f));
            Assert.That(ResourceSpend.Amount(available: 1f, cost: 0.2f, maxSpend: 0f),   Is.EqualTo(0.2f));
        }

        [Test]
        public void ItSpendsEverythingBetweenTheCostAndTheMaximum()
        {
            Assert.That(ResourceSpend.Amount(0.1f, cost: 0.2f, maxSpend: 0.8f), Is.EqualTo(0.2f), "below the cost: the cost");
            Assert.That(ResourceSpend.Amount(0.5f, cost: 0.2f, maxSpend: 0.8f), Is.EqualTo(0.5f));
            Assert.That(ResourceSpend.Amount(1f,   cost: 0.2f, maxSpend: 0.8f), Is.EqualTo(0.8f), "capped at the maximum");
        }

        [Test]
        public void PowerRisesFromOneToTheMaximumPower()
        {
            Assert.That(ResourceSpend.Power(0.2f, cost: 0.2f, maxSpend: 0.8f, maxPower: 3f), Is.EqualTo(1f));
            Assert.That(ResourceSpend.Power(0.5f, cost: 0.2f, maxSpend: 0.8f, maxPower: 3f), Is.EqualTo(2f).Within(0.0001f));
            Assert.That(ResourceSpend.Power(0.8f, cost: 0.2f, maxSpend: 0.8f, maxPower: 3f), Is.EqualTo(3f));
        }

        [Test]
        public void PowerStaysInsideItsRange()
        {
            Assert.That(ResourceSpend.Power(0.0f, 0.2f, 0.8f, 3f), Is.EqualTo(1f));
            Assert.That(ResourceSpend.Power(1.0f, 0.2f, 0.8f, 3f), Is.EqualTo(3f));
        }

        [Test]
        public void WithoutScalingPowerIsOne()
        {
            Assert.That(ResourceSpend.Power(0.5f, cost: 0.5f, maxSpend: 0.5f, maxPower: 3f), Is.EqualTo(1f));
        }

        [Test]
        public void ScalingIsOnlyActiveAboveTheCost()
        {
            var scaling = new ResourceScaling { MaxSpend = 0.6f };

            Assert.That(scaling.IsActive(0.2f), Is.True);
            Assert.That(scaling.IsActive(0.6f), Is.False);
            Assert.That(scaling.IsActive(0.8f), Is.False);
        }

        [Test]
        public void ScalingWithoutBonusesAddsNoEffects()
        {
            Assert.That(new ResourceScaling().EffectsFor(1f), Is.Null);
        }
    }
}
