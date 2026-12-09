using System.Collections.Generic;
using CGD.Map;

namespace CGD.Level
{
    // Neighbouring map rooms of one open world run together as one space (rework step 10): a BIO
    // valley holding two or three fights, a few blocks of VOID's streets. The map graph is left as
    // it is: each room keeps its node, type, tier, objectives and encounter, and is a site of the
    // area. Its rooms stand side by side (DirectRoomAligner), the links between them open
    // thresholds rather than doorways (AreaThresholds). Planned by AreaPlanner.
    public sealed class LevelArea
    {
        public LevelArea(int id, WorldForm form, IReadOnlyList<int> rooms, IReadOnlyList<MapConnection> links)
        {
            Id    = id;
            Form  = form;
            Rooms = rooms;
            Links = links;
        }

        public int Id { get; }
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
    }
}
