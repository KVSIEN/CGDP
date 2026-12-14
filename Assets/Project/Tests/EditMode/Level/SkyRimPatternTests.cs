using NUnit.Framework;
using UnityEngine;
using CGD.Level;

namespace CGD.Tests
{
    // The sky giving the ship away (SkyRimPattern): only the band above the rim breaks, into shards
    // with seams of light between them and hull behind where they fell, more so toward the rim,
    // the same once round the dome as at its start; the ship (seams, hull) is told apart from the
    // projected sky, so a vista is drawn only where the sky is (ShowsShip).
    public class SkyRimPatternTests
    {
        private static readonly Color Sky = new(0.4f, 0.6f, 0.9f), Hull = new(0.17f, 0.18f, 0.2f), Seam = new(0.75f, 0.92f, 1f);

        private static (int hull, int seam, int sky) Count(SkyRimPattern pattern, float from, float to)
        {
            int hull = 0, seam = 0, sky = 0;
            for (int y = 0; y < 40; y++)
                for (int x = 0; x < 400; x++)
                {
                    Color colour = pattern.ColourAt(x / 400f, Mathf.Lerp(from, to, y / 40f), Sky, Hull, Seam);
                    if (colour == Seam) seam++;
                    else if (colour == Hull || colour == Hull * 0.6f) hull++;
                    else sky++;
                }
            return (hull, seam, sky);
        }

        [Test]
        public void AboveTheBandTheSkyIsWhole()
        {
            var pattern = new SkyRimPattern(0.2f, 1);
            Assert.AreEqual(Sky, pattern.ColourAt(0.3f, 0.25f, Sky, Hull, Seam));
            Assert.AreEqual(Sky, new SkyRimPattern(0f, 1).ColourAt(0.3f, 0.01f, Sky, Hull, Seam), "no band, no break");
        }

        [Test]
        public void TheBandBreaksIntoShardsWithSeamsAndHullMoreNearTheRim()
        {
            var pattern = new SkyRimPattern(0.2f, 1);
            (int lowHull, int lowSeam, int lowSky) = Count(pattern, 0f, 0.066f);
            (int highHull, _, _) = Count(pattern, 0.133f, 0.2f);
            Assert.Greater(lowSeam, 0, "seams of light");
            Assert.Greater(lowHull, 0, "hull where shards fell");
            Assert.Greater(lowSky, 0, "shards still up");
            Assert.Greater(lowHull, highHull, "more fallen toward the rim");
        }

        [Test]
        public void ItMeetsItselfOnceRound()
        {
            var pattern = new SkyRimPattern(0.2f, 3);
            for (int y = 0; y < 20; y++)
            {
                float elevation = y * 0.01f;
                Assert.AreEqual(pattern.ColourAt(0f, elevation, Sky, Hull, Seam), pattern.ColourAt(1f, elevation, Sky, Hull, Seam), $"at {elevation}");
            }
        }

        [Test]
        public void TheShipShowsExactlyWhereSeamsAndHullAreDrawn()
        {
            var pattern = new SkyRimPattern(0.2f, 1);
            int ship = 0;
            for (int y = 0; y < 40; y++)
                for (int x = 0; x < 400; x++)
                {
                    float around = x / 400f, elevation = y * 0.006f;
                    Color colour = pattern.ColourAt(around, elevation, Sky, Hull, Seam);
                    bool drawnAsShip = colour == Seam || colour == Hull || colour == Hull * 0.6f;
                    Assert.AreEqual(drawnAsShip, pattern.ShowsShip(around, elevation), $"at {around}, {elevation}");
                    if (drawnAsShip) ship++;
                }
            Assert.Greater(ship, 0);
        }
    }
}
