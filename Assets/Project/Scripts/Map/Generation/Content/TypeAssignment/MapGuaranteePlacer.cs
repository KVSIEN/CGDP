using System.Collections.Generic;
using CGD.Core;

namespace CGD.Map
{
    // The rooms the content guarantees: one before the Boss, one behind every gate, or a
    // count within a depth window. Each follows its type's rule as far as the guarantee allows
    // and counts toward the rule's Max.
    internal sealed class MapGuaranteePlacer
    {
        private readonly MapGenerationContext _context;
        private readonly MapTypeLedger        _ledger;
        private readonly MapPlacementLimits   _limits;
        private readonly RandomStream         _random;
        private readonly List<int>            _neighbors  = new();
        private readonly List<MapSlot>        _candidates = new();

        public MapGuaranteePlacer(MapGenerationContext context, MapTypeLedger ledger, MapPlacementLimits limits, RandomStream random)
        {
            _context = context;
            _ledger  = ledger;
            _limits  = limits;
            _random  = random;
        }

        private MapGraph           Graph   => _context.Graph;
        private MapContentSettings Content => _context.Content;

        public void Place(MapGuaranteeSpot spot)
        {
            foreach (MapGuarantee guarantee in Content.Guarantees)
            {
                if (guarantee == null || !guarantee.IsValid || guarantee.Spot != spot) continue;
                switch (spot)
                {
                    case MapGuaranteeSpot.BeforeBoss:      PlaceBossApproach(guarantee); break;
                    case MapGuaranteeSpot.BehindEveryGate: PlaceGatedRewards(guarantee); break;
                    case MapGuaranteeSpot.WithinDepth:     PlaceWithinDepth(guarantee);  break;
                }
            }
        }

        // The main path room the Boss is entered from. Asking for it is explicit, so it
        // overrides the type rule's depth and placement — but not its maximum, and not a pin.
        private void PlaceBossApproach(MapGuarantee guarantee)
        {
            MapSlot slot = BossApproachSlot();
            if (slot == null || _ledger.IsAssigned(slot.NodeId)) return;

            if (!_ledger.HasRoomFor(guarantee.Type))
            {
                _context.Warnings.Add($"No {guarantee.Type} before the Boss — its rule's maximum is already reached.");
                return;
            }
            _ledger.Set(slot, guarantee.Type);
        }

        private MapSlot BossApproachSlot()
        {
            MapNode boss = Graph.FindFirst(MapNodeType.Boss);
            if (boss == null) return null;

            Graph.GetNeighbors(boss.Id, _neighbors);
            foreach (int id in _neighbors)
            {
                MapSlot slot = _context.GetSlot(id);
                if (slot != null && slot.OnMainPath && !_context.IsBossOrExit(id)) return slot;
            }
            return null;
        }

        // One per gated area, unless a pin already put one there. Dead ends first, so the
        // reward sits at the far end of the area; the rule's limits are followed when any
        // room in the area allows it.
        private void PlaceGatedRewards(MapGuarantee guarantee)
        {
            MapNodeTypeRule rule = Content.GetRule(guarantee.Type);
            foreach (MapGatedArea area in _context.GatedAreas)
            {
                if (AreaHasType(area, guarantee.Type)) continue;
                if (!_ledger.HasRoomFor(guarantee.Type))
                {
                    _context.Warnings.Add($"Not every gated area holds a {guarantee.Type} — its rule's maximum is already reached.");
                    return;
                }

                CollectFreeSlots(area.Rooms, rule);
                if (_candidates.Count == 0) CollectFreeSlots(area.Rooms, null);
                if (_candidates.Count == 0)
                {
                    _context.Warnings.Add($"The area behind the gate at #{area.OutsideId} has no free room for its {guarantee.Type}.");
                    continue;
                }

                if (_candidates.Exists(s => s.IsDeadEnd))
                    _candidates.RemoveAll(s => !s.IsDeadEnd);
                _ledger.Set(_random.Pick(_candidates), guarantee.Type);
            }
        }

        private bool AreaHasType(MapGatedArea area, MapNodeType type)
        {
            foreach (int id in area.Rooms)
                if (_ledger.TypeAt(id) == type)
                    return true;
            return false;
        }

        // Free rooms among `ids` that `rule` allows (any free room when rule is null).
        private void CollectFreeSlots(IReadOnlyList<int> ids, MapNodeTypeRule rule)
        {
            _candidates.Clear();
            foreach (int id in ids)
            {
                MapSlot slot = _context.GetSlot(id);
                if (slot == null || _ledger.IsAssigned(id)) continue;
                if (rule == null || _limits.CanPlace(rule, slot)) _candidates.Add(slot);
            }
        }

        // Count rooms in the window, minus any already there (pinned or gated rewards).
        // Follows the type's rule apart from depth (the window replaces it) and prefers
        // branch rooms, so reaching them can mean leaving the main path.
        private void PlaceWithinDepth(MapGuarantee guarantee)
        {
            IntRange window = guarantee.Depth;
            MapNodeTypeRule rule = Content.GetRule(guarantee.Type);

            for (int placed = CountWithinDepth(guarantee.Type, window); placed < guarantee.Count; placed++)
            {
                if (!_ledger.HasRoomFor(guarantee.Type)) return;

                _candidates.Clear();
                foreach (MapSlot slot in _context.Slots)
                    if (slot.Depth >= window.Min && slot.Depth <= window.Max && _limits.CanPlaceIgnoringDepth(rule, guarantee.Type, slot))
                        _candidates.Add(slot);

                if (_candidates.Exists(s => !s.OnMainPath))
                    _candidates.RemoveAll(s => s.OnMainPath);

                if (_candidates.Count == 0)
                {
                    _context.Warnings.Add($"No room {window.Min}–{window.Max} deep can take guaranteed {guarantee.Type} {placed + 1} of {guarantee.Count}.");
                    return;
                }

                _ledger.Set(_random.Pick(_candidates), guarantee.Type);
            }
        }

        private int CountWithinDepth(MapNodeType type, IntRange window)
        {
            int count = 0;
            foreach (MapSlot slot in _context.Slots)
                if (slot.Depth >= window.Min && slot.Depth <= window.Max && _ledger.TypeAt(slot.NodeId) == type)
                    count++;
            return count;
        }
    }
}
