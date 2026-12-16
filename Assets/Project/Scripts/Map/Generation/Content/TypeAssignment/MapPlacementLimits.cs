using System;
using System.Collections.Generic;

namespace CGD.Map
{
    // Whether a room may take a type right now: its rule's placement, depth, connection,
    // adjacency and spacing limits, and the content's pacing on the main path.
    internal sealed class MapPlacementLimits
    {
        private readonly MapGenerationContext _context;
        private readonly MapTypeLedger        _ledger;
        private readonly List<int>            _neighbors = new();
        private readonly Func<int, bool> _isCalm;
        private readonly Func<int, bool> _isCombat;

        public MapPlacementLimits(MapGenerationContext context, MapTypeLedger ledger)
        {
            _context  = context;
            _ledger   = ledger;
            _isCalm   = IsAssignedCalm;
            _isCombat = IsAssignedCombat;
        }

        private MapGraph          Graph  => _context.Graph;
        private MapPacingSettings Pacing => _context.Content.Pacing;

        public bool CanPlace(MapNodeTypeRule rule, MapSlot slot) =>
            rule.AllowsDepth(slot.Depth, slot.Progress) && CanPlaceIgnoringDepth(rule, rule.Type, slot);

        // `rule` may be null for a type without one: then only the room being free and the
        // pacing matter.
        public bool CanPlaceIgnoringDepth(MapNodeTypeRule rule, MapNodeType type, MapSlot slot)
        {
            if (type.IsStructural() || _ledger.IsAssigned(slot.NodeId)) return false;
            if (!PacingAllows(type, slot)) return false;
            if (rule == null) return true;
            if (!rule.AllowsPlacement(slot.OnMainPath)) return false;
            if (Graph.Degree(slot.NodeId) < rule.MinConnections) return false;
            if (!rule.AllowAdjacentSameType && HasAssignedNeighbor(slot.NodeId, type)) return false;
            return rule.MinSpacing <= 1 || !HasAssignedWithin(slot.NodeId, type, rule.MinSpacing - 1);
        }

        // On the main path: a calm room here strings no more calm rooms together than allowed.
        public bool CalmAllows(MapSlot slot)
        {
            if (slot.MainPathIndex < 0 || Pacing.MaxCalmInARow <= 0) return true;
            return RunThrough(slot.MainPathIndex, _isCalm) <= Pacing.MaxCalmInARow;
        }

        // On the main path: no more fights in a row than allowed (the breather after a tier-3
        // fight is kept by MapTierPainter, which runs once the types are set).
        public bool PacingAllows(MapNodeType type, MapSlot slot)
        {
            if (slot.MainPathIndex < 0 || !type.IsFight() || Pacing.MaxCombatInARow <= 0) return true;
            return RunThrough(slot.MainPathIndex, _isCombat) <= Pacing.MaxCombatInARow;
        }

        // Length of the stretch of main-path rooms matching `counts` that the room at
        // `index` would join, itself included.
        private int RunThrough(int index, Func<int, bool> counts)
        {
            List<int> path = _context.MainPath;
            int run = 1;
            for (int j = index - 1; j >= 0 && counts(path[j]); j--) run++;
            for (int j = index + 1; j < path.Count && counts(path[j]); j++) run++;
            return run;
        }

        // Start, Exit and Boss stand outside the runs: they are where a stretch begins and ends.
        private bool IsAssignedCalm(int nodeId)
        {
            MapNodeType? type = _ledger.TypeAt(nodeId);
            return type.HasValue && !type.Value.IsStructural() && !type.Value.IsFight();
        }

        private bool IsAssignedCombat(int nodeId)
        {
            MapNodeType? type = _ledger.TypeAt(nodeId);
            return type.HasValue && type.Value.IsFight();
        }

        private bool HasAssignedNeighbor(int nodeId, MapNodeType type)
        {
            Graph.GetNeighbors(nodeId, _neighbors);
            foreach (int neighbor in _neighbors)
                if (_ledger.TypeAt(neighbor) == type)
                    return true;
            return false;
        }

        // An assigned room of `type` within `distance` connections.
        private bool HasAssignedWithin(int nodeId, MapNodeType type, int distance)
        {
            foreach (var (id, steps) in MapGraphSearch.Distances(Graph, nodeId, includeShortcuts: true, maxSteps: distance))
                if (steps > 0 && _ledger.TypeAt(id) == type) return true;
            return false;
        }
    }
}
