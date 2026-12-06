using NUnit.Framework;
using UnityEngine;
using CGD.Core;
using CGD.Level;

namespace CGD.Tests
{
    // A faction's leanings (FactionLeanings): fortified entrances (EntranceBarrierStructureRule),
    // loops (LoopStructureRule), dead ends (DeadEndStructureRule) and which way its floor leans
    // (ElevationLean), each by the 60-30-10 rule (ConceptShare).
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

        [Test]
        public void ADeadEndIsAPocketAgainstTheWallOffTheRoutes()
        {
            RoomStructure structure = Room(SideDoor);
            Use<DeadEndStructureRule>(rule => rule.Carve(structure, new RandomStream(new Seed(3UL)), 1f));
            structure.AssignZones();

            Assert.Greater(structure.Partitions.Count, 0, "no dead end was carved");
            Assert.AreEqual(1, structure.ZoneCount, "a dead end divides the room");
            foreach (PartitionEdge edge in structure.Partitions)
            {
                Assert.IsFalse(structure.Has(edge.Tile, RoomTileTags.Walkway) && structure.Has(edge.Other, RoomTileTags.Walkway), "a dead end crosses the route");
                // A side wall runs straight in from the room's wall, at most a pocket deep (3 tiles).
                bool nearWall = Mathf.Min(edge.Tile.x, edge.Tile.y, 11 - edge.Tile.x, 7 - edge.Tile.y) < 3;
                Assert.IsTrue(nearWall, $"a dead end's side stands out in the room at {edge.Tile}");
            }
        }

        [Test]
        public void NoShareCarvesNoDeadEnd()
        {
            RoomStructure structure = Room(SideDoor);
            Use<DeadEndStructureRule>(rule => rule.Carve(structure, new RandomStream(new Seed(3UL)), 0f));
            Assert.AreEqual(0, structure.Partitions.Count);
        }

        [Test]
        public void ALoopStandsInTheContestWithFloorAllRoundAndKeepsTheWayRound()
        {
            var arrival = new Vector2Int(0, 4);
            RoomStructure structure = new RoomStructurePlanner().Prepare(RoomFootprint.Rectangle(new RectInt(0, 0, 14, 9)), 4f,
                                                                         new[] { arrival, new Vector2Int(13, 4) });
            structure.SetArrival(arrival);
            Assume.That(RoomFlowPlanner.KeepsFlank(structure, arrival), "an open hall has a way round");

            bool built = false;
            Use<LoopStructureRule>(rule => built = rule.TryLoop(structure, new RandomStream(new Seed(9UL))));
            structure.AssignZones();

            Assert.IsTrue(built, "no loop was stood");
            Assert.Greater(structure.Partitions.Count, 0);
            Assert.AreEqual(1, structure.ZoneCount, "a loop divides the room");
            Assert.IsTrue(RoomFlowPlanner.KeepsFlank(structure, arrival), "the loop closed the way round");
            RoomStructure marked = structure.Copy();
            RoomFlowPlanner.Mark(marked, arrival);
            foreach (PartitionEdge edge in structure.Partitions)
            {
                Assert.IsFalse(marked.Has(edge.Tile, RoomTileTags.Threshold | RoomTileTags.Goal), $"the loop stands outside the contest at {edge.Tile}");
                Assert.IsFalse(structure.Has(edge.Tile, RoomTileTags.Walkway) && structure.Has(edge.Other, RoomTileTags.Walkway), "a loop crosses the route");
            }
        }

        [Test]
        public void LoopsAndDeadEndsThinOnTheFrontier()
        {
            var design = ScriptableObject.CreateInstance<FactionDesign>();
            try
            {
                Assert.AreEqual(ConceptShare.Medium, new FactionStyle(design).LoopShare, 0.0001f, "a design left at Medium");
                Assert.AreEqual(ConceptShare.Medium * 0.5f, new FactionStyle(design, 0.5f).DeadEndShare, 0.0001f);
                Assert.AreEqual(0f, new FactionStyle(null).LoopShare);
                Assert.AreEqual(0f, new FactionStyle(null).DeadEndShare);
            }
            finally
            {
                Object.DestroyImmediate(design);
            }
        }

        private static RoomStructure Room(Vector2Int entrance) =>
            new RoomStructurePlanner().Prepare(RoomFootprint.Rectangle(new RectInt(0, 0, 12, 8)), 4f, new[] { entrance });

        private static void Use<T>(System.Action<T> act) where T : ScriptableObject
        {
            var rule = ScriptableObject.CreateInstance<T>();
            try
            {
                act(rule);
            }
            finally
            {
                Object.DestroyImmediate(rule);
            }
        }

        private static RoomStructure Barricaded(Vector2Int entrance, float share)
        {
            RoomStructure structure = Room(entrance);
            Use<EntranceBarrierStructureRule>(barrier => barrier.Fortify(structure, new RandomStream(new Seed(5UL)), share));
            structure.AssignZones();
            return structure;
        }
    }
}
