using System;
using System.Collections.Generic;

namespace CGD.Map
{
    // Breadth-first distances over a MapGraph, shared by the analysis, the generator and
    // the validator.
    public static class MapGraphSearch
    {
        // Connections from `from` to every node it can reach, within `maxSteps` of it. `ignored` is
        // treated as missing, which tells whether one connection is the only way into part of the map.
        public static Dictionary<int, int> Distances(MapGraph graph, int from, bool includeShortcuts,
                                                     MapConnection ignored = null, int maxSteps = int.MaxValue) =>
            Distances(graph, from, c => c != ignored && (includeShortcuts || c.Type != ConnectionType.Shortcut), maxSteps);

        // Same, following only the connections `canPass` accepts. Each is asked once. The search
        // reads a lookup of each node's connections made up front, so it costs the map's size, not
        // its nodes times its connections; nodes enter the result in the order the connections list them.
        public static Dictionary<int, int> Distances(MapGraph graph, int from, Predicate<MapConnection> canPass,
                                                     int maxSteps = int.MaxValue)
        {
            var distances = new Dictionary<int, int>();
            if (!graph.TryGetNode(from, out _)) return distances;

            var links = new Links(graph.Connections, canPass);
            var frontier = new Queue<int>();
            distances[from] = 0;
            frontier.Enqueue(from);

            while (frontier.Count > 0)
            {
                int current = frontier.Dequeue();
                int steps = distances[current] + 1;
                if (steps > maxSteps) continue;

                foreach (int next in links.Of(current))
                {
                    if (distances.ContainsKey(next)) continue;

                    distances[next] = steps;
                    frontier.Enqueue(next);
                }
            }
            return distances;
        }

        // Fewest connections from Start to Boss, shortcuts included, or int.MaxValue
        // when either is missing or the Boss can't be reached.
        public static int BossDistance(MapGraph graph)
        {
            MapNode start = graph.FindFirst(MapNodeType.Start);
            MapNode boss  = graph.FindFirst(MapNodeType.Boss);
            if (start == null || boss == null) return int.MaxValue;

            return Distances(graph, start.Id, includeShortcuts: true).TryGetValue(boss.Id, out int distance)
                ? distance
                : int.MaxValue;
        }

        // Plays the map from `from`: walks everywhere not behind a Locked connection,
        // opens each Locked connection whose door and every key room (the key, each
        // terminal) are reached, and repeats. Returns the Locked connections that never
        // open — a missing key, a key behind its own door, or keys locked behind each other.
        public static List<MapConnection> UnopenableLocks(MapGraph graph, int from)
        {
            var opened = new HashSet<MapConnection>();

            while (true)
            {
                Dictionary<int, int> reached = Distances(graph, from, c => c.Type != ConnectionType.Locked || opened.Contains(c));
                bool openedAny = false;

                foreach (MapConnection connection in graph.Connections)
                {
                    if (connection.Type != ConnectionType.Locked || opened.Contains(connection)) continue;
                    if (!AllKeysReached(connection, reached)) continue;
                    if (!reached.ContainsKey(connection.A) && !reached.ContainsKey(connection.B)) continue;

                    opened.Add(connection);
                    openedAny = true;
                }

                if (openedAny) continue;

                var closed = new List<MapConnection>();
                foreach (MapConnection connection in graph.Connections)
                    if (connection.Type == ConnectionType.Locked && !opened.Contains(connection))
                        closed.Add(connection);
                return closed;
            }
        }

        private static bool AllKeysReached(MapConnection connection, Dictionary<int, int> reached)
        {
            if (!connection.HasKey) return false;
            foreach (int key in connection.KeyNodeIds)
                if (!reached.ContainsKey(key)) return false;
            return true;
        }

        // Which node each passable connection leads on to, from each node, in the connections' order:
        // one flat array with an offset per node id (ids count up from 0 as nodes are added, so a
        // table indexed by id stays small).
        private readonly struct Links
        {
            private readonly int[] _start;
            private readonly int[] _next;
            private readonly int _lowest;

            public Links(IReadOnlyList<MapConnection> connections, Predicate<MapConnection> canPass)
            {
                int lowest = int.MaxValue, highest = int.MinValue;
                var passes = new bool[connections.Count];
                int passing = 0;
                for (int i = 0; i < connections.Count; i++)
                {
                    MapConnection connection = connections[i];
                    if (!(passes[i] = canPass(connection))) continue;
                    passing++;
                    lowest = Math.Min(lowest, Math.Min(connection.A, connection.B));
                    highest = Math.Max(highest, Math.Max(connection.A, connection.B));
                }

                _lowest = lowest;
                _next = new int[passing * 2];
                if (passing == 0)
                {
                    _start = Array.Empty<int>();
                    return;
                }

                // Counting sort: degrees first, then each connection written at its node's next free slot.
                _start = new int[highest - lowest + 2];
                for (int i = 0; i < connections.Count; i++)
                {
                    if (!passes[i]) continue;
                    _start[connections[i].A - lowest + 1]++;
                    _start[connections[i].B - lowest + 1]++;
                }
                for (int i = 1; i < _start.Length; i++) _start[i] += _start[i - 1];

                var fill = new int[_start.Length - 1];
                for (int i = 0; i < connections.Count; i++)
                {
                    if (!passes[i]) continue;
                    MapConnection connection = connections[i];
                    int a = connection.A - lowest, b = connection.B - lowest;
                    _next[_start[a] + fill[a]++] = connection.B;
                    _next[_start[b] + fill[b]++] = connection.A;
                }
            }

            public ReadOnlySpan<int> Of(int node)
            {
                int at = node - _lowest;
                if (at < 0 || at + 1 >= _start.Length) return ReadOnlySpan<int>.Empty;
                return new ReadOnlySpan<int>(_next, _start[at], _start[at + 1] - _start[at]);
            }
        }
    }
}
