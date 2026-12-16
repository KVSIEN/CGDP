using UnityEngine;

namespace CGD.Map
{
    // Puts a locked node from the previous map back: the closest free room on the same
    // path (any path when none is left), by how far along the run it was.
    internal sealed class MapPinPlacer
    {
        private readonly MapGenerationContext _context;
        private readonly MapTypeLedger        _ledger;

        public MapPinPlacer(MapGenerationContext context, MapTypeLedger ledger)
        {
            _context = context;
            _ledger  = ledger;
        }

        // Node id the pin landed on, or MapGenerationResult.PinNotPlaced.
        public int Place(MapNodePin pin)
        {
            MapGraph graph = _context.Graph;
            if (pin.Type.IsStructural())
                return graph.FindFirst(pin.Type)?.Id ?? MapGenerationResult.PinNotPlaced;

            MapSlot best = ClosestFreeSlot(pin, requireSamePath: true) ?? ClosestFreeSlot(pin, requireSamePath: false);
            if (best == null)
            {
                _context.Warnings.Add($"No room left for locked {pin.Type} node.");
                return MapGenerationResult.PinNotPlaced;
            }

            _ledger.Set(best, pin.Type);
            if (graph.TryGetNode(best.NodeId, out MapNode pinned))
            {
                pinned.Category    = pin.Category;
                pinned.Place       = pin.Place;
                pinned.Layout      = pin.Layout;
                pinned.Form        = pin.Form;
                pinned.FormSetting = pin.Setting;
            }
            return best.NodeId;
        }

        private MapSlot ClosestFreeSlot(MapNodePin pin, bool requireSamePath)
        {
            MapSlot best = null;
            float bestDistance = float.MaxValue;

            foreach (MapSlot slot in _context.Slots)
            {
                if (_ledger.IsAssigned(slot.NodeId)) continue;
                if (requireSamePath && slot.OnMainPath != pin.OnMainPath) continue;

                float distance = Mathf.Abs(slot.Progress - pin.Progress);
                if (distance >= bestDistance) continue;

                best = slot;
                bestDistance = distance;
            }
            return best;
        }
    }
}
