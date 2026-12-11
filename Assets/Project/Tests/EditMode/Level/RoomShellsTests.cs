using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using CGD.Level;
using CGD.Map;

namespace CGD.Tests
{
    // When rooms' shells may be hidden (RoomShells.CanHide): only while the camera stands under a
    // ceiling or a dome, and so does every room it sees into, so nothing shows over a wall.
    public class RoomShellsTests
    {
        // Rooms A and B of 5 × 5 tiles along x, a two-tile corridor between them at z = 2.
        private LevelLayout _layout;
        private LevelRoom _a, _b;
        private RoomShells _shells;

        private static readonly Vector3 InA = new(2.5f, 1f, 2.5f);
        private static readonly Vector3 InCorridor = new(5.5f, 1f, 2.5f);

        [SetUp]
        public void Build()
        {
            var graph = new MapGraph();
            _layout = new LevelLayout(1f);
            _a = Add(graph, 0);
            _b = Add(graph, 7);
            var connection = new MapConnection(_a.Node.Id, _b.Node.Id, ConnectionType.Normal);
            _layout.AddCorridor(connection, new[] { new Vector2Int(5, 2), new Vector2Int(6, 2) });
            _shells = new RoomShells();
        }

        private LevelRoom Add(MapGraph graph, int x)
        {
            MapNode node = graph.AddNode(MapNodeType.Combat, new Vector2(x, 0));
            var room = new LevelRoom(node, RoomFootprint.Rectangle(new RectInt(x, 0, 5, 5)), null, 4f);
            _layout.AddRoom(room);
            return room;
        }

        private bool CanHide(Vector3 camera, params LevelRoom[] seen)
        {
            var visible = new HashSet<int>();
            foreach (LevelRoom room in seen) visible.Add(room.Node.Id);
            return _shells.CanHide(_layout, camera, visible);
        }

        [Test]
        public void UnderCeilingsEverywhereShellsMayBeHidden()
        {
            _shells.CloseOver(_a);
            _shells.CloseOver(_b);

            Assert.That(CanHide(InA, _a, _b), Is.True);
        }

        [Test]
        public void AnOpenRoomInViewKeepsEveryShell()
        {
            _shells.CloseOver(_a);

            Assert.That(CanHide(InA, _a), Is.True, "B is out of view");
            Assert.That(CanHide(InA, _a, _b), Is.False, "over B's walls the walls of rooms beyond could show");
        }

        [Test]
        public void ACameraInAnOpenRoomKeepsEveryShell()
        {
            _shells.CloseOver(_b);

            Assert.That(CanHide(InA, _a), Is.False);
        }

        [Test]
        public void InACorridorItIsTheCorridorsCeilingThatCounts()
        {
            _shells.CloseOver(_a);
            _shells.CloseOver(_b);
            Assert.That(CanHide(InCorridor, _a, _b), Is.False, "no ceiling over the corridor");

            _shells.CloseOverCorridor(LevelLayout.StartDeck, new Vector2Int(5, 2));
            Assert.That(CanHide(InCorridor, _a, _b), Is.True);
        }

        [Test]
        public void SharedPiecesAreNeverPartOfAShell()
        {
            var go = new GameObject("Shared", typeof(MeshRenderer));
            try
            {
                _shells.Add(ChunkKey.NoRoom, go.GetComponent<MeshRenderer>());
                _shells.Add(_a.Node.Id, go.GetComponent<MeshRenderer>());

                Assert.That(_shells.Renderers.Keys, Is.EquivalentTo(new[] { _a.Node.Id }));
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }
    }
}
