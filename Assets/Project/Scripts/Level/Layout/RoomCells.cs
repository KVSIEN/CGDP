using System.Collections.Generic;
using UnityEngine;
using CGD.Core;
using CGD.Map;

namespace CGD.Level
{
    // Where a map's rooms sit on the level's grid of cells, and which side each connection leaves a
    // room by. Pure grid logic over the graph: no room, function or faction comes into it.
    internal static class RoomCells
    {
        // Each node's cell, from its editor position, the nearest free one on its deck. A room on
        // another deck than the Start room's is moved, with the rooms on its deck it is linked to,
        // so that the room it climbs from or comes down from stands right under or over it: the
        // decks stack, rather than spread side by side as the editor draws them.
        public static Dictionary<int, Vector2Int> Assign(MapGraph graph, Vector2 nodeSpacing)
        {
            var cells = new Dictionary<int, Vector2Int>();
            var taken = new DeckTileSets();
            Vector2 spacing = new(Mathf.Max(1f, nodeSpacing.x), Mathf.Max(1f, nodeSpacing.y));
            Dictionary<int, Vector2Int> stacked = DeckStacking.Offsets(graph, node => PreferredCell(node, spacing));

            foreach (MapNode node in graph.Nodes)
            {
                Vector2Int preferred = PreferredCell(node, spacing) + stacked[node.Id];
                HashSet<Vector2Int> onDeck = taken.On(node.Deck);
                Vector2Int coords = NearestFreeCell(preferred, onDeck);
                onDeck.Add(coords);
                cells[node.Id] = coords;
            }
            return cells;
        }

        // The editor's y grows downward; the level's tile y is world +z.
        private static Vector2Int PreferredCell(MapNode node, Vector2 spacing) =>
            new(Mathf.RoundToInt(node.Position.x / spacing.x), -Mathf.RoundToInt(node.Position.y / spacing.y));

        private static Vector2Int NearestFreeCell(Vector2Int preferred, HashSet<Vector2Int> taken)
        {
            if (!taken.Contains(preferred)) return preferred;

            for (int radius = 1; ; radius++)
                for (int dx = -radius; dx <= radius; dx++)
                    for (int dy = -radius; dy <= radius; dy++)
                    {
                        if (Mathf.Max(Mathf.Abs(dx), Mathf.Abs(dy)) != radius) continue;
                        var candidate = preferred + new Vector2Int(dx, dy);
                        if (!taken.Contains(candidate)) return candidate;
                    }
        }

        // A block of `size` cells (either way round) containing `home` whose other cells are
        // unclaimed — every node's own cell is claimed from the start, so a big room never
        // pushes a neighbour out. Tried in random order; one cell when nothing fits.
        public static RectInt ClaimBlock(Vector2Int home, Vector2Int size, HashSet<Vector2Int> claimed, RandomStream random)
        {
            var single = new RectInt(home, Vector2Int.one);
            if (size == Vector2Int.one) return single;

            var candidates = new List<RectInt>();
            foreach (Vector2Int s in size.x == size.y ? new[] { size } : new[] { size, new Vector2Int(size.y, size.x) })
                for (int ox = home.x - s.x + 1; ox <= home.x; ox++)
                    for (int oy = home.y - s.y + 1; oy <= home.y; oy++)
                        candidates.Add(new RectInt(new Vector2Int(ox, oy), s));
            random.Shuffle(candidates);

            foreach (RectInt block in candidates)
            {
                if (!IsFree(block, home, claimed)) continue;
                foreach (Vector2Int cell in block.allPositionsWithin) claimed.Add(cell);
                return block;
            }
            return single;
        }

        private static bool IsFree(RectInt block, Vector2Int home, HashSet<Vector2Int> claimed)
        {
            foreach (Vector2Int cell in block.allPositionsWithin)
                if (cell != home && claimed.Contains(cell)) return false;
            return true;
        }

        // For each node, the side each of its connections leaves by: toward the other room's
        // cell, along the axis they are further apart on.
        public static Dictionary<int, List<Vector2Int>> DirectionsOf(MapGraph graph, Dictionary<int, Vector2Int> cells)
        {
            var directions = new Dictionary<int, List<Vector2Int>>();
            foreach (MapNode node in graph.Nodes) directions[node.Id] = new List<Vector2Int>();
            foreach (MapConnection connection in graph.Connections)
            {
                if (!cells.TryGetValue(connection.A, out Vector2Int a) || !cells.TryGetValue(connection.B, out Vector2Int b)) continue;
                directions[connection.A].Add(Toward(b - a));
                directions[connection.B].Add(Toward(a - b));
            }
            return directions;
        }

        private static Vector2Int Toward(Vector2Int delta) => Mathf.Abs(delta.x) >= Mathf.Abs(delta.y)
            ? new Vector2Int(delta.x >= 0 ? 1 : -1, 0)
            : new Vector2Int(0, delta.y >= 0 ? 1 : -1);
    }
}
