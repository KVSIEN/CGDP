using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using CGD.Level;
using CGD.Map;

namespace CGD.Tests
{
    // A stairwell's flights: a straight one climbs its shaft's length; a switchback climbs its
    // first lane to a landing across the far end and its second lane back, the steps running on
    // without a gap; every switchback place puts both entries past the near end, each in front of
    // its own lane.
    public class StairwellShapeTests
    {
        private static MapConnection Link()
        {
            var graph = new MapGraph();
            MapNode a = graph.AddNode(MapNodeType.Combat, Vector2.zero), b = graph.AddNode(MapNodeType.Combat, Vector2.right);
            graph.Connect(a.Id, b.Id);
            return graph.GetConnection(a.Id, b.Id);
        }

        [Test]
        public void AStraightFlightClimbsTheShaftsLength()
        {
            var stairwell = new LevelStairwell(Link(), 0, new RectInt(0, 0, 8, 2), new Vector2Int(-1, 1), new Vector2Int(8, 1));

            Assert.AreEqual(8, stairwell.ClimbTiles);
            Assert.IsTrue(stairwell.TryGetFlight(new Vector2Int(5, 0), out Vector2Int up, out int step));
            Assert.AreEqual(Vector2Int.right, up);
            Assert.AreEqual(5, step);
        }

        [Test]
        public void ASwitchbackClimbsToItsLandingAndBack()
        {
            // Lanes along x, the first on row 0 in front of the lower entry, the landing at x = 4.
            var stairwell = new LevelStairwell(Link(), 0, new RectInt(0, 0, 5, 2), new Vector2Int(-1, 0), new Vector2Int(-1, 1), StairwellShape.Switchback);

            Assert.AreEqual(4, stairwell.LaneLength);
            Assert.AreEqual(8, stairwell.ClimbTiles);
            Assert.AreEqual(new RectInt(4, 0, 1, 2), stairwell.Landing);

            Assert.IsTrue(stairwell.TryGetFlight(new Vector2Int(0, 0), out Vector2Int up, out int step));
            Assert.AreEqual((Vector2Int.right, 0), (up, step), "the first lane starts at the lower entry");
            Assert.IsTrue(stairwell.TryGetFlight(new Vector2Int(3, 0), out _, out step));
            Assert.AreEqual(3, step, "and reaches the landing's height at its far end");
            Assert.IsFalse(stairwell.TryGetFlight(new Vector2Int(4, 1), out _, out _), "the landing has no flight");
            Assert.IsTrue(stairwell.TryGetFlight(new Vector2Int(3, 1), out up, out step));
            Assert.AreEqual((Vector2Int.left, 4), (up, step), "the second lane climbs back from the landing");
            Assert.IsTrue(stairwell.TryGetFlight(new Vector2Int(0, 1), out _, out step));
            Assert.AreEqual(7, step, "and tops out at the upper entry");
        }

        [Test]
        public void AnOpenWellHasNoFlightInItsWellAndClimbsItsLanesRoundIt()
        {
            // Lanes along x: the first on row 0, the well on row 1, the second on row 2; the landing at x = 4.
            var stairwell = new LevelStairwell(Link(), 0, new RectInt(0, 0, 5, 3), new Vector2Int(-1, 0), new Vector2Int(-1, 2), StairwellShape.OpenWell);

            Assert.AreEqual(1, stairwell.LaneWidth);
            Assert.AreEqual(8, stairwell.ClimbTiles);
            Assert.AreEqual(Vector2Int.up, stairwell.TowardSecondLane);
            for (int x = 0; x < 4; x++)
            {
                Assert.IsTrue(stairwell.InWell(new Vector2Int(x, 1)));
                Assert.IsFalse(stairwell.TryGetFlight(new Vector2Int(x, 1), out _, out _), "no flight in the well");
            }
            Assert.IsTrue(stairwell.TryGetFlight(new Vector2Int(0, 0), out _, out int foot));
            Assert.IsTrue(stairwell.TryGetFlight(new Vector2Int(0, 2), out _, out int head));
            Assert.AreEqual((0, 7), (foot, head), "the first lane climbs from the lower entry, the second tops out at the upper one");
        }

        [Test]
        public void EnemiesMayDropFromTheUpperFlightIntoTheWell()
        {
            var layout = new LevelLayout(1f, 8f);
            // Lanes along x: the first on row 0, the well on row 1, the second on row 2; the landing at x = 4.
            layout.AddStairwell(new LevelStairwell(Link(), 0, new RectInt(0, 0, 5, 3), new Vector2Int(-1, 0), new Vector2Int(-1, 2), StairwellShape.OpenWell));

            List<VaultLink> drops = DropLinkPlanner.Plan(layout);

            Assert.AreEqual(1, drops.Count);
            Assert.IsTrue(drops[0].OneWay, "a drop, not a climb");
            Assert.AreEqual(5.5f, drops[0].From.y, 1e-3f, "from half way up the upper flight's middle tile (step 5 of 8)");
            Assert.AreEqual(0f, drops[0].To.y, 1e-3f, "down to the well's floor");
            Assert.AreEqual(1.5f, drops[0].To.z, 1e-3f, "in the well's row");
        }

        [Test]
        public void EveryOpenWellPlaceHasItsWellBetweenItsLanes()
        {
            foreach (StairwellPlaces.Place place in StairwellPlaces.NearestSwitchbacks(new Vector2(10f, 10f), 2, 8, well: true))
            {
                Assert.AreEqual(StairwellShape.OpenWell, place.Shape);
                Assert.AreEqual(15, place.Shaft.width * place.Shaft.height, "two lanes, a well, four long, and a landing");
                var stairwell = new LevelStairwell(Link(), 0, place.Shaft, place.LowerEntry, place.UpperEntry, place.Shape);
                Vector2Int lowFoot = place.LowerEntry + stairwell.Inward, upHead = place.UpperEntry + stairwell.Inward;
                Assert.IsTrue(stairwell.TryGetFlight(lowFoot, out _, out int foot) && foot == 0);
                Assert.IsTrue(stairwell.TryGetFlight(upHead, out _, out int head) && head == stairwell.ClimbTiles - 1);
                Assert.IsTrue(stairwell.InWell(lowFoot + stairwell.TowardSecondLane), "the well lies beside the first lane, toward the second");
            }
        }

        [Test]
        public void EverySwitchbackPlaceHasBothEntriesPastItsNearEndBeforeTheirOwnLanes()
        {
            foreach (StairwellPlaces.Place place in StairwellPlaces.NearestSwitchbacks(new Vector2(10f, 10f), 2, 8))
            {
                Assert.AreEqual(StairwellShape.Switchback, place.Shape);
                Assert.AreEqual(10, place.Shaft.width * place.Shaft.height, "two lanes of one tile, four long, and a landing");
                var stairwell = new LevelStairwell(Link(), 0, place.Shaft, place.LowerEntry, place.UpperEntry, StairwellShape.Switchback);

                Vector2Int lowFoot = place.LowerEntry + stairwell.Inward, upHead = place.UpperEntry + stairwell.Inward;
                Assert.IsTrue(place.Shaft.Contains(lowFoot) && place.Shaft.Contains(upHead), "both entries face the shaft's near end");
                Assert.IsTrue(stairwell.TryGetFlight(lowFoot, out _, out int foot));
                Assert.IsTrue(stairwell.TryGetFlight(upHead, out _, out int head));
                Assert.AreEqual(0, foot, "the lower entry is at the foot of the climb");
                Assert.AreEqual(stairwell.ClimbTiles - 1, head, "the upper entry at its head");
            }
        }
    }
}
