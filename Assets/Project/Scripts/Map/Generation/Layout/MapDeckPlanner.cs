using System.Collections.Generic;
using CGD.Core;
using UnityEngine;

namespace CGD.Map
{
    // Puts every room of a map on a deck (MapDeckSettings). The main path walks from Start on deck
    // 0, and every other room is reached outward from it; each link walked may change deck (the
    // settings' Link Chance), a deck up or down within the settings' bounds — never the link out
    // of Start or the one into the main path's last room. Any link whose rooms end up a deck apart
    // is a stairwell: a direct door there stops being one (its Direct is cleared once the plan
    // holds), so layouts that join every neighbour through a direct door still climb. Loops and
    // shortcuts can still join rooms two decks apart: those rooms off the main path are moved
    // toward their neighbour until every link holds. A plan that can't be made to hold (a loop
    // between main-path rooms two decks apart) is drawn again, each time with fewer links
    // changing deck, and after MaxPlans the map is left on one deck, its links as they were, and
    // Plan says so.
    //
    // Draws nothing when the settings allow one deck only, so such maps come out as before.
    public sealed class MapDeckPlanner
    {
        // Moves tried before giving up on a plan.
        private const int MaxRepairs = 256;
        // Plans drawn before a map is left on one deck.
        private const int MaxPlans = 8;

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

            var onPath = new HashSet<int>(mainPath);
            for (int plan = 0; plan < MaxPlans; plan++)
            {
                // A map whose loops keep main-path rooms close climbs less rather than not at all.
                float chance = _settings.LinkChance * (MaxPlans - plan) / MaxPlans;
                var deck = new Dictionary<int, int>();
                PlanRoute(graph, mainPath, deck, chance);
                PlanBranches(graph, mainPath, deck, chance);
                if (!Repair(graph, onPath, deck)) continue;

                foreach (MapNode node in graph.Nodes)
                    node.Deck = deck.TryGetValue(node.Id, out int d) ? d : MapNode.StartDeck;
                foreach (MapConnection link in graph.Connections)
                    if (graph.ChangesDeck(link)) link.Direct = false;
                return true;
            }
            return false;
        }

        // Links path[i] → path[i + 1] that may change deck: not out of Start, not into the path's
        // last room (the Boss or the Exit).
        private void PlanRoute(MapGraph graph, IReadOnlyList<int> path, Dictionary<int, int> deck, float chance)
        {
            int current = MapNode.StartDeck;
            for (int i = 0; i < path.Count; i++)
            {
                deck[path[i]] = current;
                if (i < 1 || i >= path.Count - 2) continue;
                if (graph.GetConnection(path[i], path[i + 1]) != null && _random.Chance(chance)) current = Step(current);
            }
        }

        // Every room off the main path, outward from it in path order: the deck of the room it is
        // reached from, or by chance a deck away.
        private void PlanBranches(MapGraph graph, IReadOnlyList<int> path, Dictionary<int, int> deck, float chance)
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
                    if (graph.GetConnection(from, next) != null && _random.Chance(chance)) d = Step(d);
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

        private static bool Repair(MapGraph graph, HashSet<int> onPath, Dictionary<int, int> deck)
        {
            for (int repair = 0; repair < MaxRepairs; repair++)
            {
                MapConnection broken = FirstBroken(graph, deck);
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

        // A link whose rooms are two decks apart or more: a stairwell climbs one deck.
        private static MapConnection FirstBroken(MapGraph graph, Dictionary<int, int> deck)
        {
            foreach (MapConnection link in graph.Connections)
            {
                int a = deck.TryGetValue(link.A, out int da) ? da : MapNode.StartDeck;
                int b = deck.TryGetValue(link.B, out int db) ? db : MapNode.StartDeck;
                if (Mathf.Abs(a - b) > 1) return link;
            }
            return null;
        }
    }
}
