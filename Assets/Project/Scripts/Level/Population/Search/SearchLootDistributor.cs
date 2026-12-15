using System.Collections.Generic;
using UnityEngine;
using CGD.Core;
using CGD.Loot;
using CGD.Map;

namespace CGD.Level
{
    // Once a level's props are placed: leans each piece of searchable furniture toward what its
    // room's place keeps (RoomFunction.SearchLean), then hands the level's search finds out
    // across all of them (SearchFinds), weighted by the piece, by its room's place on the map and,
    // in a fight room, by whether it stands along the way round (SearchLootSettings), and tells
    // every piece whether it holds one (LootContainer.PlanSearch); behind a gate, what a piece
    // holds runs rarer (SearchLootSettings.BehindGateLuck). What a room's structure stood with a
    // container on it (`fixtureObjects`: a highland beat's cache, a cache on a tower's top) counts
    // as the room's furniture. Hallway pieces (HallwayPopulator) share in the same finds, weighted
    // by where their corridor leads, but add none to how many there are: they draw loot out onto
    // the way between rooms rather than adding to it. `level`: the transform the rooms' tiles are
    // laid out under.
    public static class SearchLootDistributor
    {
        public static void Distribute(LevelLayout layout, MapGraph graph, IReadOnlyDictionary<int, List<GameObject>> roomObjects,
                                      IReadOnlyList<(LevelRoom Room, GameObject Placed)> fixtureObjects,
                                      IReadOnlyList<(MapConnection Connection, LevelRoom Room, GameObject Placed)> hallwayObjects,
                                      SearchLootSettings settings, Seed seed, Transform level)
        {
            var analysis = new MapGraphAnalysis(graph);
            HashSet<int> otherDeck = UpOrDownFromTheRoute(graph, analysis);
            var pieces = new RoomPieces(analysis, otherDeck, settings, layout, level);

            foreach (LevelRoom room in layout.Rooms.Values)
            {
                if (!roomObjects.TryGetValue(room.Node.Id, out List<GameObject> objects)) continue;
                foreach (GameObject placed in objects) pieces.Add(room, placed);
            }
            if (fixtureObjects != null)
                foreach ((LevelRoom room, GameObject placed) in fixtureObjects) pieces.Add(room, placed);

            List<LootContainer> containers = pieces.Containers, found = new();
            List<bool> behindGate = pieces.BehindGate;
            List<SearchSpot> spots = pieces.Spots;

            if (hallwayObjects != null)
                foreach ((MapConnection connection, LevelRoom room, GameObject placed) in hallwayObjects)
                {
                    if (placed == null || (connection == null && room == null)) continue;
                    // A gallery's piece weighs as its room's furniture does.
                    float weight = connection != null
                        ? HallwayWeight(connection, graph, analysis, otherDeck, settings)
                        : settings.RoomWeight(analysis.IsOnMainPath(room.Node.Id), analysis.IsBehindGate(room.Node.Id), otherDeck.Contains(room.Node.Id));
                    bool gated = connection != null
                        ? analysis.IsBehindGate(connection.A) && analysis.IsBehindGate(connection.B)
                        : analysis.IsBehindGate(room.Node.Id);
                    placed.GetComponentsInChildren(true, found);
                    foreach (LootContainer container in found)
                    {
                        if (container.FindWeight <= 0f) continue;
                        containers.Add(container);
                        behindGate.Add(gated);
                        spots.Add(new SearchSpot(container.FindWeight * weight, 0f));
                    }
                }

            bool[] holds = SearchFinds.Choose(spots, seed.Stream());
            for (int i = 0; i < containers.Count; i++)
            {
                containers[i].PlanSearch(holds[i]);
                // After the choice: the luck would raise the odds each piece adds.
                if (behindGate[i] && settings.BehindGateLuck > 0f) containers[i].Dropper.AddLuck(settings.BehindGateLuck);
            }
        }

        // A room's searchable pieces as they are gathered: each container, whether its room is
        // behind a gate, and its spot in the finds (its own weight times its room's, and the way
        // round's in a fight room).
        private sealed class RoomPieces
        {
            private readonly MapGraphAnalysis _analysis;
            private readonly HashSet<int> _otherDeck;
            private readonly SearchLootSettings _settings;
            private readonly LevelLayout _layout;
            private readonly Transform _level;
            private readonly List<LootContainer> _found = new();

            public RoomPieces(MapGraphAnalysis analysis, HashSet<int> otherDeck, SearchLootSettings settings, LevelLayout layout, Transform level)
            {
                _analysis  = analysis;
                _otherDeck = otherDeck;
                _settings  = settings;
                _layout    = layout;
                _level     = level;
            }

            public List<LootContainer> Containers { get; } = new();
            public List<bool>          BehindGate { get; } = new();
            public List<SearchSpot>    Spots      { get; } = new();

            public void Add(LevelRoom room, GameObject placed)
            {
                if (placed == null) return;
                int id = room.Node.Id;
                float roomWeight = _settings.RoomWeight(_analysis.IsOnMainPath(id), _analysis.IsBehindGate(id), _otherDeck.Contains(id));
                WeightedLootFilter[] lean = room.Function != null ? room.Function.SearchLean : null;

                placed.GetComponentsInChildren(true, _found);
                foreach (LootContainer container in _found)
                {
                    if (container.FindWeight <= 0f) continue;
                    if (lean != null && lean.Length > 0) container.Dropper.LeanTo(lean);
                    Containers.Add(container);
                    BehindGate.Add(_analysis.IsBehindGate(id));
                    float flank = room.Structure != null && RoomFlank.BesideWayRound(room.Structure, TileOf(container.transform.position, _level, _layout.TileSize))
                        ? _settings.WayRoundWeight : 1f;
                    Spots.Add(new SearchSpot(container.FindWeight * roomWeight * flank, container.FindsAdded));
                }
            }
        }

        // A corridor weighs as the way it is on: the main path's when both its rooms are on it, behind
        // a gate when both are, and up or down from the route when it is a stairwell off the path or
        // leads to a room that is.
        private static float HallwayWeight(MapConnection connection, MapGraph graph, MapGraphAnalysis analysis, HashSet<int> otherDeck,
                                           SearchLootSettings settings)
        {
            bool onPath = analysis.IsOnMainPath(connection.A) && analysis.IsOnMainPath(connection.B);
            bool gated  = analysis.IsBehindGate(connection.A) && analysis.IsBehindGate(connection.B);
            bool across = graph.ChangesDeck(connection) || otherDeck.Contains(connection.A) || otherDeck.Contains(connection.B);
            return settings.RoomWeight(onPath, gated, across);
        }

        // The floor tile under a world position (props stand at tile units times the tile size).
        private static Vector2Int TileOf(Vector3 world, Transform level, float tileSize)
        {
            Vector3 local = level.InverseTransformPoint(world);
            return new Vector2Int(Mathf.FloorToInt(local.x / tileSize), Mathf.FloorToInt(local.z / tileSize));
        }

        // The rooms off the main path that are reached from it only by taking a stairwell: out
        // from the path room by room, a room is past a stairwell once any link on the way there
        // joins two decks. Empty on a level of one deck.
        private static HashSet<int> UpOrDownFromTheRoute(MapGraph graph, MapGraphAnalysis analysis)
        {
            var past = new HashSet<int>();
            var reached = new Dictionary<int, bool>();
            var open = new Queue<int>();
            foreach (int id in analysis.MainPath)
            {
                reached[id] = false;
                open.Enqueue(id);
            }
            var neighbours = new List<int>();
            while (open.Count > 0)
            {
                int from = open.Dequeue();
                graph.GetNeighbors(from, neighbours);
                foreach (int next in neighbours)
                {
                    if (reached.ContainsKey(next)) continue;
                    bool across = reached[from] || graph.ChangesDeck(graph.GetConnection(from, next));
                    reached[next] = across;
                    if (across) past.Add(next);
                    open.Enqueue(next);
                }
            }
            return past;
        }
    }
}
