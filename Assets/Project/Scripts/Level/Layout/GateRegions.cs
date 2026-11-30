using System.Collections.Generic;
using CGD.Map;

namespace CGD.Level
{
    // The stretches of a map the player can walk between without passing a gate: rooms joined by
    // open links (not Locked, Secret or one-way, IsOpen), so two rooms of one region are already a
    // walk apart however the level joins them. A new way between two rooms of one region (a shared
    // stairwell, DeckLinkBuilder) is never a way round a lock.
    internal sealed class GateRegions
    {
        private readonly Dictionary<int, int> _parent = new();

        public GateRegions(MapGraph graph)
        {
            foreach (MapNode node in graph.Nodes) _parent[node.Id] = node.Id;
            foreach (MapConnection connection in graph.Connections)
                if (IsOpen(connection)) Union(connection.A, connection.B);
        }

        public static bool IsOpen(MapConnection connection) => !connection.IsGate && !connection.OneWay;

        public bool Same(int a, int b) => _parent.ContainsKey(a) && _parent.ContainsKey(b) && Find(a) == Find(b);

        private int Find(int id)
        {
            while (_parent[id] != id)
            {
                _parent[id] = _parent[_parent[id]];
                id = _parent[id];
            }
            return id;
        }

        private void Union(int a, int b)
        {
            if (!_parent.ContainsKey(a) || !_parent.ContainsKey(b)) return;
            int rootA = Find(a), rootB = Find(b);
            if (rootA != rootB) _parent[rootB] = rootA;
        }
    }
}
