using System.Collections.Generic;
using UnityEngine;
using CGD.Algorithms;
using CGD.Map;

namespace CGD.Level
{
    // Pulls rooms joined by a hallway toward each other once the direct doors are fitted, so the
    // walk between two rooms is a short corridor rather than the width of the grid cells the rooms
    // were placed in. Rooms fitted door to door (DirectRoomAligner) move as one group, their links
    // with them. A group moves a tile at a time, the way that shortens its hallways most, for as
    // long as that shortens them at all, and only where it keeps a corridor's width (and the wall on
    // each side) from every other room and link on its deck, so the hallways still to be routed can
    // pass between them. A room linked to another deck is held over (or under) it: moving off it
    // counts against the move, so the decks still stack and a stairwell stays beside both rooms.
    internal sealed class RoomCompactor
    {
        // Tiles between two rooms joined by a hallway that count as short enough: pulling them closer
        // gains nothing, so the space between rooms isn't squeezed for its own sake.
        public const int ShortestHallway = 4;
        // Empty tiles kept from every room of another group: a hallway and the wall on each side.
        private const int RoomClearance = 3;
        // Empty tiles kept between a room and another group's link (its doorway tile included).
        private const int LinkClearance = 1;
        // Passes over every group at most; each pass moves a group a tile at most.
        private const int MostPasses = 200;

        private static readonly Vector2Int[] Steps = { Vector2Int.right, Vector2Int.left, Vector2Int.up, Vector2Int.down };

        private readonly LevelLayout _layout;
        private readonly Dictionary<MapConnection, DirectLink> _links;
        private readonly List<Group> _groups = new();
        private readonly Dictionary<int, Group> _groupOf = new();
        // Per deck, each link tile and the group it belongs to.
        private readonly Dictionary<int, Dictionary<Vector2Int, Group>> _linkTiles = new();

        private RoomCompactor(MapGraph graph, LevelLayout layout, Dictionary<MapConnection, DirectLink> links)
        {
            _layout = layout;
            _links  = links;
            BuildGroups(graph);
        }

        // Moves the rooms of `layout` and the `links` between them (updated in place).
        public static void Compact(MapGraph graph, LevelLayout layout, Dictionary<MapConnection, DirectLink> links)
        {
            if (layout.Rooms.Count < 2) return;
            new RoomCompactor(graph, layout, links).Run();
        }

        private sealed class Group
        {
            public readonly int Deck;
            public readonly List<int> Rooms = new();
            public readonly List<MapConnection> Links = new();
            // Connections from one of its rooms to a room of another group: the hallways it pulls on.
            public readonly List<MapConnection> Pulls = new();

            public Group(int deck) => Deck = deck;
        }

        // --- Groups ------------------------------------------------------------------------

        private void BuildGroups(MapGraph graph)
        {
            var ids = new List<int>(_layout.Rooms.Keys);
            ids.Sort();
            var sets = new DisjointSet(ids.Count);
            var index = new Dictionary<int, int>();
            for (int i = 0; i < ids.Count; i++) index[ids[i]] = i;
            foreach (MapConnection connection in _links.Keys) sets.Union(index[connection.A], index[connection.B]);

            var byRoot = new Dictionary<int, Group>();
            foreach (int id in ids)
            {
                int root = sets.Find(index[id]);
                if (!byRoot.TryGetValue(root, out Group group))
                {
                    byRoot[root] = group = new Group(_layout.Rooms[id].Deck);
                    _groups.Add(group);
                }
                group.Rooms.Add(id);
                _groupOf[id] = group;
            }

            foreach (MapConnection connection in graph.Connections)
            {
                if (!_groupOf.TryGetValue(connection.A, out Group a) || !_groupOf.TryGetValue(connection.B, out Group b)) continue;
                if (_links.ContainsKey(connection))
                {
                    a.Links.Add(connection);
                    AddLinkTiles(a, _links[connection]);
                }
                else if (a != b)
                {
                    a.Pulls.Add(connection);
                    b.Pulls.Add(connection);
                }
            }
        }

        private void AddLinkTiles(Group group, DirectLink link)
        {
            Dictionary<Vector2Int, Group> tiles = LinkTilesOn(group.Deck);
            foreach (Vector2Int tile in link.Tiles) tiles[tile] = group;
        }

        private Dictionary<Vector2Int, Group> LinkTilesOn(int deck)
        {
            if (!_linkTiles.TryGetValue(deck, out Dictionary<Vector2Int, Group> tiles)) _linkTiles[deck] = tiles = new Dictionary<Vector2Int, Group>();
            return tiles;
        }

        // --- Moving --------------------------------------------------------------------------

        private void Run()
        {
            for (int pass = 0; pass < MostPasses; pass++)
            {
                bool moved = false;
                foreach (Group group in _groups)
                    if (group.Pulls.Count > 0 && TryStep(group)) moved = true;
                if (!moved) return;
            }
        }

        // Moves the group a tile the way that shortens its hallways most, if any way does and is clear.
        private bool TryStep(Group group)
        {
            int now = Cost(group, Vector2Int.zero);
            Vector2Int best = Vector2Int.zero;
            int bestCost = now;
            foreach (Vector2Int step in Steps)
            {
                int cost = Cost(group, step);
                if (cost >= bestCost || !IsClear(group, step)) continue;
                best     = step;
                bestCost = cost;
            }
            if (best == Vector2Int.zero) return false;

            Move(group, best);
            return true;
        }

        // How long the group's hallways are once it has moved by `offset`: the tiles between the
        // two rooms of each (never under ShortestHallway), and for a room on another deck how far
        // apart the two rooms' middles are.
        private int Cost(Group group, Vector2Int offset)
        {
            int cost = 0;
            foreach (MapConnection connection in group.Pulls)
            {
                LevelRoom a = _layout.Rooms[connection.A], b = _layout.Rooms[connection.B];
                RectInt first = a.Footprint.Bounds, second = b.Footprint.Bounds;
                if (_groupOf[a.Node.Id] == group) first.position += offset;
                else second.position += offset;

                if (a.Deck != b.Deck) cost += Mathf.RoundToInt(Mathf.Abs(first.center.x - second.center.x) + Mathf.Abs(first.center.y - second.center.y));
                else cost += Mathf.Max(ShortestHallway, Gap(first, second));
            }
            return cost;
        }

        // Tiles between two rooms' bounds, both axes together.
        private static int Gap(RectInt a, RectInt b) =>
            Mathf.Max(0, a.xMin - b.xMax, b.xMin - a.xMax) + Mathf.Max(0, a.yMin - b.yMax, b.yMin - a.yMax);

        // Whether the group, moved by `offset`, keeps RoomClearance from every other room on its deck
        // and LinkClearance from every other link, and its own links keep off other rooms and links.
        private bool IsClear(Group group, Vector2Int offset)
        {
            Dictionary<Vector2Int, Group> linkTiles = LinkTilesOn(group.Deck);
            foreach (int id in group.Rooms)
            {
                RoomFootprint footprint = _layout.Rooms[id].Footprint;
                foreach (Vector2Int tile in footprint.Tiles)
                {
                    if (!IsEdge(footprint, tile)) continue;
                    for (int dx = -RoomClearance; dx <= RoomClearance; dx++)
                        for (int dy = -RoomClearance; dy <= RoomClearance; dy++)
                        {
                            Vector2Int near = tile + offset + new Vector2Int(dx, dy);
                            if (IsOther(_layout.RoomAt(group.Deck, near), group)) return false;
                            if (Mathf.Max(Mathf.Abs(dx), Mathf.Abs(dy)) <= LinkClearance
                                && linkTiles.TryGetValue(near, out Group owner) && owner != group) return false;
                        }
                }
            }

            foreach (MapConnection connection in group.Links)
                foreach (Vector2Int tile in _links[connection].Tiles)
                    foreach (Vector2Int step in GridNeighbours.Eight)
                    {
                        Vector2Int near = tile + offset + step;
                        if (IsOther(_layout.RoomAt(group.Deck, near), group)) return false;
                        if (!GridNeighbours.IsDiagonal(step) && linkTiles.TryGetValue(near, out Group owner) && owner != group) return false;
                    }
            return true;
        }

        private bool IsOther(LevelRoom room, Group group) => room != null && _groupOf[room.Node.Id] != group;

        // A tile with a neighbour, corners included, outside the room: only these can come near another.
        private static bool IsEdge(RoomFootprint footprint, Vector2Int tile)
        {
            foreach (Vector2Int step in GridNeighbours.Eight)
                if (!footprint.Contains(tile + step)) return true;
            return false;
        }

        private void Move(Group group, Vector2Int offset)
        {
            var rooms = new List<LevelRoom>(group.Rooms.Count);
            foreach (int id in group.Rooms) rooms.Add(_layout.Rooms[id]);
            _layout.MoveRooms(rooms, offset);

            Dictionary<Vector2Int, Group> linkTiles = LinkTilesOn(group.Deck);
            foreach (MapConnection connection in group.Links)
                foreach (Vector2Int tile in _links[connection].Tiles) linkTiles.Remove(tile);
            foreach (MapConnection connection in group.Links)
            {
                _links[connection] = _links[connection].Translated(offset);
                AddLinkTiles(group, _links[connection]);
            }
        }
    }
}
