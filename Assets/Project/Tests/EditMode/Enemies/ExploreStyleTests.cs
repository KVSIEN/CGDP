using NUnit.Framework;
using CGD.Enemies;
using UnityEngine;

namespace CGD.Tests
{
    // Each faction explores its own way: TECH a little at a time from the edge of what it knows,
    // VOID the outskirts, walls and corners, BIO from concealment to concealment.
    public class ExploreStyleTests
    {
        private const float Far = float.PositiveInfinity;

        [Test]
        public void ExpandingPrefersTheNextStopCloseToItself()
        {
            float near = PatrolScoring.StyleBonus(ExploreStyle.Expand, 0.5f, 0.1f, Far, Far);
            float far  = PatrolScoring.StyleBonus(ExploreStyle.Expand, 0.5f, 0.9f, Far, Far);
            Assert.Greater(near, far);
        }

        [Test]
        public void ExpandingRangeGrowsWithWhatItHasCovered()
        {
            float fresh   = PatrolScoring.ExpandedRange(20f, 0);
            float learned = PatrolScoring.ExpandedRange(20f, 10);
            Assert.AreEqual(PatrolScoring.ExpandStart, fresh, 0.001f);
            Assert.Greater(learned, fresh);
            Assert.AreEqual(20f, PatrolScoring.ExpandedRange(20f, 1000), 0.001f, "never beyond its full range");
        }

        [Test]
        public void OutskirtsPreferTheEdgeOfItsRangeAndTheWalls()
        {
            float edgeByWall   = PatrolScoring.StyleBonus(ExploreStyle.Outskirts, 0.9f, 0.5f, 0.5f, Far);
            float edgeInOpen   = PatrolScoring.StyleBonus(ExploreStyle.Outskirts, 0.9f, 0.5f, 6f, Far);
            float middleInOpen = PatrolScoring.StyleBonus(ExploreStyle.Outskirts, 0.1f, 0.5f, 6f, Far);
            Assert.Greater(edgeByWall, edgeInOpen);
            Assert.Greater(edgeInOpen, middleInOpen);
        }

        [Test]
        public void ExpandingPrefersTheEdgeOfWhatItKnows()
        {
            float frontier = PatrolScoring.StyleBonus(ExploreStyle.Expand, 0.5f, 0.3f, Far, Far, frontierShare: 0.5f);
            float unknown  = PatrolScoring.StyleBonus(ExploreStyle.Expand, 0.5f, 0.3f, Far, Far, frontierShare: 0f);
            Assert.Greater(frontier, unknown);
        }

        [Test]
        public void OutskirtsPreferCornersToPeekRound()
        {
            float byCorner = PatrolScoring.StyleBonus(ExploreStyle.Outskirts, 0.5f, 0.5f, 0.5f, Far, cornerDistance: 1f);
            float byWall   = PatrolScoring.StyleBonus(ExploreStyle.Outskirts, 0.5f, 0.5f, 0.5f, Far);
            Assert.Greater(byCorner, byWall);
        }

        [Test]
        public void InsidePrefersConcealmentAboveAll()
        {
            float byBush      = PatrolScoring.StyleBonus(ExploreStyle.Inside, 0.9f, 0.5f, 0.5f, 1f);
            float openMiddle  = PatrolScoring.StyleBonus(ExploreStyle.Inside, 0.1f, 0.5f, 5f, Far);
            float edgeByWall  = PatrolScoring.StyleBonus(ExploreStyle.Inside, 0.9f, 0.5f, 0.5f, Far);
            Assert.Greater(byBush, openMiddle, "a bush at the edge of its range beats open floor in the middle");
            Assert.Greater(openMiddle, edgeByWall);
        }

        [Test]
        public void TheFrontierIsUncoveredGroundBesideCoveredGround()
        {
            var coverage = new PatrolCoverage();
            float cell = PatrolCoverage.CellSize;
            coverage.Visit(Vector3.zero, 0f);
            coverage.Visit(new Vector3(cell, 0f, 0f), 0f);

            Assert.AreEqual(0f, coverage.FrontierShare(Vector3.zero, 1f, 100f), "ground it has covered is no frontier");
            Assert.AreEqual(2f / 8f, coverage.FrontierShare(new Vector3(0f, 0f, cell), 1f, 100f), 0.001f);
            Assert.AreEqual(0f, coverage.FrontierShare(new Vector3(0f, 0f, cell * 5f), 1f, 100f), "deep in the unknown");
            Assert.AreEqual(0f, coverage.FrontierShare(new Vector3(0f, 0f, cell), 500f, 100f), "what it covered long ago is forgotten");
        }

        [Test]
        public void RoamingHasNoTaste()
        {
            Assert.AreEqual(0f, PatrolScoring.StyleBonus(ExploreStyle.Roam, 0.9f, 0.9f, 0.5f, 1f));
        }
    }
}
