using NUnit.Framework;
using CGD.Abilities;

namespace CGD.Tests
{
    public class SurgeGaugeTests
    {
        private static SurgeSettings Settings(float drainPerSecond = 0.5f, float delay = 2f, float floor = 0f) =>
            new() { GainPerAction = 0.1f, DrainPerSecond = drainPerSecond, DrainDelay = delay, DrainFloor = floor };

        [Test]
        public void GainFillsAndStopsAtFull()
        {
            var gauge = new SurgeGauge();
            gauge.Gain(0.6f, 0f);
            gauge.Gain(0.6f, 0f);

            Assert.That(gauge.Value, Is.EqualTo(1f));
        }

        [Test]
        public void NothingOrLessIsNotAGain()
        {
            var gauge = new SurgeGauge();
            gauge.Gain(0f, 0f);
            gauge.Gain(-1f, 0f);

            Assert.That(gauge.Value, Is.EqualTo(0f));
        }

        [Test]
        public void ItHoldsUntilTheDrainDelayHasPassed()
        {
            var gauge = new SurgeGauge();
            gauge.Gain(1f, now: 10f);

            gauge.Tick(1f, now: 11f, Settings());
            Assert.That(gauge.Value, Is.EqualTo(1f));

            gauge.Tick(1f, now: 12f, Settings());
            Assert.That(gauge.Value, Is.EqualTo(0.5f).Within(0.0001f));
        }

        [Test]
        public void ItNeverDrainsBelowItsFloor()
        {
            var gauge = new SurgeGauge();
            gauge.Gain(1f, 0f);

            gauge.Tick(10f, now: 100f, Settings(floor: 0.3f));

            Assert.That(gauge.Value, Is.EqualTo(0.3f).Within(0.0001f));
        }

        [Test]
        public void ZeroDrainKeepsItForever()
        {
            var gauge = new SurgeGauge();
            gauge.Gain(0.8f, 0f);

            gauge.Tick(100f, now: 100f, Settings(drainPerSecond: 0f));

            Assert.That(gauge.Value, Is.EqualTo(0.8f));
        }

        [Test]
        public void SpendingNeedsEnoughAndTakesIt()
        {
            var gauge = new SurgeGauge();
            gauge.Gain(0.5f, 0f);

            Assert.That(gauge.TrySpend(0.6f), Is.False);
            Assert.That(gauge.Value, Is.EqualTo(0.5f));

            Assert.That(gauge.TrySpend(0.2f), Is.True);
            Assert.That(gauge.Value, Is.EqualTo(0.3f).Within(0.0001f));
        }

        [Test]
        public void HasForgivesRoundingError()
        {
            var gauge = new SurgeGauge();
            gauge.Gain(0.3f, 0f);
            gauge.Gain(0.3f, 0f);
            gauge.Gain(0.3f, 0f);

            Assert.That(gauge.Has(0.9f), Is.True);
        }

        [Test]
        public void ResetEmptiesIt()
        {
            var gauge = new SurgeGauge();
            gauge.Gain(1f, 0f);
            gauge.Reset();

            Assert.That(gauge.Value, Is.EqualTo(0f));
        }
    }
}
