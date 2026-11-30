using System.Collections.Generic;
using UnityEngine;
using CGD.Enemies;
using CGD.Map;

namespace CGD.Level
{
    // The home zone of each room's enemies: every room of the same faction reachable from it
    // through rooms that faction also holds (a territory) and the corridors between them, so a
    // faction's enemies range over their whole territory and stop at its border. A room with no
    // faction is a territory of its own.
    public class TerritoryZones
    {
        private readonly Dictionary<int, HomeZone> _zones = new();

        public TerritoryZones(LevelLayout layout, Transform space)
        {
            Dictionary<int, int> group = GroupRooms(layout, out List<(int Root, MapConnection Connection)> links);
            // Per territory: its areas and, on a level of several decks, the storey each stands in.
            var rects = new Dictionary<int, List<Rect>>();
            var heights = new Dictionary<int, List<Vector2>>();
            void Add(int root, Rect rect, Vector2 storey)
            {
                if (!rects.TryGetValue(root, out List<Rect> list))
                {
                    rects[root] = list = new List<Rect>();
                    heights[root] = new List<Vector2>();
                }
                list.Add(rect);
                heights[root].Add(storey);
            }

            foreach (LevelRoom room in layout.Rooms.Values)
                Add(group[room.Node.Id], layout.RoomLocalRect(room), layout.StoreyOf(room));

            // A territory's own corridors are part of it, or its enemies couldn't cross to its next
            // room, and so is the shaft of a stairwell between two of its rooms, both storeys high. A
            // stairwell it shares brings the corridors its own join on the way to the shaft (every
            // corridor of the connections it serves: one of them may run on from another).
            foreach ((int root, MapConnection connection) in links)
                AddCorridors(root, connection);
            foreach ((int root, MapConnection connection) in links)
            {
                if (layout.StairwellOf(connection) is not { } stairwell) continue;
                foreach (Vector2Int tile in stairwell.Shaft.allPositionsWithin) Add(root, layout.TileLocalRect(tile), layout.StoreysOf(stairwell));
                foreach (MapConnection served in stairwell.Connections)
                    if (served != connection) AddCorridors(root, served);
            }

            void AddCorridors(int root, MapConnection connection)
            {
                foreach (LevelCorridor corridor in layout.CorridorsOf(connection))
                    foreach (Vector2Int tile in corridor.Tiles)
                        Add(root, layout.TileLocalRect(tile), layout.StoreyOf(corridor.Deck));
            }

            var byRoot = new Dictionary<int, HomeZone>();
            foreach (KeyValuePair<int, List<Rect>> pair in rects)
                byRoot[pair.Key] = new HomeZone(pair.Value, space, layout.HasSeveralDecks ? heights[pair.Key] : null);
            foreach (LevelRoom room in layout.Rooms.Values) _zones[room.Node.Id] = byRoot[group[room.Node.Id]];
        }

        public HomeZone ZoneOf(LevelRoom room) => _zones[room.Node.Id];

        // Room id → the id its territory is known by (union-find over the corridors between
        // rooms of one faction).
        private static Dictionary<int, int> GroupRooms(LevelLayout layout, out List<(int Root, MapConnection Connection)> links)
        {
            var joined = new HashSet<MapConnection>();
            var parent = new Dictionary<int, int>();
            foreach (int id in layout.Rooms.Keys) parent[id] = id;

            int Find(int id)
            {
                while (parent[id] != id) id = parent[id] = parent[parent[id]];
                return id;
            }

            foreach (LevelDoorway doorway in layout.Doorways)
            {
                if (!layout.Rooms.TryGetValue(doorway.Connection.A, out LevelRoom a)) continue;
                if (!layout.Rooms.TryGetValue(doorway.Connection.B, out LevelRoom b)) continue;
                if (!a.Node.HasFaction || a.Node.Faction != b.Node.Faction) continue;
                parent[Find(a.Node.Id)] = Find(b.Node.Id);
                joined.Add(doorway.Connection);
            }

            var group = new Dictionary<int, int>();
            foreach (int id in layout.Rooms.Keys) group[id] = Find(id);
            links = new List<(int, MapConnection)>();
            foreach (MapConnection connection in joined) links.Add((group[connection.A], connection));
            return group;
        }
    }
}
