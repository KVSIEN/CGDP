using System.Collections.Generic;
using CGD.Core;
using CGD.Map;

namespace CGD.Level
{
    // Groups neighbouring map rooms into areas (LevelArea), as the rework's step 10 decided:
    //   - only rooms of one faction out in one open world (WorldForm › Makes Areas): the highlands,
    //     a city's plazas and streets; enclosed worlds keep a room to each node, so the map keeps a
    //     rhythm of open areas and closed rooms;
    //   - never the Start, Boss or Exit, an encounter (they seal or play out alone), a room two
    //     realities hold, a room pinned indoors or a landmark (MapNodeType.JoinsAreas);
    //   - joined only along ordinary links on one deck (no lock, secret, one-way way or stairs);
    //   - 2 to 4 rooms each (AreaSettings › Rooms).
    // Each area grows breadth-first from a room picked at random among those not yet taken, up to
    // its drawn size; one that stays a single room is none. The map graph is untouched.
    // Plain C#, deterministic for a seed.
    public static class AreaPlanner
    {
        // `forms`: the world each node's room is built in (null or missing = none).
        public static List<LevelArea> Plan(MapGraph graph, IReadOnlyDictionary<int, WorldForm> forms, AreaSettings settings, Seed seed)
        {
            var areas = new List<LevelArea>();
            if (graph == null || settings == null || !settings.Enabled) return areas;

            RandomStream random = seed.Stream();
            var order = new List<MapNode>();
            foreach (MapNode node in graph.Nodes)
                if (CanJoin(node, forms)) order.Add(node);
            random.Shuffle(order);

            var taken = new HashSet<int>();
            foreach (MapNode start in order)
            {
                if (taken.Contains(start.Id)) continue;
                int wanted = settings.Rooms.Evaluate(random);
                var rooms = new List<int> { start.Id };
                var links = new List<MapConnection>();
                var open = new Queue<int>();
                open.Enqueue(start.Id);
                taken.Add(start.Id);
                while (open.Count > 0 && rooms.Count < wanted)
                {
                    int from = open.Dequeue();
                    foreach (MapConnection connection in graph.Connections)
                    {
                        if (rooms.Count >= wanted) break;
                        if (!connection.Connects(from)) continue;
                        int to = connection.Other(from);
                        if (taken.Contains(to) || !graph.TryGetNode(to, out MapNode next) || !CanJoin(next, forms)) continue;
                        if (!CanLink(graph, connection, forms)) continue;
                        taken.Add(to);
                        rooms.Add(to);
                        links.Add(connection);
                        open.Enqueue(to);
                    }
                }
                if (rooms.Count < LevelArea.MinRooms)
                {
                    // Left to join a later area that reaches it.
                    taken.Remove(start.Id);
                    continue;
                }
                areas.Add(new LevelArea(forms[start.Id], rooms, links));
            }
            return areas;
        }

        // A pinned place must be one the world can stand outside (WorldForm.BuildsOutside: no landmark,
        // nothing it keeps indoors); a room whose place is drawn later and turns out not to be leaves
        // its area then (LevelLayout.LeaveArea).
        private static bool CanJoin(MapNode node, IReadOnlyDictionary<int, WorldForm> forms) =>
            node.HasFaction && node.Type.JoinsAreas() && node.FormSetting != FormSetting.Indoors
            && forms.TryGetValue(node.Id, out WorldForm form) && form != null && form.MakesAreas
            && form.BuildsOutside(node.Place as RoomFunction);

        private static bool CanLink(MapGraph graph, MapConnection connection, IReadOnlyDictionary<int, WorldForm> forms)
        {
            if (connection.Type != ConnectionType.Normal || connection.OneWay) return false;
            if (!graph.TryGetNode(connection.A, out MapNode a) || !graph.TryGetNode(connection.B, out MapNode b)) return false;
            return a.Deck == b.Deck && a.Faction == b.Faction && forms[a.Id] == forms[b.Id];
        }
    }
}
