using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using CGD.Core;
using CGD.Level;
using CGD.Map;

namespace CGD.Tests
{
    // Windows between rooms that stand one solid tile apart (RoomWindowPlanner): where they are
    // cut, what they keep clear, and that the camera sees through them (RoomPortals) and the walls
    // leave them open (LevelWallPlan).
    public class RoomWindowTests
    {
        private const int Size = 5;
        private MapGraph _graph;
        private LevelLayout _layout;

        [SetUp]
        public void Build()
        {
            _graph = new MapGraph();
            _layout = new LevelLayout(1f);
        }

        private LevelRoom Add(int x, float wallHeight = 4f)
        {
            MapNode node = _graph.AddNode(MapNodeType.Combat, new Vector2(x, 0));
            var footprint = RoomFootprint.Rectangle(new RectInt(x, 0, Size, Size));
            var room = new LevelRoom(node, footprint, null, wallHeight);
            room.AttachStructure(new RoomStructurePlanner().Prepare(footprint, wallHeight, System.Array.Empty<Vector2Int>()));
            _layout.AddRoom(room);
            return room;
        }

        private List<RoomWindow> Plan(int seed = 1) => RoomWindowPlanner.Plan(_layout, 1f, new RandomStream(new Seed((ulong)seed)));

        [Test]
        public void TwoRoomsOneTileApartGetAWindowThroughThatTile()
        {
            LevelRoom a = Add(0), b = Add(Size + 1);
            for (int seed = 0; seed < 20; seed++)
            {
                List<RoomWindow> windows = Plan(seed);

                Assert.That(windows.Count, Is.EqualTo(1), $"seed {seed}");
                RoomWindow window = windows[0];
                Assert.That(window.Slot.x, Is.EqualTo(Size), $"seed {seed}");
                Assert.That(window.Across, Is.EqualTo(Vector2Int.right));
                Assert.That(window.A, Is.SameAs(a));
                Assert.That(a.Footprint.Contains(window.TileA) && b.Footprint.Contains(window.TileB), Is.True);
                Assert.That(a.Structure.Has(window.TileA, RoomTileTags.Access) && b.Structure.Has(window.TileB, RoomTileTags.Access), Is.True);
            }
        }

        [Test]
        public void NoWindowOpensBesideADoorway()
        {
            Add(0);
            Add(Size + 1);
            var connection = new MapConnection(0, 1, ConnectionType.Normal);
            _layout.AddCorridor(connection, new[] { new Vector2Int(Size, 2) });

            for (int seed = 0; seed < 20; seed++)
                foreach (RoomWindow window in Plan(seed))
                    Assert.That(Mathf.Abs(window.Slot.y - 2), Is.GreaterThan(1), $"seed {seed}: a window at row {window.Slot.y}");
        }

        [Test]
        public void RoomsFurtherApartOrTooLowGetNone()
        {
            Add(0);
            Add(Size + 2);
            Assert.That(Plan(), Is.Empty, "two tiles apart");

            Build();
            Add(0, wallHeight: 2.5f);
            Add(Size + 1);
            Assert.That(Plan(), Is.Empty, "a ceiling too low for the lintel");
        }

        [Test]
        public void TheCameraSeesThroughAWindowIntoTheNextRoom()
        {
            LevelRoom a = Add(0), b = Add(Size + 1);
            _layout.Windows.AddRange(Plan());

            var visible = new HashSet<int>();
            Assert.That(new RoomPortals(_layout).TryVisible(new Vector3(2.5f, 1f, 2.5f), _ => true, 4, visible), Is.True);
            Assert.That(visible, Is.EquivalentTo(new[] { a.Node.Id, b.Node.Id }));

            Assert.That(new RoomPortals(_layout).TryVisible(new Vector3(2.5f, 1f, 2.5f), _ => false, 4, visible), Is.True);
            Assert.That(visible, Is.EquivalentTo(new[] { a.Node.Id }), "nothing in view");
        }

        [Test]
        public void TheRoomsWallsLeaveTheWindowOpen()
        {
            Add(0);
            Add(Size + 1);
            _layout.Windows.AddRange(Plan());
            RoomWindow window = _layout.Windows[0];
            var settings = ScriptableObject.CreateInstance<LevelBuildSettings>();

            LevelWallPlan plan = LevelWallPlan.Create(_layout, settings);
            // Each room's wall facing the other runs along x = Size and x = Size + 1, broken at the window's row.
            foreach (LevelWallPlan.Segment segment in plan.Segments)
            {
                if (segment.From.x != segment.To.x) continue;
                float x = segment.From.x;
                if (!Mathf.Approximately(x, Size) && !Mathf.Approximately(x, Size + 1)) continue;
                float low = Mathf.Min(segment.From.y, segment.To.y), high = Mathf.Max(segment.From.y, segment.To.y);
                Assert.That(window.Slot.y + 0.5f > low && window.Slot.y + 0.5f < high, Is.False, $"a wall across the window at x {x}");
            }
            Object.DestroyImmediate(settings);
        }
    }
}
