using System.Collections.Generic;
using CGD.Map;

namespace CGD.Level
{
    // Neighbouring map rooms of one open world run together as one space (rework step 10): a BIO
    // valley holding two or three fights, a few blocks of VOID's streets. The map graph is left as
    // it is: each room keeps its node, type, tier, objectives and encounter, and is a site of the
    // area. Its rooms stand side by side (DirectRoomAligner), the links between them open
    // thresholds rather than doorways (AreaThresholds). Planned by AreaPlanner; immutable, so a
    // room that leaves (LevelLayout.LeaveArea) makes new areas of what is left (Without).
    public sealed class LevelArea
    {
        // The fewest rooms an area joins: one room alone is no area.
        public const int MinRooms = 2;

        public LevelArea(WorldForm form, IReadOnlyList<int> rooms, IReadOnlyList<MapConnection> links)
        {
            Form  = form;
            Rooms = rooms;
            Links = links;
        }

        // The world all its rooms are built in, outdoors.
        public WorldForm Form { get; }
        // The map nodes it joins, the first the one it grew from.
        public IReadOnlyList<int> Rooms { get; }
        // The links between them that are thresholds: a tree over its rooms. Any other link between
        // two of them stays an ordinary doorway.
        public IReadOnlyList<MapConnection> Links { get; }

        public bool Holds(int room)
        {
            foreach (int id in Rooms)
                if (id == room) return true;
            return false;
        }

        public bool Joins(MapConnection connection)
        {
            foreach (MapConnection link in Links)
                if (link == connection) return true;
            return false;
        }

        // What is left of the area without `room`: its links that don't touch the room split the
        // rest into pieces (the links are a tree), and each piece of MinRooms or more is an area of
        // its own, its rooms in this area's order. Empty when nothing that large is left.
        public List<LevelArea> Without(int room)
        {
            var parts = new List<LevelArea>();
            var left = new HashSet<int>(Rooms);
            left.Remove(room);
            var links = new List<MapConnection>();
            foreach (MapConnection link in Links)
                if (!link.Connects(room)) links.Add(link);

            foreach (int first in Rooms)
            {
                if (!left.Remove(first)) continue;
                var rooms = new List<int> { first };
                var partLinks = new List<MapConnection>();
                for (int i = 0; i < rooms.Count; i++)
                    foreach (MapConnection link in links)
                    {
                        if (!link.Connects(rooms[i])) continue;
                        int other = link.Other(rooms[i]);
                        if (!left.Remove(other)) continue;
                        rooms.Add(other);
                        partLinks.Add(link);
                    }
                if (rooms.Count >= MinRooms) parts.Add(new LevelArea(Form, rooms, partLinks));
            }
            return parts;
        }
    }
}
