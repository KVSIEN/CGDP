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
    // pass between them. The groups that hang off it alone move with it, so a room it will draw
    // after it never holds it back. A room linked to another deck is drawn to it as a hallway's room is, by
    // the tiles between the two (the corridors to their stairwell are about that long), and held
    // over (or under) it where it can be, so the decks still stack and a stairwell stays beside
    // both rooms. A link that climbs through its lower room (ThroughHalls) is drawn together as a
    // hallway is, its corridor running on the deck above from the hall's wall, and every room of
    // the deck above is pushed off the hall (and the ring round it), which rises into that deck.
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
        // What a tile between two rooms costs, against a tile between the middles of two rooms on
        // different decks: the gap comes first, so two links pulling a group opposite ways never
        // hold it in place while one of them could shorten without lengthening the other.
        private const int GapTileCost = 4;
        // What each step a room would still have to take to clear a hall rising into its deck costs:
        // more than a step can lengthen a few hallways, so it steps off wherever it is free to.
        private const int OverHallStepCost = 8 * GapTileCost;

        private static readonly Vector2Int[] Steps = { Vector2Int.right, Vector2Int.left, Vector2Int.up, Vector2Int.down };

        private readonly LevelLayout _layout;
        private readonly Dictionary<MapConnection, DirectLink> _links;
        private readonly ThroughHalls _halls;
        private readonly List<Group> _groups = new();
        private readonly Dictionary<int, Group> _groupOf = new();
        // Per deck, each link tile and the group it belongs to.
        private readonly Dictionary<int, Dictionary<Vector2Int, Group>> _linkTiles = new();

        private RoomCompactor(MapGraph graph, LevelLayout layout, Dictionary<MapConnection, DirectLink> links, ThroughHalls halls)
        {
            _layout = layout;
            _links  = links;
            _halls  = halls ?? ThroughHalls.None;
            BuildGroups(graph);
        }

        // Moves the rooms of `layout` and the `links` between them (updated in place). `halls`: the
        // links between decks that climb through their lower room; none when null.
        public static void Compact(MapGraph graph, LevelLayout layout, Dictionary<MapConnection, DirectLink> links, ThroughHalls halls = null)
        {
            if (layout.Rooms.Count < 2) return;
            new RoomCompactor(graph, layout, links, halls).Run();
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

        // Moves the group a tile the way that shortens its hallways most, if any way does and is
        // clear, taking along the groups that hang off it alone (Followers).
        private bool TryStep(Group group)
        {
            List<Group> moving = Followers(group);
            moving.Insert(0, group);
            int now = Cost(moving, Vector2Int.zero);
            Vector2Int best = Vector2Int.zero;
            int bestCost = now;
            foreach (Vector2Int step in Steps)
            {
                int cost = Cost(moving, step);
                if (cost >= bestCost || !IsClear(moving, step)) continue;
                best     = step;
                bestCost = cost;
            }
            if (best == Vector2Int.zero) return false;

            foreach (Group member in moving) Move(member, best);
            return true;
        }

        // The groups whose every hallway leads to `group`: they follow wherever it goes, so it is
        // moved with them rather than held back by hallways they would shorten again (or by their
        // rooms, which may stand where it is going). None when `group` has no hallway leading
        // anywhere else, so two groups joined only to each other still close in.
        private List<Group> Followers(Group group)
        {
            var followers = new List<Group>();
            bool leadsElsewhere = false;
            foreach (MapConnection connection in group.Pulls)
            {
                Group other = OtherEnd(connection, group);
                if (followers.Contains(other)) continue;
                if (HangsOff(other, group)) followers.Add(other);
                else leadsElsewhere = true;
            }
            if (!leadsElsewhere) followers.Clear();
            return followers;
        }

        private bool HangsOff(Group follower, Group group)
        {
            foreach (MapConnection connection in follower.Pulls)
                if (OtherEnd(connection, follower) != group) return false;
            return true;
        }

        private Group OtherEnd(MapConnection connection, Group group) =>
            _groupOf[connection.A] == group ? _groupOf[connection.B] : _groupOf[connection.A];

        // How long the hallways out of `moving` are once it has moved by `offset`: the tiles between
        // the two rooms of each (never under ShortestHallway), and for a room on another deck the
        // tiles between them (none when one stands over the other) and, for a quarter as much, how
        // far apart their middles are. Hallways between two of the moving groups keep their length.
        private int Cost(List<Group> moving, Vector2Int offset)
        {
            int cost = 0;
            foreach (Group group in moving)
                foreach (MapConnection connection in group.Pulls)
                {
                    bool movesA = moving.Contains(_groupOf[connection.A]), movesB = moving.Contains(_groupOf[connection.B]);
                    if (movesA && movesB) continue;

                    LevelRoom a = _layout.Rooms[connection.A], b = _layout.Rooms[connection.B];
                    RectInt first = a.Footprint.Bounds, second = b.Footprint.Bounds;
                    if (movesA) first.position += offset;
                    else second.position += offset;

                    if (a.Deck != b.Deck && !_halls.Has(connection))
                        cost += GapTileCost * Gap(first, second)
                              + Mathf.RoundToInt(Mathf.Abs(first.center.x - second.center.x) + Mathf.Abs(first.center.y - second.center.y));
                    else cost += GapTileCost * Mathf.Max(ShortestHallway, Gap(first, second));
                }
            return cost + OverHalls(moving, offset);
        }

        // What the rooms of the deck above standing over a hall (or the ring round it) cost, by the
        // steps each would take to clear it, counted for each hall and room of which one moves and
        // the other doesn't.
        private int OverHalls(List<Group> moving, Vector2Int offset)
        {
            int cost = 0;
            foreach (int id in _halls.Halls)
            {
                LevelRoom hall = _layout.Rooms[id];
                bool hallMoves = moving.Contains(_groupOf[hall.Node.Id]);
                RectInt reach = hall.Footprint.Bounds;
                reach.min -= Vector2Int.one;
                reach.max += Vector2Int.one;
                if (hallMoves) reach.position += offset;
                foreach (LevelRoom room in _layout.Rooms.Values)
                {
                    if (room.Deck != hall.Deck + 1 || moving.Contains(_groupOf[room.Node.Id]) == hallMoves) continue;
                    RectInt bounds = room.Footprint.Bounds;
                    if (!hallMoves) bounds.position += offset;
                    cost += OverHallStepCost * StepsToClear(reach, bounds);
                }
            }
            return cost;
        }

        // The fewest steps, along either axis, that move `b` off `a`; 0 when they don't overlap.
        private static int StepsToClear(RectInt a, RectInt b)
        {
            int left = b.xMax - a.xMin, right = a.xMax - b.xMin, down = b.yMax - a.yMin, up = a.yMax - b.yMin;
            if (left <= 0 || right <= 0 || down <= 0 || up <= 0) return 0;
            return Mathf.Min(Mathf.Min(left, right), Mathf.Min(down, up));
        }

        // Tiles between two rooms' bounds, both axes together.
        private static int Gap(RectInt a, RectInt b) =>
            Mathf.Max(0, a.xMin - b.xMax, b.xMin - a.xMax) + Mathf.Max(0, a.yMin - b.yMax, b.yMin - a.yMax);

        // Whether each of the moving groups, moved by `offset`, keeps RoomClearance from every room
        // on its deck that stays, and LinkClearance from every link that stays, and its own links
        // keep off rooms and links that stay.
        private bool IsClear(List<Group> moving, Vector2Int offset)
        {
            foreach (Group group in moving)
                if (!IsClear(group, offset, moving)) return false;
            return true;
        }

        private bool IsClear(Group group, Vector2Int offset, List<Group> moving)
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
                            if (Stays(_layout.RoomAt(group.Deck, near), moving)) return false;
                            if (Mathf.Max(Mathf.Abs(dx), Mathf.Abs(dy)) <= LinkClearance
                                && linkTiles.TryGetValue(near, out Group owner) && !moving.Contains(owner)) return false;
                        }
                }
            }

            foreach (MapConnection connection in group.Links)
                foreach (Vector2Int tile in _links[connection].Tiles)
                    foreach (Vector2Int step in GridNeighbours.Eight)
                    {
                        Vector2Int near = tile + offset + step;
                        if (Stays(_layout.RoomAt(group.Deck, near), moving)) return false;
                        if (!GridNeighbours.IsDiagonal(step) && linkTiles.TryGetValue(near, out Group owner) && !moving.Contains(owner)) return false;
                    }
            return true;
        }

        // A room of a group that isn't moving.
        private bool Stays(LevelRoom room, List<Group> moving) => room != null && !moving.Contains(_groupOf[room.Node.Id]);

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
