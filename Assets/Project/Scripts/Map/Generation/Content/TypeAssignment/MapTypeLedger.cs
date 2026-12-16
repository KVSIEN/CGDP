using System.Collections.Generic;

namespace CGD.Map
{
    // What the type assignment has settled so far: which rooms hold a type and how many of
    // each type exist. Structural rooms (Start, Exit, Boss) count as settled from the start.
    internal sealed class MapTypeLedger
    {
        private readonly MapGenerationContext         _context;
        private readonly HashSet<int>                 _assigned = new();
        private readonly Dictionary<MapNodeType, int> _counts   = new();

        public MapTypeLedger(MapGenerationContext context)
        {
            _context = context;
            foreach (MapSlot slot in context.Slots)
                if (slot.IsStructural)
                    _assigned.Add(slot.NodeId);
        }

        public bool IsAssigned(int nodeId) => _assigned.Contains(nodeId);

        public MapNodeType? TypeAt(int nodeId) =>
            _assigned.Contains(nodeId) && _context.Graph.TryGetNode(nodeId, out MapNode node) ? node.Type : null;

        public int CountOf(MapNodeType type) => _counts.TryGetValue(type, out int count) ? count : 0;

        // Whether the type's rule still has room under its Max (a type without a rule is unlimited).
        public bool HasRoomFor(MapNodeType type) =>
            _context.Tuning.HasRoomFor(_context.Content, type, CountOf(type));

        public void Set(MapSlot slot, MapNodeType type)
        {
            if (_context.Graph.TryGetNode(slot.NodeId, out MapNode node))
                node.Type = type;

            _assigned.Add(slot.NodeId);
            _counts[type] = CountOf(type) + 1;
        }
    }
}
