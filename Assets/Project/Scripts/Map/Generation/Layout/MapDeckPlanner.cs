using System.Collections.Generic;
using CGD.Core;
using UnityEngine;

namespace CGD.Map
{
    // Puts every room of a map on a deck (MapDeckSettings). The main path walks from Start on deck
    // 0 and changes deck at a few of its links, each a deck up or down within the settings'
    // bounds; every other room takes the deck of the room it branches from, except that a branch
    // may step a deck away at its first room, so the optional rooms behind it lie up or down a
    // stairwell. A link picked to change deck that was a direct door becomes a stairwell instead
    // (its Direct is cleared once the plan holds): layouts that join every neighbour through a
    // direct door still climb. Loops and shortcuts can still join rooms two decks apart, or join
    // rooms through a direct door across decks: those rooms off the main path are moved toward
    // their neighbour until every link holds. A map that can't be made to hold (a loop between
    // main-path rooms two decks apart) is left on one deck, its links as they were, and Plan says so.
    //
    // Draws nothing when the settings allow one deck only, so such maps come out as before.
    public sealed class MapDeckPlanner
    {
        // Moves tried before giving up on a map.
        private const int MaxRepairs = 256;

        private readonly MapDeckSettings _settings;
        private readonly RandomStream _random;

        public MapDeckPlanner(MapDeckSettings settings, RandomStream random)
        {
            _settings = settings;
            _random   = random;
        }

        // Sets every node's Deck. `mainPath`: the node ids from Start to the end of the main path, in order.
        // False when the map had to stay on one deck.
        public bool Plan(MapGraph graph, IReadOnlyList<int> mainPath)
        {
            foreach (MapNode node in graph.Nodes) node.Deck = MapNode.StartDeck;
            if (_settings == null || !_settings.HasDecks || mainPath.Count == 0) return true;

            var deck = new Dictionary<int, int>();
            var onPath = new HashSet<int>(mainPath);
            var stairwells = new HashSet<MapConnection>();
            PlanRoute(graph, mainPath, deck, stairwells);
            PlanBranches(graph, mainPath, onPath, deck, stairwells);
            if (!Repair(graph, onPath, deck, stairwells)) return false;

            foreach (MapNode node in graph.Nodes)
                node.Deck = deck.TryGetValue(node.Id, out int d) ? d : MapNode.StartDeck;
            // A door picked to change deck is a stairwell now, where its rooms did end up a deck apart.
            foreach (MapConnection link in stairwells)
                if (graph.ChangesDeck(link)) link.Direct = false;
            return true;
        }

        private void PlanRoute(MapGraph graph, IReadOnlyList<int> path, Dictionary<int, int> deck, HashSet<MapConnection> stairwells)
        {
            // Links path[i] → path[i + 1] that may change deck: not out of Start, not into the
            // path's last room (the Boss or the Exit). A direct door picked becomes a stairwell.
            var candidates = new List<int>();
            for (int i = 1; i < path.Count - 2; i++)
            {
                MapConnection link = graph.GetConnection(path[i], path[i + 1]);
                if (link != null) candidates.Add(i);
            }

            int wanted = Mathf.Min(_settings.RouteChanges.Evaluate(_random), candidates.Count);
            var changes = new HashSet<int>();
            for (int n = 0; n < wanted; n++)
            {
                int pick = _random.Range(0, candidates.Count);
                changes.Add(candidates[pick]);
                candidates.RemoveAt(pick);
            }

            int current = MapNode.StartDeck;
            for (int i = 0; i < path.Count; i++)
            {
                deck[path[i]] = current;
                if (!changes.Contains(i)) continue;
                current = Step(current);
                stairwells.Add(graph.GetConnection(path[i], path[i + 1]));
            }
        }

        // Every room off the main path, outward from it in path order: the deck of the room it is
        // reached from, or for a branch's first room, by chance a deck away.
        private void PlanBranches(MapGraph graph, IReadOnlyList<int> path, HashSet<int> onPath, Dictionary<int, int> deck,
                                  HashSet<MapConnection> stairwells)
        {
            var open = new Queue<int>(path);
            var neighbours = new List<int>();
            while (open.Count > 0)
            {
                int from = open.Dequeue();
                graph.GetNeighbors(from, neighbours);
                foreach (int next in neighbours)
                {
                    if (deck.ContainsKey(next)) continue;

                    int d = deck[from];
                    MapConnection link = graph.GetConnection(from, next);
                    if (onPath.Contains(from) && link != null && _random.Chance(_settings.BranchChance))
                    {
                        d = Step(d);
                        stairwells.Add(link);
                    }
                    deck[next] = d;
                    open.Enqueue(next);
                }
            }
        }

        // A deck up or down from `deck`, whichever the bounds leave; either at random when both do.
        private int Step(int deck)
        {
            bool canUp = deck < _settings.HighestDeck, canDown = deck > _settings.LowestDeck;
            if (canUp && canDown) return _random.Chance(0.5f) ? deck + 1 : deck - 1;
            if (canUp) return deck + 1;
            return canDown ? deck - 1 : deck;
        }

        private static bool Repair(MapGraph graph, HashSet<int> onPath, Dictionary<int, int> deck, HashSet<MapConnection> stairwells)
        {
            for (int repair = 0; repair < MaxRepairs; repair++)
            {
                MapConnection broken = FirstBroken(graph, deck, stairwells);
                if (broken == null) return true;

                // The room to move: the one off the main path, or when both are, the one with the
                // higher id (rooms are numbered as they were grown, so the one further out).
                bool aOff = !onPath.Contains(broken.A), bOff = !onPath.Contains(broken.B);
                if (!aOff && !bOff) return false;
                int move = aOff && bOff ? Mathf.Max(broken.A, broken.B) : bOff ? broken.B : broken.A;

                int toward = deck[broken.Other(move)];
                deck[move] += System.Math.Sign(toward - deck[move]);
            }
            return false;
        }

        private static MapConnection FirstBroken(MapGraph graph, Dictionary<int, int> deck, HashSet<MapConnection> stairwells)
        {
            foreach (MapConnection link in graph.Connections)
                if (!Holds(link, deck, stairwells.Contains(link))) return link;
            return null;
        }

        // A direct door joins rooms on one deck; any other link, and a door picked to be a
        // stairwell (`stairwell`), rooms a deck apart at most.
        private static bool Holds(MapConnection link, Dictionary<int, int> deck, bool stairwell)
        {
            int a = deck.TryGetValue(link.A, out int da) ? da : MapNode.StartDeck;
            int b = deck.TryGetValue(link.B, out int db) ? db : MapNode.StartDeck;
            return link.Direct && !stairwell ? a == b : Mathf.Abs(a - b) <= 1;
        }
    }
}
