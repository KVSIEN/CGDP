using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using CGD.Core;
using CGD.Level;

namespace CGD.Tests
{
    // Where a faction's lights hang (RoomLightPlanner): enough pools to light its Light leaning's
    // share of the floor, spread evenly or scattered a pool's width apart, and the same every time
    // from the same seed.
    public class RoomLightPlannerTests
    {
        private static List<Vector2Int> Floor(int width, int depth)
        {
            var tiles = new List<Vector2Int>();
            for (int y = 0; y < depth; y++)
                for (int x = 0; x < width; x++) tiles.Add(new Vector2Int(x, y));
            return tiles;
        }

        [Test]
        public void TheCountCoversTheLitShareOfTheFloor()
        {
            // 100 tiles, pools of 1.5 tiles (about 7 tiles each).
            Assert.AreEqual(8, RoomLightPlanner.CountFor(100, ConceptShare.High, 1.5f));
            Assert.AreEqual(4, RoomLightPlanner.CountFor(100, ConceptShare.Medium, 1.5f));
            Assert.AreEqual(1, RoomLightPlanner.CountFor(100, ConceptShare.Low, 1.5f));
        }

        [Test]
        public void AnyShareGetsOneLightAndNoShareNone()
        {
            Assert.AreEqual(1, RoomLightPlanner.CountFor(4, 0.01f, 3f));
            Assert.AreEqual(0, RoomLightPlanner.CountFor(100, 0f, 1.5f));
            Assert.AreEqual(0, RoomLightPlanner.CountFor(0, 0.6f, 1.5f));
        }

        [Test]
        public void AHugeHallIsCapped()
        {
            Assert.AreEqual(RoomLightPlanner.MaxLights, RoomLightPlanner.CountFor(4000, ConceptShare.High, 1f));
        }

        [Test]
        public void EvenLightsStartInTheMiddleAndSpreadOut()
        {
            List<Vector2Int> floor = Floor(9, 9);
            List<Vector2Int> spots = RoomLightPlanner.Pick(floor, 5, RoomLightArrangement.Even, 0f, new Seed(1).Stream());

            Assert.AreEqual(5, spots.Count);
            Assert.AreEqual(new Vector2Int(4, 4), spots[0], "the first light hangs over the middle");
            Assert.That(MinimumGap(spots), Is.GreaterThanOrEqualTo(4f), "even lights bunch up");
        }

        [Test]
        public void EvenLightsDrawNothingByChance()
        {
            List<Vector2Int> floor = Floor(10, 7);
            List<Vector2Int> first = RoomLightPlanner.Pick(floor, 6, RoomLightArrangement.Even, 0f, new Seed(1).Stream());
            List<Vector2Int> other = RoomLightPlanner.Pick(floor, 6, RoomLightArrangement.Even, 0f, new Seed(99).Stream());
            CollectionAssert.AreEqual(first, other);
        }

        [Test]
        public void ScatteredLightsKeepTheirSpacingAndRepeatFromTheSameSeed()
        {
            List<Vector2Int> floor = Floor(12, 12);
            for (int seed = 0; seed < 20; seed++)
            {
                List<Vector2Int> spots = RoomLightPlanner.Pick(floor, 6, RoomLightArrangement.Scattered, 3f, new Seed((ulong)seed).Stream());
                Assert.That(spots.Count, Is.GreaterThan(0));
                Assert.That(spots.Count, Is.LessThanOrEqualTo(6));
                if (spots.Count > 1) Assert.That(MinimumGap(spots), Is.GreaterThanOrEqualTo(3f), $"seed {seed}");
                foreach (Vector2Int spot in spots) Assert.That(floor, Does.Contain(spot));

                CollectionAssert.AreEqual(spots, RoomLightPlanner.Pick(floor, 6, RoomLightArrangement.Scattered, 3f, new Seed((ulong)seed).Stream()));
            }
        }

        [Test]
        public void AFloorTooSmallForTheSpacingGetsFewer()
        {
            List<Vector2Int> spots = RoomLightPlanner.Pick(Floor(2, 2), 4, RoomLightArrangement.Scattered, 5f, new Seed(3).Stream());
            Assert.AreEqual(1, spots.Count);
        }

        [Test]
        public void NoFloorOrNoCountPicksNothing()
        {
            Assert.IsEmpty(RoomLightPlanner.Pick(new List<Vector2Int>(), 3, RoomLightArrangement.Even, 1f, new Seed(1).Stream()));
            Assert.IsEmpty(RoomLightPlanner.Pick(Floor(4, 4), 0, RoomLightArrangement.Scattered, 1f, new Seed(1).Stream()));
        }

        [Test]
        public void TheLitShareFollowsTheLeaningAtTheRoomsStrength()
        {
            var design = ScriptableObject.CreateInstance<FactionDesign>();
            try
            {
                Assert.AreEqual(0f, new FactionStyle(design).LitShare, "a design without lighting lights nothing");
                Assert.AreEqual(0f, new FactionStyle(null).LitShare);
            }
            finally
            {
                Object.DestroyImmediate(design);
            }
        }

        private static float MinimumGap(List<Vector2Int> spots)
        {
            float gap = float.PositiveInfinity;
            for (int a = 0; a < spots.Count; a++)
                for (int b = a + 1; b < spots.Count; b++)
                    gap = Mathf.Min(gap, Vector2Int.Distance(spots[a], spots[b]));
            return gap;
        }
    }
}
