using NUnit.Framework;
using UnityEngine;
using CGD.Core;
using CGD.Level;

namespace CGD.Tests
{
    // A faction's leanings (FactionLeanings): fortified entrances (EntranceBarrierStructureRule)
    // and which way its floor leans (ElevationLean). Medium is the ship as it was.
    public class FactionLeaningsTests
    {
        // A 12 × 8 room entered from the middle of its left wall: the route in runs along y = 4.
        private static readonly Vector2Int SideDoor = new(0, 4);

        [Test]
        public void ABarrierFlanksTheWayInWithItsGapOnTheRoute()
        {
            RoomStructure structure = Barricaded(SideDoor, 1f);

            foreach (int y in new[] { 2, 3, 5, 6 })
                Assert.IsTrue(structure.IsPartitioned(new Vector2Int(2, y), new Vector2Int(3, y)), $"no barrier at y = {y}");
            Assert.IsFalse(structure.IsPartitioned(new Vector2Int(2, 4), new Vector2Int(3, 4)), "the way in is walled");
            Assert.AreEqual(1, structure.ZoneCount, "a barrier divides the room");
        }

        [Test]
        public void NoShareBuildsNoBarrier()
        {
            RoomStructure structure = Barricaded(SideDoor, 0f);
            Assert.AreEqual(0, structure.Partitions.Count);
        }

        [Test]
        public void ADoorwayInACornerIsSkipped()
        {
            RoomStructure structure = Barricaded(Vector2Int.zero, 1f);
            Assert.AreEqual(0, structure.Partitions.Count);
        }

        [TestCase(TraitPriority.Low, 0f)]
        [TestCase(TraitPriority.Medium, 0.5f)]
        [TestCase(TraitPriority.High, 1f)]
        public void FortificationSetsTheShareOfDoorways(TraitPriority level, float share)
        {
            Assert.AreEqual(share, EntranceBarrierStructureRule.ShareFor(level));
        }

        [Test]
        public void MediumHighGroundLeansNowhere()
        {
            AssertNeutral(ElevationLean.For(TraitPriority.Medium, 1f));
            AssertNeutral(ElevationLean.For(TraitPriority.High, 0f));
            AssertNeutral(new FactionStyle(null).ElevationLean);
        }

        [Test]
        public void HighGroundRaisesAndLowGroundSinks()
        {
            ElevationLean high = ElevationLean.For(TraitPriority.High, 1f), low = ElevationLean.For(TraitPriority.Low, 1f);
            Assert.Greater(high.RaiseWeight, high.SinkWeight);
            Assert.Greater(low.SinkWeight, low.RaiseWeight);
            Assert.Greater(high.ShareScale, 1f);

            var platform = ScriptableObject.CreateInstance<ElevationStructureRule>();
            var partition = ScriptableObject.CreateInstance<PartitionStructureRule>();
            try
            {
                Assert.AreEqual(high.RaiseWeight, high.WeightOf(platform), "a platform is not weighed as raising");
                Assert.AreEqual(1f, high.WeightOf(partition), "a rule that takes no floor is weighed");
            }
            finally
            {
                Object.DestroyImmediate(platform);
                Object.DestroyImmediate(partition);
            }
        }

        [Test]
        public void OnTheFrontierTheLeanIsThinner()
        {
            ElevationLean full = ElevationLean.For(TraitPriority.High, 1f), frontier = ElevationLean.For(TraitPriority.High, 0.4f);
            Assert.AreEqual(Mathf.Lerp(1f, full.RaiseWeight, 0.4f), frontier.RaiseWeight, 0.0001f);
            Assert.AreEqual(Mathf.Lerp(1f, full.SinkWeight, 0.4f), frontier.SinkWeight, 0.0001f);
        }

        private static void AssertNeutral(ElevationLean lean)
        {
            Assert.AreEqual(1f, lean.ShareScale);
            Assert.AreEqual(1f, lean.RaiseWeight);
            Assert.AreEqual(1f, lean.SinkWeight);
        }

        private static RoomStructure Barricaded(Vector2Int entrance, float share)
        {
            RoomStructure structure = new RoomStructurePlanner().Prepare(RoomFootprint.Rectangle(new RectInt(0, 0, 12, 8)), 4f, new[] { entrance });
            var barrier = ScriptableObject.CreateInstance<EntranceBarrierStructureRule>();
            try
            {
                barrier.Fortify(structure, new RandomStream(new Seed(5UL)), share);
                structure.AssignZones();
                return structure;
            }
            finally
            {
                Object.DestroyImmediate(barrier);
            }
        }
    }
}
