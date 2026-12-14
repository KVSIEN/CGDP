using NUnit.Framework;
using UnityEngine;
using CGD.Level;
using CGD.Map;

namespace CGD.Tests
{
    // Two rooms a direct door joins stand wall to wall (DirectLink.SharesWall): the wall plan
    // walls them off from each other but for their doorway, each room's side of that wall a Shared
    // half as tall as the taller room, and props treat it like an inner wall.
    public class SharedWallTests
    {
        private const int Size = 5, DoorRow = 2;

        private LevelLayout _layout;
        private LevelRoom _west, _east;
        private LevelBuildSettings _settings;

        [SetUp]
        public void Build()
        {
            var graph = new MapGraph();
            MapNode a = graph.AddNode(MapNodeType.Combat, Vector2.zero);
            MapNode b = graph.AddNode(MapNodeType.Combat, Vector2.right);
            graph.Connect(a.Id, b.Id);
            MapConnection connection = graph.Connections[0];

            _layout = new LevelLayout(1f);
            _west = new LevelRoom(a, RoomFootprint.Rectangle(new RectInt(0, 0, Size, Size)), null, 4f);
            _east = new LevelRoom(b, RoomFootprint.Rectangle(new RectInt(Size, 0, Size, Size)), null, 6f);
            _layout.AddRoom(_west);
            _layout.AddRoom(_east);

            var westTile = new Vector2Int(Size - 1, DoorRow);
            var eastTile = new Vector2Int(Size, DoorRow);
            _layout.Doorways.Add(new LevelDoorway(_west, connection, westTile, eastTile, hasGate: true, opensIntoRoom: true));
            _layout.Doorways.Add(new LevelDoorway(_east, connection, eastTile, westTile, hasGate: false, opensIntoRoom: true));
            _settings = ScriptableObject.CreateInstance<LevelBuildSettings>();
        }

        [TearDown]
        public void Clean() => Object.DestroyImmediate(_settings);

        [Test]
        public void EachRoomHasAHalfOfTheWallBetweenThemButForTheDoorway()
        {
            LevelWallPlan plan = LevelWallPlan.Create(_layout, _settings);

            float westCovered = 0f, eastCovered = 0f;
            foreach (LevelWallPlan.Segment segment in plan.Segments)
            {
                bool onTheLine = Mathf.Approximately(segment.From.x, Size) && Mathf.Approximately(segment.To.x, Size);
                Assert.That(segment.Shared, Is.EqualTo(onTheLine), $"a wall from {segment.From} to {segment.To}");
                if (!onTheLine) continue;

                float low = Mathf.Min(segment.From.y, segment.To.y), high = Mathf.Max(segment.From.y, segment.To.y);
                Assert.That(DoorRow + 0.5f > low && DoorRow + 0.5f < high, Is.False, "a wall across the doorway");
                Assert.That(segment.Height, Is.EqualTo(6f), "as tall as the taller room");
                if (segment.Room == _west) westCovered += high - low;
                else eastCovered += high - low;
            }
            Assert.That(westCovered, Is.EqualTo(Size - 1), "the west room's half, all but the doorway");
            Assert.That(eastCovered, Is.EqualTo(Size - 1), "the east room's half, all but the doorway");
        }

        [Test]
        public void AWallWithNoRoomBehindItIsNotShared()
        {
            LevelWallPlan plan = LevelWallPlan.Create(_layout, _settings);

            int outer = 0;
            foreach (LevelWallPlan.Segment segment in plan.Segments)
                if (!segment.Shared) outer++;
            // Each room's other three sides, unbroken.
            Assert.That(outer, Is.EqualTo(6));
        }

        [Test]
        public void APropAgainstTheSharedWallStandsOffItsFace()
        {
            RoomStructure structure = new RoomStructurePlanner().Prepare(_west.Footprint, 4f, new[] { new Vector2Int(Size - 1, DoorRow) });
            var tile = new Vector2Int(Size - 1, 0);
            Assert.That(PropWallClearance.WallInset(structure, tile, Vector2Int.right), Is.EqualTo(0f), "before the layout marks it");

            structure.MarkSharedWall(tile, Vector2Int.right);
            Assert.That(structure.IsSharedWall(tile, Vector2Int.right), Is.True);
            Assert.That(PropWallClearance.WallInset(structure, tile, Vector2Int.right), Is.EqualTo(PropWallClearance.PartitionHalfThickness));
            Assert.That(PropWallClearance.WallInset(structure, tile, Vector2Int.down), Is.EqualTo(0f), "its own outer wall");
        }
    }
}
