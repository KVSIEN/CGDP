using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using CGD.Map;

namespace CGD.Tests
{
    // The breadth-first search over a map: distances, the limit on how far it looks, and the
    // order rooms come out in (seeded generation reads it, so it must not move).
    public class MapGraphSearchTests
    {
        private MapGraph _graph;

        [SetUp]
        public void NewGraph() => _graph = new MapGraph();

        private int Add() => _graph.AddNode(MapNodeType.Combat, Vector2.zero).Id;

        [Test]
        public void ADistanceCountsConnectionsFromTheStart()
        {
            int a = Add(), b = Add(), c = Add();
            _graph.Connect(a, b);
            _graph.Connect(b, c);

            Dictionary<int, int> reached = MapGraphSearch.Distances(_graph, a, includeShortcuts: true);

            Assert.AreEqual(0, reached[a]);
            Assert.AreEqual(1, reached[b]);
            Assert.AreEqual(2, reached[c]);
        }

        [Test]
        public void ALimitLeavesOutRoomsFurtherThanItAndKeepsTheRest()
        {
            int a = Add(), b = Add(), c = Add(), d = Add();
            _graph.Connect(a, b);
            _graph.Connect(b, c);
            _graph.Connect(c, d);

            Dictionary<int, int> reached = MapGraphSearch.Distances(_graph, a, includeShortcuts: true, maxSteps: 2);

            CollectionAssert.AreEquivalent(new[] { a, b, c }, reached.Keys);
            Assert.AreEqual(2, reached[c]);
        }

        [Test]
        public void ShortcutsAndAnIgnoredConnectionAreNotFollowedWhenAskedNotTo()
        {
            int a = Add(), b = Add(), c = Add();
            _graph.Connect(a, b);
            _graph.Connect(b, c);
            _graph.Connect(a, c, ConnectionType.Shortcut);

            Assert.AreEqual(1, MapGraphSearch.Distances(_graph, a, includeShortcuts: true)[c]);
            Assert.AreEqual(2, MapGraphSearch.Distances(_graph, a, includeShortcuts: false)[c]);
            Assert.IsFalse(MapGraphSearch.Distances(_graph, a, includeShortcuts: false, ignored: _graph.GetConnection(b, c)).ContainsKey(c));
        }

        [Test]
        public void RoomsComeOutInTheOrderTheConnectionsListThem()
        {
            int a = Add(), b = Add(), c = Add(), d = Add();
            _graph.Connect(a, c);
            _graph.Connect(a, b);
            _graph.Connect(c, d);

            CollectionAssert.AreEqual(new[] { a, c, b, d }, MapGraphSearch.Distances(_graph, a, includeShortcuts: true).Keys);
        }

        [Test]
        public void GapsLeftByRemovedRoomsAndAnUnknownStartAreHandled()
        {
            int a = Add(), b = Add(), c = Add();
            _graph.Connect(a, c);
            _graph.RemoveNode(b);

            Assert.AreEqual(1, MapGraphSearch.Distances(_graph, a, includeShortcuts: true)[c]);
            Assert.IsEmpty(MapGraphSearch.Distances(_graph, 99, includeShortcuts: true));
        }
    }
}
