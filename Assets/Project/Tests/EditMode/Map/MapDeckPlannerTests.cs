using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using CGD.Core;
using CGD.Map;

namespace CGD.Tests
{
    // Maps over several decks: the main path changes deck now and then, branches may lead a deck
    // up or down, linked rooms are never two decks apart and a direct door never joins two decks
    // (one picked to change deck becomes a stairwell).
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
        public void TheRouteChangesDeckAsOftenAsAskedAndNeverAtItsEnds()
        {
            var settings = new MapDeckSettings(2, 2, new IntRange(3, 3), 0f);
            for (int seed = 0; seed < Seeds; seed++)
            {
                (MapGraph graph, List<int> path) = Map(10);
                Assert.That(new MapDeckPlanner(settings, new RandomStream(Seed.From(seed))).Plan(graph, path), Is.True);

                string at = $"seed {seed}";
                int changes = 0;
                for (int i = 1; i < path.Count; i++)
                    if (DeckOf(graph, path[i]) != DeckOf(graph, path[i - 1])) changes++;
                Assert.That(changes, Is.EqualTo(3), at);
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
            var settings = new MapDeckSettings(1, 0, new IntRange(4, 4), 0f);
            (MapGraph graph, List<int> path) = Map(12);
            new MapDeckPlanner(settings, new RandomStream(Seed.From(1))).Plan(graph, path);

            foreach (int id in path) Assert.That(DeckOf(graph, id), Is.InRange(0, 1));
        }

        [Test]
        public void EveryBranchLeadsToAnotherDeckWhenAlwaysAsked()
        {
            var settings = new MapDeckSettings(1, 1, new IntRange(0, 0), 1f);
            (MapGraph graph, List<int> path) = Map(9, branches: true);
            new MapDeckPlanner(settings, new RandomStream(Seed.From(5))).Plan(graph, path);

            foreach (int id in path) Assert.That(DeckOf(graph, id), Is.Zero, "the route keeps to deck 0");
            var neighbours = new List<int>();
            foreach (MapNode node in graph.Nodes)
            {
                if (path.Contains(node.Id)) continue;
                graph.GetNeighbors(node.Id, neighbours);
                if (neighbours.Exists(path.Contains))
                    Assert.That(Mathf.Abs(node.Deck), Is.EqualTo(1), $"{node.Id}: a branch's first room is a deck away");
                else
                    Assert.That(node.Deck, Is.EqualTo(DeckOf(graph, neighbours[0])), $"{node.Id}: the rest of the branch keeps its deck");
            }
            AssertLinksHold(graph, "branches");
        }

        [Test]
        public void ADirectDoorNeverChangesDeck()
        {
            var settings = new MapDeckSettings(2, 2, new IntRange(6, 6), 1f);
            for (int seed = 0; seed < Seeds; seed++)
            {
                (MapGraph graph, List<int> path) = Map(10, branches: true);
                foreach (MapConnection link in graph.Connections) link.Direct = (link.A + link.B) % 3 == 0;
                Assert.That(new MapDeckPlanner(settings, new RandomStream(Seed.From(seed))).Plan(graph, path), Is.True);
                AssertLinksHold(graph, $"seed {seed}");
            }
        }

        // Layouts join every neighbour through a direct door; the route still climbs, each change
        // of deck turning its door into a stairwell, and every other door stays a door.
        [Test]
        public void ARouteOfDirectDoorsChangesDeckThroughStairwells()
        {
            var settings = new MapDeckSettings(1, 1, new IntRange(2, 2), 0.5f);
            for (int seed = 0; seed < Seeds; seed++)
            {
                (MapGraph graph, List<int> path) = Map(10, branches: true);
                foreach (MapConnection link in graph.Connections) link.Direct = true;
                Assert.That(new MapDeckPlanner(settings, new RandomStream(Seed.From(seed))).Plan(graph, path), Is.True);

                string at = $"seed {seed}";
                int changes = 0;
                for (int i = 1; i < path.Count; i++)
                    if (DeckOf(graph, path[i]) != DeckOf(graph, path[i - 1])) changes++;
                Assert.That(changes, Is.EqualTo(2), at);
                foreach (MapConnection link in graph.Connections)
                    Assert.That(link.Direct, Is.EqualTo(!graph.ChangesDeck(link)), $"{at}: {link.A}-{link.B}");
                AssertLinksHold(graph, at);
            }
        }

        [Test]
        public void ALoopOffTheRouteIsBroughtWithinADeck()
        {
            var settings = new MapDeckSettings(2, 2, new IntRange(0, 0), 1f);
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

        [Test]
        public void ADirectDoorAcrossARouteChangeKeepsTheMapOnOneDeck()
        {
            // The one change falls between path rooms 1 and 3 whichever link it takes, and a direct
            // door between them can't be moved: both are on the route.
            var settings = new MapDeckSettings(1, 0, new IntRange(1, 1), 0f);
            (MapGraph graph, List<int> path) = Map(5);
            graph.Connect(path[1], path[3]);
            graph.GetConnection(path[1], path[3]).Direct = true;

            Assert.That(new MapDeckPlanner(settings, new RandomStream(Seed.From(1))).Plan(graph, path), Is.False);
            foreach (MapNode node in graph.Nodes) Assert.That(node.Deck, Is.Zero);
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

        [Test]
        public void BalancedMapsSpreadOverThreeDecks()
        {
            const string path = "Assets/Project/Data/Map/BalancedMapGenerationSettings.asset";
            var settings = AssetDatabase.LoadAssetAtPath<MapGenerationSettings>(path);
            Assert.IsNotNull(settings, $"Missing {path}");
            var generator = new MapGenerator(settings);

            int spread = 0;
            for (int seed = 0; seed < Seeds; seed++)
            {
                MapGraph graph = generator.Generate(Seed.From(seed)).Graph;
                var decks = new HashSet<int>();
                foreach (MapNode node in graph.Nodes)
                {
                    Assert.That(node.Deck, Is.InRange(-1, 1), $"seed {seed}");
                    decks.Add(node.Deck);
                }
                if (decks.Count > 1) spread++;
                AssertLinksHold(graph, $"seed {seed}");
            }
            Assert.Greater(spread, Seeds / 4, "a good share of Balanced maps take more than one deck");
        }
    }
}
