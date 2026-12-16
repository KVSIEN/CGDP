using System.Collections.Generic;
using CGD.Core;

namespace CGD.Map
{
    // Puts the run's workbenches out in the map (GDD › Resources by Room Tier): one Workshop
    // in a tier 2 room and one in a tier 3 room, so finding them is what opens the higher
    // recipe tiers. The Workshop's bench takes its room's tier when the level is built.
    //
    // Runs once the tiers are painted. A tier that already has a Workshop keeps it; otherwise
    // a room of that tier becomes one. Only Event and Combat rooms are taken, and never below
    // their rule's minimum, so guarantees and the other room types are left alone. Rooms that
    // keep the Workshop rule's spacing come first, then calm rooms before fights, then fights
    // off the main path before ones on it, then the least intense, so the pacing changes as
    // little as it can. The new Workshop is as calm as one the type rules had placed there.
    // Pinned rooms are never changed. A tier with no room to take is reported as a warning.
    internal class MapWorkbenchPlacer
    {
        private static readonly int[] WorkbenchTiers = { 2, 3 };

        private readonly MapGenerationContext _context;
        private readonly HashSet<int>         _pinned;
        private readonly RandomStream         _random;

        public MapWorkbenchPlacer(MapGenerationContext context, IReadOnlyList<int> pinnedNodeIds)
        {
            _context = context;
            _pinned  = new HashSet<int>(pinnedNodeIds);
            _random  = context.StreamFor(MapGenerator.TiersLayer).Fork("workbenches");
        }

        private MapGraph Graph => _context.Graph;

        public void Place()
        {
            foreach (int tier in WorkbenchTiers)
                if (!HasWorkshop(tier)) PlaceIn(tier);
        }

        private bool HasWorkshop(int tier)
        {
            foreach (MapNode node in Graph.Nodes)
                if (node.Type == MapNodeType.Workshop && node.EffectiveTier == tier) return true;
            return false;
        }

        private void PlaceIn(int tier)
        {
            var candidates = new List<MapSlot>();
            foreach (MapSlot slot in _context.Slots)
                if (CanTake(slot, tier)) candidates.Add(slot);

            if (candidates.Count == 0)
            {
                _context.Warnings.Add($"Workbenches: no tier {tier} room could become a Workshop, so this run has no tier {tier} workbench.");
                return;
            }

            _random.Shuffle(candidates);
            MapSlot best = candidates[0];
            foreach (MapSlot slot in candidates)
                if (Preference(slot) > Preference(best)) best = slot;

            if (Graph.TryGetNode(best.NodeId, out MapNode node)) MakeWorkshop(node, best);
        }

        private void MakeWorkshop(MapNode node, MapSlot slot)
        {
            MapContentSettings content = _context.Content;
            float bonus = content.GetRule(MapNodeType.Workshop)?.IntensityBonus ?? 0f;
            node.Type      = MapNodeType.Workshop;
            node.Intensity = UnityEngine.Mathf.Clamp01(content.BaseIntensity(slot.Progress) + bonus + _context.Tuning.IntensityOffset);
        }

        private bool CanTake(MapSlot slot, int tier)
        {
            if (slot.IsStructural || _pinned.Contains(slot.NodeId)) return false;
            if (!Graph.TryGetNode(slot.NodeId, out MapNode node) || node.EffectiveTier != tier) return false;
            return (node.Type == MapNodeType.Event || node.Type == MapNodeType.Combat) && AboveMinimum(node.Type);
        }

        private bool AboveMinimum(MapNodeType type)
        {
            MapNodeTypeRule rule = _context.Content.GetRule(type);
            return rule == null || Graph.CountOf(type) > _context.Tuning.Min(rule);
        }

        // Higher is better: keeps the Workshop rule's spacing, then calm, then off the main path,
        // then the least intense (worth less than any of the others).
        private float Preference(MapSlot slot)
        {
            Graph.TryGetNode(slot.NodeId, out MapNode node);
            float score = 0.5f * (1f - node.Intensity);
            if (KeepsSpacing(slot.NodeId)) score += 4f;
            if (!node.Type.IsFight())      score += 2f;
            if (!slot.OnMainPath)          score += 1f;
            return score;
        }

        private bool KeepsSpacing(int nodeId)
        {
            MapNodeTypeRule rule = _context.Content.GetRule(MapNodeType.Workshop);
            int spacing = rule != null ? System.Math.Max(rule.MinSpacing, rule.AllowAdjacentSameType ? 0 : 2) : 0;
            if (spacing <= 1) return true;

            foreach (var (id, steps) in MapGraphSearch.Distances(Graph, nodeId, includeShortcuts: true, maxSteps: spacing - 1))
                if (steps > 0 && Graph.TryGetNode(id, out MapNode other) && other.Type == MapNodeType.Workshop)
                    return false;
            return true;
        }
    }
}
