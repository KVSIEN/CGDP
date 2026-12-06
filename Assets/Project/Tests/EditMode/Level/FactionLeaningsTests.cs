using NUnit.Framework;
using UnityEngine;
using CGD.Core;
using CGD.Level;

namespace CGD.Tests
{
    // A faction's leanings (FactionLeanings): fortified entrances (EntranceBarrierStructureRule)
    // and which way its floor leans (ElevationLean), each by the 60-30-10 rule (ConceptShare).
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

        [TestCase(TraitPriority.Low, 0.1f)]
        [TestCase(TraitPriority.Medium, 0.3f)]
        [TestCase(TraitPriority.High, 0.6f)]
        public void LevelsFollowSixtyThirtyTen(TraitPriority level, float share)
        {
            Assert.AreEqual(share, ConceptShare.Of(level), 0.0001f);
            Assert.AreEqual(share, ElevationLean.For(level, 1f).RaiseShareFrom(0.9f), 0.0001f, "the raising share of the picks");
        }

        [Test]
        public void FortificationIsTheShareOfDoorwaysAtTheRoomsStrength()
        {
            var design = ScriptableObject.CreateInstance<FactionDesign>();
            try
            {
                Assert.AreEqual(ConceptShare.Medium, new FactionStyle(design).FortifiedShare, 0.0001f, "a design left at Medium");
                Assert.AreEqual(ConceptShare.Medium * 0.4f, new FactionStyle(design, 0.4f).FortifiedShare, 0.0001f);
                Assert.AreEqual(0f, new FactionStyle(null).FortifiedShare);
            }
            finally
            {
                Object.DestroyImmediate(design);
            }
        }

        [Test]
        public void WithoutADesignTheFloorLeansNowhere()
        {
            Assert.IsTrue(new FactionStyle(null).ElevationLean.IsNeutral);
            Assert.IsTrue(ElevationLean.For(TraitPriority.High, 0f).IsNeutral);
            Assert.AreEqual(0.9f, ElevationLean.Neutral.RaiseShareFrom(0.9f), "neutral keeps the budget's own share");
        }

        [Test]
        public void OnTheFrontierTheLeanMovesBackTowardTheBudgetsOwn()
        {
            ElevationLean frontier = ElevationLean.For(TraitPriority.Low, 0.4f);
            Assert.AreEqual(Mathf.Lerp(0.9f, ConceptShare.Low, 0.4f), frontier.RaiseShareFrom(0.9f), 0.0001f);
        }

        [Test]
        public void ElevationRulesSayWhichWayTheyGo()
        {
            var platform = ScriptableObject.CreateInstance<ElevationStructureRule>();
            var partition = ScriptableObject.CreateInstance<PartitionStructureRule>();
            try
            {
                Assert.AreEqual(1, ElevationLean.DirectionOf(platform), "a platform raises");
                Assert.AreEqual(0, ElevationLean.DirectionOf(partition), "a rule that takes no floor");
            }
            finally
            {
                Object.DestroyImmediate(platform);
                Object.DestroyImmediate(partition);
            }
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
