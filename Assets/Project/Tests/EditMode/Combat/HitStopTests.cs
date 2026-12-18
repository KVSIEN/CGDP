using NUnit.Framework;
using CGD.Feedback;
using CGD.Timing;

namespace CGD.Tests
{
    // A hit stop nearly freezes game time for a few real-time hundredths of a second, and a
    // flurry of them never stacks into a deeper or longer stall than the longest one asked for.
    public class HitStopTests
    {
        [Test]
        public void ItSlowsTimeThenLetsGo()
        {
            var clock = new GameClock();
            var stop = new HitStop();

            stop.Play(clock, 0.05f, 0.06f, now: 0f);
            Assert.AreEqual(0.05f, clock.TimeScale, 1e-6f);

            clock.Advance(0.07f);
            Assert.AreEqual(1f, clock.TimeScale, 1e-6f);
            Assert.IsFalse(stop.IsActive);
        }

        [Test]
        public void OverlappingStopsDontStack()
        {
            var clock = new GameClock();
            var stop = new HitStop();

            stop.Play(clock, 0.05f, 0.06f, now: 0f);
            stop.Play(clock, 0.05f, 0.03f, now: 0.01f);   // ends sooner: ignored
            Assert.AreEqual(0.05f, clock.TimeScale, 1e-6f, "Two hit stops multiplied");

            stop.Play(clock, 0.05f, 0.06f, now: 0.04f);   // ends later: takes over from now
            clock.Advance(0.07f);
            Assert.AreEqual(1f, clock.TimeScale, 1e-6f);
        }

        [Test]
        public void NothingHappensWhilePausedOrWithoutADuration()
        {
            var clock = new GameClock();
            var stop = new HitStop();

            stop.Play(clock, 0.05f, 0f, now: 0f);
            Assert.IsFalse(stop.IsActive);

            clock.Pause(this);
            stop.Play(clock, 0.05f, 0.06f, now: 0f);
            Assert.IsFalse(stop.IsActive);
        }

        [Test]
        public void StopReleasesAtOnce()
        {
            var clock = new GameClock();
            var stop = new HitStop();
            stop.Play(clock, 0.05f, 0.5f, now: 0f);

            stop.Stop();
            Assert.AreEqual(1f, clock.TimeScale, 1e-6f);
        }
    }
}
