using System.Collections.Generic;
using UnityEngine;

namespace CGD.Map
{
    // Measures hand-made maps for MapStyleLearner: one map's shape (MapMeasures), where each room
    // type stands (RoomInstance) and which categories sit beside which.
    internal static class MapStyleMeasurer
    {
        public static MapMeasures Measure(MapGraph graph, MapGraphAnalysis analysis, Vector2 spacing)
        {
            var m = new MapMeasures();
            var cells = new Dictionary<int, Vector2Int>();
            foreach (MapNode node in graph.Nodes)
                cells[node.Id] = node.CellOn(spacing);

            IReadOnlyList<int> path = analysis.MainPath;   // Start … Boss, Exit
            m.PathRooms = Mathf.Max(0, path.Count - 3);
            m.BossDepth = MapGraphSearch.BossDistance(graph);

            // East paths never reach west of Start's column; any main path room there means
            // the map was laid out in any direction.
            for (int i = 1; i < path.Count; i++)
            {
                Vector2Int step = cells[path[i]] - cells[path[i - 1]];
                if (cells[path[i]].x < cells[path[0]].x) m.AnyDirection = true;
                if (i < 2) continue;
                m.PathSteps++;
                if (step != cells[path[i - 1]] - cells[path[i - 2]]) m.PathTurns++;
            }

            MeasureSpread(graph, analysis, cells, path, m);
            MeasureBranches(graph, analysis, cells, m);
            MeasureLinks(graph, analysis, cells, m);

            int run = 0;
            foreach (int id in path)
            {
                graph.TryGetNode(id, out MapNode node);
                run = node.Type.IsFight() ? run + 1 : 0;
                m.MaxCombatRun = Mathf.Max(m.MaxCombatRun, run);
            }
            return m;
        }

        // East maps: rows above and below Start. Any-direction maps: cells from the main path.
        private static void MeasureSpread(MapGraph graph, MapGraphAnalysis analysis, Dictionary<int, Vector2Int> cells,
                                          IReadOnlyList<int> path, MapMeasures m)
        {
            Vector2Int start = cells[path[0]];
            foreach (MapNode node in graph.Nodes)
            {
                m.MaxDegree = Mathf.Max(m.MaxDegree, graph.Degree(node.Id));
                if (!analysis.IsReachable(node.Id)) continue;

                Vector2Int cell = cells[node.Id];
                if (!m.AnyDirection)
                {
                    m.Spread = Mathf.Max(m.Spread, Mathf.Abs(cell.y - start.y));
                    continue;
                }

                int nearest = int.MaxValue;
                foreach (int id in path)
                    nearest = Mathf.Min(nearest, Mathf.Abs(cell.x - cells[id].x) + Mathf.Abs(cell.y - cells[id].y));
                m.Spread = Mathf.Max(m.Spread, nearest);
            }
        }

        // Side rooms as chains: each off-path room hangs off its shallowest neighbour; a chain
        // runs from a dead end back to a fork or the main path. More chains than chains
        // leaving the path means forks.
        private static void MeasureBranches(MapGraph graph, MapGraphAnalysis analysis, Dictionary<int, Vector2Int> cells, MapMeasures m)
        {
            var parent   = new Dictionary<int, int>();
            var children = new Dictionary<int, int>();
            var neighbors = new List<int>();
            var branchGroups = new HashSet<int>();

            foreach (MapNode node in graph.Nodes)
            {
                if (!analysis.IsReachable(node.Id) || analysis.IsOnMainPath(node.Id)) continue;
                m.Optional++;
                branchGroups.Add(analysis.BranchOf(node.Id));

                graph.GetNeighbors(node.Id, neighbors);
                int best = -1, bestDepth = int.MaxValue;
                foreach (int id in neighbors)
                {
                    int depth = analysis.Depth(id);
                    if (depth < 0 || depth >= analysis.Depth(node.Id) || depth >= bestDepth) continue;
                    best = id;
                    bestDepth = depth;
                }
                if (best < 0) continue;

                parent[node.Id] = best;
                children.TryGetValue(best, out int count);
                children[best] = count + 1;
                if (graph.FindFirst(MapNodeType.Start)?.Id == best) m.HubBranches++;
            }
            m.Groups = branchGroups.Count;

            int fromPath = 0;
            foreach (KeyValuePair<int, int> link in parent)
            {
                if (analysis.IsOnMainPath(link.Value)) fromPath++;
                else if (parent.TryGetValue(link.Value, out int grandparent))
                {
                    m.BranchSteps++;
                    if (cells[link.Key] - cells[link.Value] != cells[link.Value] - cells[grandparent]) m.BranchTurns++;
                }

                if (children.ContainsKey(link.Key)) continue;   // not a dead end
                m.Chains++;
                int length = 0, current = link.Key;
                while (true)
                {
                    length++;
                    int up = parent[current];
                    if (analysis.IsOnMainPath(up) || !parent.ContainsKey(up) || children[up] >= 2) break;
                    current = up;
                }
                m.ChainLengths.Add(length);
            }
            m.Forks = Mathf.Max(0, m.Chains - fromPath);
        }

        private static void MeasureLinks(MapGraph graph, MapGraphAnalysis analysis, Dictionary<int, Vector2Int> cells, MapMeasures m)
        {
            int reachable = 0, plainLinks = 0;
            foreach (MapNode node in graph.Nodes)
                if (analysis.IsReachable(node.Id)) reachable++;

            foreach (MapConnection connection in graph.Connections)
            {
                if (connection.Type == ConnectionType.Shortcut)
                {
                    m.Shortcuts++;
                    if (connection.OneWay) m.OneWayShortcuts++;
                }
                else plainLinks++;

                if (connection.IsGate)
                {
                    if (connection.Type == ConnectionType.Locked) m.Locked++;
                    else m.Secret++;
                    m.GateMinDepth = Mathf.Min(m.GateMinDepth, Mathf.Max(0, Mathf.Min(analysis.Depth(connection.A), analysis.Depth(connection.B))));
                    if (connection.Type == ConnectionType.Locked && connection.Lock == MapLockKind.Terminals)
                    {
                        m.TerminalLocks++;
                        m.TerminalCounts.Add(connection.KeyNodeIds.Count);
                    }
                }

                Vector2Int gap = cells[connection.A] - cells[connection.B];
                if (Mathf.Abs(gap.x) + Mathf.Abs(gap.y) == 1)
                {
                    m.DirectEligible++;
                    if (connection.Direct) m.Direct++;
                }
            }
            m.Loops = Mathf.Max(0, plainLinks - (reachable - 1));
        }

        public static void CollectTypes(MapGraph graph, MapGraphAnalysis analysis, MapMeasures m, List<RoomInstance> instances,
                                         HashSet<MapNodeType> adjacent, Dictionary<MapNodeType, int> closest)
        {
            var mine = new List<MapNode>();
            foreach (MapNode node in graph.Nodes)
            {
                if (node.Type.IsStructural() || !analysis.IsReachable(node.Id)) continue;

                mine.Add(node);
                m.TypeCounts.TryGetValue(node.Type, out int count);
                m.TypeCounts[node.Type] = count + 1;
                bool onPath = analysis.IsOnMainPath(node.Id);
                instances.Add(new RoomInstance(node.Type, onPath, analysis.Progress(node.Id), !onPath && graph.Degree(node.Id) == 1));
            }

            foreach (MapNode node in mine)
                foreach (KeyValuePair<int, int> reached in MapGraphSearch.Distances(graph, node.Id, includeShortcuts: true))
                {
                    if (reached.Value == 0 || !graph.TryGetNode(reached.Key, out MapNode other) || other.Type != node.Type) continue;
                    if (reached.Value == 1) adjacent.Add(node.Type);
                    closest[node.Type] = closest.TryGetValue(node.Type, out int known) ? Mathf.Min(known, reached.Value) : reached.Value;
                }
        }

        // Returns how many links join two categorised rooms.
        public static int CollectCategories(MapGraph graph, Dictionary<RoomCategory, int> categories,
                                             Dictionary<(RoomCategory, RoomCategory), int> pairs)
        {
            foreach (MapNode node in graph.Nodes)
                if (node.Category != RoomCategory.None)
                {
                    categories.TryGetValue(node.Category, out int count);
                    categories[node.Category] = count + 1;
                }

            int links = 0;
            foreach (MapConnection connection in graph.Connections)
            {
                if (!graph.TryGetNode(connection.A, out MapNode a) || !graph.TryGetNode(connection.B, out MapNode b)) continue;
                if (a.Category == RoomCategory.None || b.Category == RoomCategory.None) continue;

                links++;
                var key = PairKey(a.Category, b.Category);
                pairs.TryGetValue(key, out int count);
                pairs[key] = count + 1;
            }
            return links;
        }

        private static (RoomCategory, RoomCategory) PairKey(RoomCategory a, RoomCategory b) => a <= b ? (a, b) : (b, a);
    }
}
