using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using CGD.Core;
using CGD.Level;
using static CGD.Tests.RoomTestKit;

namespace CGD.Tests
{
    // The way a sneaking player crosses a fight room from hiding spot to hiding spot
    // (RoomStealthRoute), and the Bridge selection that puts cover on its longest open stretch.
    public class RoomStealthRouteTests
    {
        private const int Width = 14, Height = 9, CoverRow = 3;
        private static readonly Vector2Int WestDoor = new(0, 4);
        private static readonly Vector2Int EastDoor = new(Width - 1, 4);

        // A hall entered from the west with a way on to the east, with crates along one row from
        // the second column to the east wall but for the columns in `gaps`.
        private static RoomStructure Hall(params int[] gaps)
        {
            RoomStructure room = Room(Width, Height, WestDoor, EastDoor);
            var crates = new List<Vector2Int>();
            for (int x = 1; x < Width; x++)
                if (System.Array.IndexOf(gaps, x) < 0) crates.Add(new Vector2Int(x, CoverRow));
            Assert.That(room.TryClaim(crates, RoomTileTags.Prop), Is.True);
            RoomFlowPlanner.Mark(room, WestDoor);
            return room;
        }

        private static RoomStructure OpenHall()
        {
            RoomStructure room = Room(Width, Height, WestDoor, EastDoor);
            RoomFlowPlanner.Mark(room, WestDoor);
            return room;
        }

        [Test]
        public void AnOpenHallHasNoSneakRoute()
        {
            RoomStructure room = OpenHall();
            RoomStealthRoute route = RoomStealthRoute.Find(room, null);

            Assert.That(route, Is.Not.Null);
            Assert.That(route.IsCovered, Is.False);
            Assert.That(route.Gap, Is.GreaterThan(RoomStealthRoute.MaxGap));
            Assert.That(RoomStealthRoute.Miss(room, null), Is.EqualTo(1));
        }

        [Test]
        public void ARowOfCoverIsARouteWithNoOpenStretch()
        {
            RoomStructure room = Hall();
            RoomStealthRoute route = RoomStealthRoute.Find(room, null);

            Assert.That(route.Gap, Is.Zero);
            Assert.That(route.Path[0], Is.EqualTo(WestDoor));
            Assert.That(route.Path[route.Path.Count - 1], Is.EqualTo(EastDoor));
            Assert.That(RoomStealthRoute.Miss(room, null), Is.Zero);
        }

        [Test]
        public void TheGapIsTheLongestOpenStretchOnTheBestWay()
        {
            // Through the hole in the row itself: its end tiles sit beside the crates either side.
            RoomStructure room = Hall(5, 6, 7, 8, 9);
            RoomStealthRoute route = RoomStealthRoute.Find(room, null);

            Assert.That(route.Gap, Is.EqualTo(3));
            Assert.That(route.WorstStretch.Count, Is.EqualTo(3));
            foreach (Vector2Int tile in route.WorstStretch)
                Assert.That(tile.x, Is.InRange(6, 8), $"tile {tile}");
            Assert.That(route.IsCovered, Is.False);
        }

        [Test]
        public void ConcealmentHidesWhoeverLiesInIt()
        {
            RoomStructure room = OpenHall();
            var grass = new HashSet<Vector2Int>();
            for (int x = 0; x < Width; x++) grass.Add(new Vector2Int(x, 4));

            Assert.That(RoomStealthRoute.Find(room, grass).Gap, Is.Zero);
        }

        [Test]
        public void TheRoomsOwnWallsHideNobody()
        {
            RoomStructure room = OpenHall();
            Assert.That(RoomStealthRoute.IsHidden(room, new Vector2Int(Width / 2, 0), null), Is.False);
            Assert.That(RoomStealthRoute.IsHidden(room, WestDoor, null), Is.True, "the threshold is the player's foothold");
        }

        [Test]
        public void ASmallRoomOrOneWithNoWayInHasNoRoute()
        {
            RoomStructure small = Room(6, 6, new Vector2Int(0, 2), new Vector2Int(5, 2));
            RoomFlowPlanner.Mark(small, new Vector2Int(0, 2));
            Assert.That(RoomStealthRoute.Find(small, null), Is.Null);
            Assert.That(RoomStealthRoute.Miss(small, null), Is.Zero);

            Assert.That(RoomStealthRoute.Find(Room(Width, Height, WestDoor, EastDoor), null), Is.Null);
        }

        [Test]
        public void BridgeCoverGoesBesideTheOpenStretch()
        {
            for (int seed = 0; seed < Seeds; seed++)
            {
                RoomStructure room = Hall(6, 7, 8);
                RoomPropPlacement bridge = Placement(1, 1);
                bridge.Selection = PropSelection.Bridge;
                bridge.Avoid = RoomTileTags.Structure | RoomTileTags.Prop;

                RoomPropPlanner planner = Planner(room, seed);
                planner.Add(bridge);

                Assert.That(planner.Planned.Count, Is.EqualTo(1), $"seed {seed}");
                Assert.That(RoomStealthRoute.Find(room, null).Gap, Is.LessThan(3), $"seed {seed}: {TileOf(planner.Planned[0])}");
            }
        }

        [Test]
        public void BridgeCoverChainsDownTheRoute()
        {
            for (int seed = 0; seed < Seeds; seed++)
            {
                RoomStructure room = OpenHall();
                RoomPropPlacement bridge = Placement(6, 6);
                bridge.Selection = PropSelection.Bridge;
                bridge.Avoid = RoomTileTags.Structure | RoomTileTags.Prop;
                int before = RoomStealthRoute.Find(room, null).Gap;

                RoomPropPlanner planner = Planner(room, seed);
                planner.Add(bridge);

                Assert.That(RoomStealthRoute.Find(room, null).Gap, Is.LessThan(before), $"seed {seed}");
            }
        }
    }
}
