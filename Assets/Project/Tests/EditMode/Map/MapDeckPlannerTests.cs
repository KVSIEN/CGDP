using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using CGD.Core;
using CGD.Map;

namespace CGD.Tests
{
    // Maps over several decks: each link the map is grown along may change deck, as the
    // RoomGenerator scene's doorways may, but never out of Start or into the route's last room;
    // linked rooms are never two decks apart and a direct door never joins two decks (one picked
    // to change deck becomes a stairwell).
    public class MapDeckPlannerTests
    {
        private const int Seeds = 40;

        // A main path of `length` rooms, Start first and the Boss last, with `branches` rooms
        // hanging two deep off every other path room.
        private static (MapGraph graph, List<int> path) Map(int length, bool branches = false)
        {
            var graph = new MapGraph();
            var path = new List<int>();
            for (int i = 0; i < length; i++)
            {
                MapNodeType type = i == 0 ? MapNodeType.Start : i == length - 1 ? MapNodeType.Boss : MapNodeType.Combat;
                path.Add(graph.AddNode(type, new Vector2(i, 0f)).Id);
                if (i > 0) graph.Connect(path[i - 1], path[i]);
            }
            if (!branches) return (graph, path);

            for (int i = 1; i < length - 1; i += 2)
            {
                int first = graph.AddNode(MapNodeType.Combat, new Vector2(i, 1f)).Id;
                int second = graph.AddNode(MapNodeType.Combat, new Vector2(i, 2f)).Id;
                graph.Connect(path[i], first);
                graph.Connect(first, second);
            }
            return (graph, path);
        }

        private static int DeckOf(MapGraph graph, int id) => graph.TryGetNode(id, out MapNode node) ? node.Deck : int.MinValue;

        private static int Changes(MapGraph graph, List<int> path)
        {
            int changes = 0;
            for (int i = 1; i < path.Count; i++)
                if (DeckOf(graph, path[i]) != DeckOf(graph, path[i - 1])) changes++;
            return changes;
        }

        private static void AssertLinksHold(MapGraph graph, string at)
        {
            foreach (MapConnection link in graph.Connections)
            {
                int gap = Mathf.Abs(DeckOf(graph, link.A) - DeckOf(graph, link.B));
                if (link.Direct) Assert.That(gap, Is.Zero, $"{at}: a direct door joins {link.A} and {link.B} across decks");
                else Assert.That(gap, Is.LessThanOrEqualTo(1), $"{at}: {link.A} and {link.B} are two decks apart");
            }
        }

        [Test]
        public void OneDeckLeavesEveryRoomOnDeckZeroAndDrawsNothing()
        {
            (MapGraph graph, List<int> path) = Map(8, branches: true);
            var random = new RandomStream(Seed.From(3));

            Assert.That(new MapDeckPlanner(new MapDeckSettings(), random).Plan(graph, path), Is.True);

            foreach (MapNode node in graph.Nodes) Assert.That(node.Deck, Is.Zero);
            Assert.That(random.NextULong(), Is.EqualTo(new RandomStream(Seed.From(3)).NextULong()), "no number drawn");
        }

        [Test]
        public void NoLinkChangesDeckAtNoChance()
        {
            (MapGraph graph, List<int> path) = Map(10, branches: true);
            Assert.That(new MapDeckPlanner(new MapDeckSettings(2, 2, 0f), new RandomStream(Seed.From(4))).Plan(graph, path), Is.True);

            foreach (MapNode node in graph.Nodes) Assert.That(node.Deck, Is.Zero);
        }

        [Test]
        public void TheRouteChangesDeckAtEveryLinkWhenAlwaysAskedButNeverAtItsEnds()
        {
            var settings = new MapDeckSettings(2, 2, 1f);
            for (int seed = 0; seed < Seeds; seed++)
            {
                (MapGraph graph, List<int> path) = Map(10);
                Assert.That(new MapDeckPlanner(settings, new RandomStream(Seed.From(seed))).Plan(graph, path), Is.True);

                string at = $"seed {seed}";
                Assert.That(Changes(graph, path), Is.EqualTo(path.Count - 3), at);
                Assert.That(DeckOf(graph, path[0]), Is.Zero, $"{at}: Start on deck 0");
                Assert.That(DeckOf(graph, path[1]), Is.Zero, $"{at}: no stairwell straight out of Start");
                Assert.That(DeckOf(graph, path[^1]), Is.EqualTo(DeckOf(graph, path[^2])), $"{at}: none into the last room");
                foreach (int id in path) Assert.That(DeckOf(graph, id), Is.InRange(-2, 2), $"{at}: within the decks allowed");
                AssertLinksHold(graph, at);
            }
        }

        [Test]
        public void TheRouteStaysWithinOneDeckAbove()
        {
            var settings = new MapDeckSettings(1, 0, 1f);
            (MapGraph graph, List<int> path) = Map(12);
            new MapDeckPlanner(settings, new RandomStream(Seed.From(1))).Plan(graph, path);

            foreach (int id in path) Assert.That(DeckOf(graph, id), Is.InRange(0, 1));
        }

        // As the RoomGenerator scene's neighbours, each up or down its doorway's stairs.
        [Test]
        public void EveryRoomOffTheRouteIsADeckFromTheRoomItIsReachedFromWhenAlwaysAsked()
        {
            var settings = new MapDeckSettings(2, 2, 1f);
            var neighbours = new List<int>();
            for (int seed = 0; seed < Seeds; seed++)
            {
                (MapGraph graph, List<int> path) = Map(9, branches: true);
                Assert.That(new MapDeckPlanner(settings, new RandomStream(Seed.From(seed))).Plan(graph, path), Is.True);

                foreach (MapNode node in graph.Nodes)
                {
                    if (path.Contains(node.Id)) continue;
                    graph.GetNeighbors(node.Id, neighbours);
                    // Branch rooms are added after the path, the first before the second, so the lower id is the way in.
                    int from = Mathf.Min(neighbours.ToArray());
                    Assert.That(Mathf.Abs(node.Deck - DeckOf(graph, from)), Is.EqualTo(1), $"seed {seed}: {node.Id} from {from}");
                }
                AssertLinksHold(graph, $"seed {seed}");
            }
        }

        [Test]
        public void ADirectDoorNeverChangesDeck()
        {
            var settings = new MapDeckSettings(2, 2, 1f);
            for (int seed = 0; seed < Seeds; seed++)
            {
                (MapGraph graph, List<int> path) = Map(10, branches: true);
                foreach (MapConnection link in graph.Connections) link.Direct = (link.A + link.B) % 3 == 0;
                Assert.That(new MapDeckPlanner(settings, new RandomStream(Seed.From(seed))).Plan(graph, path), Is.True);
                AssertLinksHold(graph, $"seed {seed}");
            }
        }

        // Layouts join every neighbour through a direct door; the map still climbs, each change
        // of deck turning its door into a stairwell, and every other door stays a door.
        [Test]
        public void DirectDoorsChangeDeckThroughStairwells()
        {
            var settings = new MapDeckSettings(1, 1, 0.5f);
            int climbed = 0;
            for (int seed = 0; seed < Seeds; seed++)
            {
                (MapGraph graph, List<int> path) = Map(10, branches: true);
                foreach (MapConnection link in graph.Connections) link.Direct = true;
                Assert.That(new MapDeckPlanner(settings, new RandomStream(Seed.From(seed))).Plan(graph, path), Is.True);

                string at = $"seed {seed}";
                if (Changes(graph, path) > 0) climbed++;
                foreach (MapConnection link in graph.Connections)
                    Assert.That(link.Direct, Is.EqualTo(!graph.ChangesDeck(link)), $"{at}: {link.A}-{link.B}");
                AssertLinksHold(graph, at);
            }
            Assert.That(climbed, Is.GreaterThan(Seeds / 2), "most routes change deck");
        }

        [Test]
        public void ALoopOffTheRouteIsBroughtWithinADeck()
        {
            var settings = new MapDeckSettings(2, 2, 1f);
            for (int seed = 0; seed < Seeds; seed++)
            {
                (MapGraph graph, List<int> path) = Map(9, branches: true);
                // Join the ends of two branches, which may have stepped opposite ways.
                var ends = new List<int>();
                foreach (MapNode node in graph.Nodes)
                    if (graph.Degree(node.Id) == 1 && !path.Contains(node.Id)) ends.Add(node.Id);
                graph.Connect(ends[0], ends[1]);

                Assert.That(new MapDeckPlanner(settings, new RandomStream(Seed.From(seed))).Plan(graph, path), Is.True);
                AssertLinksHold(graph, $"seed {seed}");
            }
        }

        // A direct door whose rooms end up a deck apart is a stairwell, even one the plan didn't pick.
        [Test]
        public void ADirectDoorAcrossARouteChangeBecomesAStairwell()
        {
            // The one link that may change deck, path 1 → 2, always does on the first plan.
            var settings = new MapDeckSettings(1, 0, 1f);
            (MapGraph graph, List<int> path) = Map(4);
            graph.Connect(path[1], path[3]);
            MapConnection shortcut = graph.GetConnection(path[1], path[3]);
            shortcut.Direct = true;

            Assert.That(new MapDeckPlanner(settings, new RandomStream(Seed.From(1))).Plan(graph, path), Is.True);
            Assert.That(DeckOf(graph, path[3]), Is.EqualTo(1));
            Assert.That(shortcut.Direct, Is.False);
            AssertLinksHold(graph, "shortcut");
        }

        // A shortcut between route rooms can't be mended by moving a room: the route is drawn again,
        // with fewer changes each time, until the shortcut spans a deck at most.
        [Test]
        public void AShortcutAcrossTheRouteIsKeptWithinADeck()
        {
            var settings = new MapDeckSettings(2, 2, 1f);
            int climbed = 0;
            for (int seed = 0; seed < Seeds; seed++)
            {
                (MapGraph graph, List<int> path) = Map(8);
                graph.Connect(path[1], path[6]);

                bool planned = new MapDeckPlanner(settings, new RandomStream(Seed.From(seed))).Plan(graph, path);
                if (!planned)
                {
                    foreach (MapNode node in graph.Nodes) Assert.That(node.Deck, Is.Zero, $"seed {seed}: left on one deck");
                    continue;
                }
                if (Changes(graph, path) > 0) climbed++;
                AssertLinksHold(graph, $"seed {seed}");
            }
            Assert.That(climbed, Is.GreaterThan(Seeds / 2), "most such maps still climb");
        }

        [Test]
        public void ALinkBetweenDecksIsAStairwell()
        {
            (MapGraph graph, List<int> path) = Map(3);
            graph.TryGetNode(path[2], out MapNode last);
            last.Deck = 1;

            Assert.That(graph.ChangesDeck(graph.GetConnection(path[1], path[2])), Is.True);
            Assert.That(graph.ChangesDeck(graph.GetConnection(path[0], path[1])), Is.False);
        }

        // As vertical as the RoomGenerator scene, whose doorways mostly lead up or down a deck.
        [Test]
        public void BalancedMapsSpreadOverSeveralDecks()
        {
            const string path = "Assets/Project/Data/Map/BalancedMapGenerationSettings.asset";
            var settings = AssetDatabase.LoadAssetAtPath<MapGenerationSettings>(path);
            Assert.IsNotNull(settings, $"Missing {path}");
            var generator = new MapGenerator(settings);

            int spread = 0, links = 0, changing = 0;
            for (int seed = 0; seed < Seeds; seed++)
            {
                MapGraph graph = generator.Generate(Seed.From(seed)).Graph;
                var decks = new HashSet<int>();
                foreach (MapNode node in graph.Nodes)
                {
                    Assert.That(node.Deck, Is.InRange(-2, 2), $"seed {seed}");
                    decks.Add(node.Deck);
                }
                foreach (MapConnection link in graph.Connections)
                {
                    links++;
                    if (graph.ChangesDeck(link)) changing++;
                }
                if (decks.Count > 2) spread++;
                AssertLinksHold(graph, $"seed {seed}");
            }
            Assert.Greater(spread, Seeds * 3 / 4, "most Balanced maps take three decks or more");
            Assert.Greater(changing, links * 2 / 5, "a good share of links change deck");
        }
    }
}
