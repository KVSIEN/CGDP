using System;
using System.Collections.Generic;
using UnityEngine;
using CGD.Map;

namespace CGD.Level
{
    // How far each room's cell is moved so the decks stack, rather than spread side by side as
    // the map editor draws them (RoomPlacer): decks outward from the Start deck one at a time,
    // the ones above it first, and on each, every group of rooms linked on that deck moved by one
    // offset, the one that puts the first of its rooms with a link toward the Start deck right
    // over (or under) the room at the link's other end. Nothing moves on the Start deck, nor a
    // group with no such link.
    internal static class DeckStacking
    {
        // `preferredCell`: the cell a node would take on a map of one deck.
        public static Dictionary<int, Vector2Int> Offsets(MapGraph graph, Func<MapNode, Vector2Int> preferredCell)
        {
            var offsets = new Dictionary<int, Vector2Int>();
            var decks = new SortedSet<int>();
            foreach (MapNode node in graph.Nodes)
            {
                offsets[node.Id] = Vector2Int.zero;
                decks.Add(node.Deck);
            }
            if (decks.Count == 1) return offsets;

            var done = new HashSet<int>();
            foreach (MapNode node in graph.Nodes)
                if (node.Deck == MapNode.StartDeck) done.Add(node.Id);
            foreach (int deck in Outward(decks))
                foreach (List<MapNode> group in GroupsOn(graph, deck))
                {
                    Vector2Int offset = Vector2Int.zero;
                    if (TryLinkTowardStart(graph, group, done, out MapNode own, out MapNode other))
                        offset = preferredCell(other) + offsets[other.Id] - preferredCell(own);
                    foreach (MapNode member in group)
                    {
                        offsets[member.Id] = offset;
                        done.Add(member.Id);
                    }
                }
            return offsets;
        }

        // The decks off the Start deck in the order they are stacked: up from it, then down from it.
        private static IEnumerable<int> Outward(SortedSet<int> decks)
        {
            foreach (int deck in decks)
                if (deck > MapNode.StartDeck) yield return deck;
            foreach (int deck in decks.Reverse())
                if (deck < MapNode.StartDeck) yield return deck;
        }

        // The rooms on `deck`, in groups joined by links that stay on the deck, in node order.
        private static List<List<MapNode>> GroupsOn(MapGraph graph, int deck)
        {
            var groups = new List<List<MapNode>>();
            var seen = new HashSet<int>();
            var neighbours = new List<int>();
            foreach (MapNode start in graph.Nodes)
            {
                if (start.Deck != deck || !seen.Add(start.Id)) continue;
                var group = new List<MapNode>();
                var open = new Queue<MapNode>();
                open.Enqueue(start);
                while (open.Count > 0)
                {
                    MapNode node = open.Dequeue();
                    group.Add(node);
                    graph.GetNeighbors(node.Id, neighbours);
                    foreach (int id in neighbours)
                        if (graph.TryGetNode(id, out MapNode next) && next.Deck == deck && seen.Add(id)) open.Enqueue(next);
                }
                groups.Add(group);
            }
            return groups;
        }

        // The first link, in the graph's order, from one of the group's rooms to a room already
        // placed on the deck a step nearer the Start deck.
        private static bool TryLinkTowardStart(MapGraph graph, List<MapNode> group, HashSet<int> done, out MapNode own, out MapNode other)
        {
            var members = new HashSet<int>();
            foreach (MapNode member in group) members.Add(member.Id);
            int deck = group[0].Deck;
            int toward = deck - Math.Sign(deck - MapNode.StartDeck);
            foreach (MapConnection connection in graph.Connections)
            {
                bool hasA = members.Contains(connection.A);
                if (!hasA && !members.Contains(connection.B)) continue;
                int inside = hasA ? connection.A : connection.B;
                int outside = connection.Other(inside);
                if (!done.Contains(outside) || !graph.TryGetNode(outside, out other) || other.Deck != toward) continue;
                graph.TryGetNode(inside, out own);
                return true;
            }
            own = other = null;
            return false;
        }
    }
}
