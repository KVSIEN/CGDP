using NUnit.Framework;
using CGD.Core;
using CGD.Level;

namespace CGD.Tests
{
    // A faulty ceiling light (LightFault): mostly steady at full, now and then stuttering and
    // going out, never brighter than full, and the same every time from the same seed.
    public class LightFaultTests
    {
        private const float Frame = 1f / 60f;

        private static float[] Play(ulong seed, float seconds)
        {
            var fault = new LightFault(new RandomStream(new Seed(seed)), 3f, 9f);
            var brightness = new float[(int)(seconds / Frame)];
            for (int i = 0; i < brightness.Length; i++) brightness[i] = fault.Advance(Frame);
            return brightness;
        }

        [Test]
        public void ItIsMostlySteadyButFaultsNowAndThen()
        {
            float[] brightness = Play(7, 120f);
            int full = 0, dimmed = 0;
            foreach (float value in brightness)
            {
                Assert.That(value, Is.InRange(0f, 1f));
                if (value >= 1f) full++;
                else dimmed++;
            }
            Assert.Greater(full, brightness.Length * 0.6f, "a faulty light should still be steady most of the time");
            Assert.Greater(dimmed, 0, "in two minutes a light that faults every 3 to 9 seconds should have faulted");
        }

        [Test]
        public void TheSameSeedPlaysOutTheSame()
        {
            Assert.AreEqual(Play(11, 30f), Play(11, 30f));
            Assert.AreNotEqual(Play(11, 30f), Play(12, 30f));
        }
    }
}
