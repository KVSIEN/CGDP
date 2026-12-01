using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using CGD.Level;
using CGD.Map;

namespace CGD.Tests
{
    public class RoomCompactorTests
    {
        private const int RoomSize = 6;
        // Empty tiles RoomCompactor keeps between rooms of different groups.
        private const int Clearance = 3;

        private MapGraph _graph;
        private LevelLayout _layout;
        private Dictionary<MapConnection, DirectLink> _links;

        [SetUp]
        public void Build()
        {
            _graph  = new MapGraph();
            _layout = new LevelLayout(1f);
            _links  = new Dictionary<MapConnection, DirectLink>();
        }

        private int Add(int x, int y, int deck = 0, int size = RoomSize)
        {
            MapNode node = _graph.AddNode(MapNodeType.Combat, new Vector2(x, y));
            node.Deck = deck;
            _layout.AddRoom(new LevelRoom(node, RoomFootprint.Rectangle(new RectInt(x, y, size, size)), null, 4f));
            return node.Id;
        }

        private MapConnection Connect(int a, int b)
        {
            _graph.Connect(a, b);
            return _graph.Connections[_graph.Connections.Count - 1];
        }

        private RectInt BoundsOf(int id) => _layout.Rooms[id].Footprint.Bounds;

        private static int Gap(RectInt a, RectInt b) =>
            Mathf.Max(0, a.xMin - b.xMax, b.xMin - a.xMax) + Mathf.Max(0, a.yMin - b.yMax, b.yMin - a.yMax);

        // Empty tiles between the two rooms' bounds, along the axis they are furthest apart on.
        private static int Apart(RectInt a, RectInt b) =>
            Mathf.Max(Mathf.Max(0, a.xMin - b.xMax, b.xMin - a.xMax), Mathf.Max(0, a.yMin - b.yMax, b.yMin - a.yMax));

        [Test]
        public void RoomsAHallwayJoinsArePulledToAShortHallway()
        {
            int a = Add(0, 0), b = Add(30, 0);
            Connect(a, b);

            RoomCompactor.Compact(_graph, _layout, _links);

            Assert.AreEqual(RoomCompactor.ShortestHallway, Gap(BoundsOf(a), BoundsOf(b)));
        }

        [Test]
        public void ARoomInTheWayKeepsAHallwaysWidthClear()
        {
            int a = Add(0, 0), b = Add(30, 0), between = Add(12, 0);
            Connect(a, b);

            RoomCompactor.Compact(_graph, _layout, _links);

            Assert.Greater(Apart(BoundsOf(a), BoundsOf(between)), Clearance - 1);
            Assert.Greater(Apart(BoundsOf(b), BoundsOf(between)), Clearance - 1);
            Assert.Less(Gap(BoundsOf(a), BoundsOf(b)), 30 - RoomSize, "neither room moved");
        }

        [Test]
        public void RoomsFittedDoorToDoorMoveWithTheirLink()
        {
            int a = Add(0, 0), b = Add(7, 0), far = Add(40, 0);
            MapConnection direct = Connect(a, b);
            direct.Direct = true;
            _links[direct] = new DirectLink(new[] { new Vector2Int(6, 2) }, new Vector2Int(5, 2), new Vector2Int(7, 2));
            Connect(b, far);

            RoomCompactor.Compact(_graph, _layout, _links);

            DirectLink link = _links[direct];
            Assert.AreEqual(1, BoundsOf(b).xMin - BoundsOf(a).xMax, "the fitted pair came apart");
            Assert.IsTrue(_layout.Rooms[a].Footprint.Contains(link.InsideA));
            Assert.IsTrue(_layout.Rooms[b].Footprint.Contains(link.InsideB));
            Assert.IsNull(_layout.RoomAt(link.OutsideA));
        }

        [Test]
        public void ARoomStaysOverTheRoomItsStairwellJoins()
        {
            int below = Add(0, 0), above = Add(0, 0, deck: 1), beside = Add(30, 0);
            Connect(below, above);
            Connect(below, beside);

            RoomCompactor.Compact(_graph, _layout, _links);

            Assert.AreEqual(BoundsOf(below).center, BoundsOf(above).center);
        }

        // A room upstairs with a stairwell to a room at each end of the deck below: pulled both ways,
        // it still closes on the nearer, as the other is stacked under its own room upstairs.
        [Test]
        public void TwoStairwellsPullingOppositeWaysDontHoldARoomApartFromBoth()
        {
            int left = Add(0, 0), right = Add(60, 0), upstairs = Add(20, 0, deck: 1), farUpstairs = Add(60, 0, deck: 1);
            Connect(left, upstairs);
            Connect(upstairs, right);
            Connect(right, farUpstairs);

            RoomCompactor.Compact(_graph, _layout, _links);

            Assert.LessOrEqual(Gap(BoundsOf(left), BoundsOf(upstairs)) + Gap(BoundsOf(upstairs), BoundsOf(right)), RoomCompactor.ShortestHallway,
                               "the stairs' corridors are short at both ends");
        }

        // Rooms whose only hallway leads to one room move with it, so they never hold it back: here
        // each of the middle pair has one at its far side, already a short hallway away, which a step
        // toward the other would lengthen as much as it shortens theirs.
        [Test]
        public void RoomsHangingOffARoomMoveWithIt()
        {
            int leftTail = Add(-10, 0), left = Add(0, 0), right = Add(40, 0), rightTail = Add(50, 0);
            Connect(leftTail, left);
            Connect(left, right);
            Connect(right, rightTail);

            RoomCompactor.Compact(_graph, _layout, _links);

            Assert.AreEqual(RoomCompactor.ShortestHallway, Gap(BoundsOf(left), BoundsOf(right)));
            Assert.AreEqual(RoomCompactor.ShortestHallway, Gap(BoundsOf(leftTail), BoundsOf(left)));
            Assert.AreEqual(RoomCompactor.ShortestHallway, Gap(BoundsOf(right), BoundsOf(rightTail)));
        }

        // A link climbing through its lower room: the room rises into the deck above, so the room it
        // leads to steps off it, to a hallway's distance, and so does any other room up there.
        [Test]
        public void RoomsUpstairsStepOffAHallALinkClimbsThrough()
        {
            var settings = UnityEditor.AssetDatabase.LoadAssetAtPath<LevelBuildSettings>("Assets/Project/Data/Level/DefaultLevelBuildSettings.asset");
            var place = ScriptableObject.CreateInstance<RoomFunction>();
            try
            {
                MapNode hallNode = _graph.AddNode(MapNodeType.Combat, Vector2.zero);
                _layout.AddRoom(new LevelRoom(hallNode, RoomFootprint.Rectangle(new RectInt(0, 0, 16, 14)), place, 4f));
                int hall = hallNode.Id, upstairs = Add(2, 2, deck: 1), other = Add(12, 4, deck: 1);
                MapConnection climb = Connect(hall, upstairs);
                climb.Stairwell = StairwellPlacement.ThroughLowerRoom;
                Connect(upstairs, other);

                ThroughHalls halls = ThroughHalls.Plan(_graph, _layout, settings, new CGD.Core.Seed(1));
                Assert.IsTrue(halls.Has(climb), "a long straight wall takes the stair");
                RoomCompactor.Compact(_graph, _layout, _links, halls);

                RectInt reach = BoundsOf(hall);
                reach.min -= Vector2Int.one;
                reach.max += Vector2Int.one;
                foreach (int id in new[] { upstairs, other })
                    Assert.IsFalse(reach.Overlaps(BoundsOf(id)), $"room {id} stands off the hall and the ring round it");
                Assert.LessOrEqual(Gap(BoundsOf(hall), BoundsOf(upstairs)), RoomCompactor.ShortestHallway + Clearance, "beside it, a short corridor away");
            }
            finally
            {
                Object.DestroyImmediate(place);
            }
        }

        [Test]
        public void RoomsOnOtherDecksDontKeepEachOtherApart()
        {
            int a = Add(0, 0), b = Add(30, 0), upstairs = Add(14, 0, deck: 1);
            Connect(a, b);

            RoomCompactor.Compact(_graph, _layout, _links);

            Assert.AreEqual(RoomCompactor.ShortestHallway, Gap(BoundsOf(a), BoundsOf(b)));
            Assert.AreEqual(new Vector2Int(14, 0), BoundsOf(upstairs).position, "a room with no hallway moved");
        }
    }
}
