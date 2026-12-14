using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using CGD.Level;

namespace CGD.Tests
{
    // What a vista draws (VistaProfile): its layers nearest first and at most three, and a generated
    // ridgeline (VistaRidge) that stays within its layer, comes back round without a seam, and is
    // the same for the same seed.
    public class VistaTests
    {
        private static VistaLayer Layer(float distance, int seed = 1) => new($"at {distance}", distance, 100f, Color.grey, seed: seed);

        [Test]
        public void LayersAreDrawnNearestFirstAndAtMostTheMax()
        {
            var layers = new[] { Layer(3000f), null, Layer(600f), Layer(1500f), Layer(5000f) };

            List<VistaLayer> drawn = VistaLayer.Drawn(layers, VistaProfile.MaxLayers);

            Assert.That(drawn.ConvertAll(l => l.Distance), Is.EqualTo(new[] { 600f, 1500f, 3000f }), "the farthest left out, the empty entry skipped");
        }

        [Test]
        public void ARidgeStaysBetweenItsFloorAndItsTop()
        {
            foreach (float height in VistaRidge.Heights(Layer(1000f)))
                Assert.That(height, Is.InRange(0.25f, 1f), "the default floor is a quarter of the height");
        }

        [Test]
        public void ARidgeComesBackRoundWithoutASeam()
        {
            float[] heights = VistaRidge.Heights(Layer(1000f));
            float steepest = 0f;
            for (int i = 1; i < heights.Length; i++) steepest = Mathf.Max(steepest, Mathf.Abs(heights[i] - heights[i - 1]));

            float join = Mathf.Abs(heights[0] - heights[heights.Length - 1]);
            Assert.That(join, Is.LessThanOrEqualTo(steepest), "from the last column to the first is a step like any other");
        }

        [Test]
        public void TheSameSeedGivesTheSameRidge()
        {
            Assert.That(VistaRidge.Heights(Layer(1000f, seed: 4)), Is.EqualTo(VistaRidge.Heights(Layer(1000f, seed: 4))));
            Assert.That(VistaRidge.Heights(Layer(1000f, seed: 5)), Is.Not.EqualTo(VistaRidge.Heights(Layer(1000f, seed: 4))));
        }
    }
}
