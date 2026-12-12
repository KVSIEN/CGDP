using System;
using NUnit.Framework;
using UnityEngine;
using CGD.Core;
using CGD.Level;
using CGD.Stealth;
using static CGD.Tests.RoomTestKit;
using Object = UnityEngine.Object;

namespace CGD.Tests
{
    // A room's concealment, cover and hazards are read off its floor: concealment patches for
    // concealment, floor with hard cover beside it for cover, hazard props for hazards, each then
    // a part of the room's mix. How narrow
    // it is and its longest lane are read too, for the Room Lab, but set no level.
    public class RoomTraitMeasureTests
    {
        [Test]
        public void ACorridorIsAllNarrowButItsOwnWallsAreNoCover()
        {
            RoomStructure room = Room(2, 12, new Vector2Int(0, 0));
            RoomTraitReading reading = RoomTraitMeasure.Measure(room, Array.Empty<PlannedProp>());

            Assert.AreEqual(1f, reading.NarrowShare, 0.001f);
            Assert.AreEqual(0f, reading.CoveredShare, "the room's own walls count as cover");
            Assert.AreEqual(TraitPriority.Low, reading.LevelOf(RoomTrait.Cover));
        }

        [Test]
        public void AnEmptyHallHasALongLaneButNothingToShootFrom()
        {
            RoomStructure room = Room(12, 12, new Vector2Int(11, 6));
            RoomTraitReading reading = RoomTraitMeasure.Measure(room, Array.Empty<PlannedProp>());

            Assert.AreEqual(12, reading.LongestLane);
            Assert.IsFalse(reading.LaneHasCover);
            Assert.AreEqual(TraitPriority.Low, reading.LevelOf(RoomTrait.Cover));
            Assert.AreEqual(TraitPriority.Low, reading.LevelOf(RoomTrait.Concealment));
            Assert.AreEqual(TraitPriority.Low, reading.LevelOf(RoomTrait.Hazards));
        }

        [Test]
        public void APillarCoversTheFloorRoundIt()
        {
            RoomStructure room = Room(12, 12, new Vector2Int(11, 6));
            Assert.IsTrue(room.TryAddPillar(new Vector2(2.5f, 2.5f), 0.8f, null));   // off the walkway along row 6

            RoomTraitReading reading = RoomTraitMeasure.Measure(room, Array.Empty<PlannedProp>());

            Assert.AreEqual(4f / 143f, reading.CoveredShare, 0.0001f, "the four tiles beside the pillar, of the floor left");
            Assert.IsTrue(reading.LaneHasCover);
        }

        [Test]
        public void AWallAcrossTheRoomCoversBothSidesOfIt()
        {
            RoomStructure room = Room(12, 12, new Vector2Int(11, 6));
            var edges = new System.Collections.Generic.List<PartitionEdge>();
            for (int y = 0; y < 4; y++) edges.Add(new PartitionEdge(new Vector2Int(5, y), new Vector2Int(6, y), 1.1f, dividesZones: false));
            Assert.IsTrue(room.TryAddPartition(edges));

            RoomTraitReading reading = RoomTraitMeasure.Measure(room, Array.Empty<PlannedProp>());

            Assert.AreEqual(8f / 144f, reading.CoveredShare, 0.0001f, "a half wall is cover for both sides, as a full one is");
        }

        [Test]
        public void HazardsCountAsHazardFloor()
        {
            var ice = new GameObject("Ice", typeof(MeshRenderer), typeof(CGD.Combat.DamageZone), typeof(CGD.Combat.HazardPatch));
            try
            {
                RoomStructure room = Room(10, 10, new Vector2Int(9, 5));
                var props = new[] { new PlannedProp(ice, new Vector2(1f, 1f), 0f, new RectInt(0, 0, 2, 2), decor: true) };

                RoomTraitReading reading = RoomTraitMeasure.Measure(room, props);

                Assert.AreEqual(0.04f, reading.HazardShare, 0.001f);
                Assert.AreEqual(1f, reading.MixOf(RoomTrait.Hazards), "the room's only trait is all of its mix");
                Assert.AreEqual(0.4f, reading.UnitsOf(RoomTrait.Hazards), 0.001f);
                Assert.AreEqual(0f, reading.ConcealedShare, "ice hides nobody");
            }
            finally
            {
                Object.DestroyImmediate(ice);
            }
        }

        [Test]
        public void ConcealmentPatchesCountAsConcealedFloor()
        {
            var patch = new GameObject("Patch", typeof(BoxCollider), typeof(ConcealmentZone));
            try
            {
                RoomStructure room = Room(10, 10, new Vector2Int(9, 5));
                var props = new[] { new PlannedProp(patch, new Vector2(1f, 1f), 0f, new RectInt(0, 0, 2, 2), decor: true) };

                RoomTraitReading reading = RoomTraitMeasure.Measure(room, props);

                Assert.AreEqual(0.04f, reading.ConcealedShare, 0.001f);
                Assert.AreEqual(TraitPriority.High, reading.LevelOf(RoomTrait.Concealment), "the room's only trait");
            }
            finally
            {
                Object.DestroyImmediate(patch);
            }
        }

        [Test]
        public void ConcealmentTheStructureLaysCountsToo()
        {
            var grass = new GameObject("Grass", typeof(BoxCollider), typeof(ConcealmentZone));
            try
            {
                RoomStructure room = Room(10, 10, new Vector2Int(9, 5));
                room.AddFixture(new StructureFixture(new Vector2(2.5f, 2.5f), Vector2Int.up, grass));
                room.AddFixture(new StructureFixture(new Vector2(3.5f, 2.5f), Vector2Int.up, grass));

                Assert.AreEqual(0.02f, RoomTraitMeasure.Measure(room, System.Array.Empty<PlannedProp>()).ConcealedShare, 0.001f, "a tile each");
            }
            finally
            {
                Object.DestroyImmediate(grass);
            }
        }

        [Test]
        public void PropsWithoutConcealmentDontHideAnyone()
        {
            var crate = new GameObject("Crate");
            try
            {
                RoomStructure room = Room(10, 10, new Vector2Int(9, 5));
                var props = new[] { new PlannedProp(crate, new Vector2(1f, 1f), 0f, new RectInt(0, 0, 2, 2), decor: true) };

                Assert.AreEqual(0f, RoomTraitMeasure.Measure(room, props).ConcealedShare);
            }
            finally
            {
                Object.DestroyImmediate(crate);
            }
        }
    }
}
