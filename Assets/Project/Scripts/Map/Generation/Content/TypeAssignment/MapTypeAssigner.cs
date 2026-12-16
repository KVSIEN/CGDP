using System.Collections.Generic;
using CGD.Core;

namespace CGD.Map
{
    // Decides what each room is, in four passes:
    //   1. pins — locked nodes from the previous map claim the closest matching room
    //   2. guaranteed rooms — before the Boss, behind every gate, then depth windows, as
    //      the content lists them
    //   3. minimums — each rule gets its Min rooms, dead ends first when it prefers them,
    //      most constrained rule first
    //   4. fill — remaining rooms roll a weighted rule that still has room under its Max, and a
    //      fight where another calm room would string more calm rooms together on the main
    //      path than the pacing allows (pins, guarantees and minimums never wait on that)
    // A rule is only offered rooms matching its placement, depth, adjacency and spacing
    // limits and the content's pacing; rules that want space prefer rooms with an empty
    // grid cell beside them. Counts, weights and limits come through the run's modifiers
    // (MapRunTuning). Guaranteed rooms count toward their type's rule and never exceed its Max.
    internal class MapTypeAssigner
    {
        // Weight multipliers when filling: PreferDeadEnds rules at a dead end, WantsSpace
        // rules at a room with free cells around it.
        private const float DeadEndWeightMultiplier = 4f;
        private const float SpaceWeightMultiplier   = 3f;

        private readonly MapGenerationContext _context;
        private readonly RandomStream         _random;
        private readonly MapTypeLedger        _ledger;
        private readonly MapPlacementLimits   _limits;
        private readonly MapPinPlacer         _pins;
        private readonly MapGuaranteePlacer   _guarantees;
        private readonly List<MapSlot>        _candidates = new();

        public MapTypeAssigner(MapGenerationContext context)
        {
            _context    = context;
            _random     = context.StreamFor(MapGenerator.TypesLayer);
            _ledger     = new MapTypeLedger(context);
            _limits     = new MapPlacementLimits(context, _ledger);
            _pins       = new MapPinPlacer(context, _ledger);
            _guarantees = new MapGuaranteePlacer(context, _ledger, _limits, _random);
        }

        // Node id each pin landed on, or MapGenerationResult.PinNotPlaced.
        public List<int> PinnedNodeIds { get; } = new();

        private MapContentSettings Content => _context.Content;
        private MapRunTuning       Tuning  => _context.Tuning;
        private MapPacingSettings  Pacing  => Content.Pacing;

        public void Assign(IReadOnlyList<MapNodePin> pins)
        {
            foreach (MapNodePin pin in pins)
                PinnedNodeIds.Add(_pins.Place(pin));

            _guarantees.Place(MapGuaranteeSpot.BeforeBoss);
            _guarantees.Place(MapGuaranteeSpot.BehindEveryGate);
            _guarantees.Place(MapGuaranteeSpot.WithinDepth);

            PlaceMinimums();

            FillRemaining();
        }

        // --- Minimums and fill ----------------------------------------------------------

        // Most-constrained first: each step serves the rule with the fewest free rooms
        // left, so broad rules like Combat can't take the only rooms a narrow rule (a
        // branch-only Treasure) could use.
        private void PlaceMinimums()
        {
            var pending = new List<MapNodeTypeRule>();
            foreach (MapNodeTypeRule rule in Content.NodeRules)
                if (!rule.Type.IsStructural())
                    pending.Add(rule);

            while (true)
            {
                pending.RemoveAll(r => _ledger.CountOf(r.Type) >= Tuning.Min(r));
                if (pending.Count == 0) return;

                MapNodeTypeRule rule = MostConstrained(pending, out int candidateCount);
                if (candidateCount == 0)
                {
                    _context.Warnings.Add($"{rule.Type}: placed {_ledger.CountOf(rule.Type)} of minimum {Tuning.Min(rule)} — no room matches its placement rules.");
                    pending.Remove(rule);
                    continue;
                }

                CollectCandidates(rule, deadEndsOnly: rule.PreferDeadEnds);
                if (_candidates.Count == 0)
                    CollectCandidates(rule, deadEndsOnly: false);
                if (rule.WantsSpace && _candidates.Exists(s => s.FreeNeighbors > 0))
                    _candidates.RemoveAll(s => s.FreeNeighbors == 0);

                _ledger.Set(_random.Pick(_candidates), rule.Type);
            }
        }

        private MapNodeTypeRule MostConstrained(List<MapNodeTypeRule> rules, out int candidateCount)
        {
            MapNodeTypeRule best = null;
            candidateCount = int.MaxValue;

            foreach (MapNodeTypeRule rule in rules)
            {
                CollectCandidates(rule, deadEndsOnly: false);
                if (_candidates.Count >= candidateCount) continue;

                best = rule;
                candidateCount = _candidates.Count;
            }
            return best;
        }

        private void CollectCandidates(MapNodeTypeRule rule, bool deadEndsOnly)
        {
            _candidates.Clear();
            foreach (MapSlot slot in _context.Slots)
            {
                if (deadEndsOnly && !slot.IsDeadEnd) continue;
                if (_limits.CanPlace(rule, slot)) _candidates.Add(slot);
            }
        }

        // Visits free rooms in random order so earlier ids don't soak up the rarer types.
        private void FillRemaining()
        {
            _candidates.Clear();
            foreach (MapSlot slot in _context.Slots)
                if (!_ledger.IsAssigned(slot.NodeId))
                    _candidates.Add(slot);

            _random.Shuffle(_candidates);

            foreach (MapSlot slot in _candidates)
                _ledger.Set(slot, RollType(slot));
        }

        private MapNodeType RollType(MapSlot slot)
        {
            float total = 0f;
            foreach (MapNodeTypeRule rule in Content.NodeRules)
                total += FillWeight(rule, slot);

            if (total <= 0f) return FallbackType(slot);

            float roll = _random.Value * total;
            foreach (MapNodeTypeRule rule in Content.NodeRules)
            {
                roll -= FillWeight(rule, slot);
                if (roll < 0f) return rule.Type;
            }
            return FallbackType(slot);
        }

        // No rule can take the room: the fill type, or a calm type when a fight here would
        // break the pacing — the rest type first, then any calm rule that allows this room
        // and has room under its Max. Only when none does is the rest type forced in.
        private MapNodeType FallbackType(MapSlot slot)
        {
            bool calmAllowed = _limits.CalmAllows(slot);
            if (_limits.PacingAllows(Content.FillType, slot) && (calmAllowed || Content.FillType.IsFight())) return Content.FillType;
            if (!calmAllowed)
                foreach (MapNodeTypeRule rule in Content.NodeRules)
                    if (rule.Type.IsFight() && _ledger.HasRoomFor(rule.Type) && _limits.CanPlace(rule, slot))
                        return rule.Type;
            if (CanFallBackTo(Pacing.RestType, slot)) return Pacing.RestType;

            foreach (MapNodeTypeRule rule in Content.NodeRules)
                if (!rule.Type.IsFight() && CanFallBackTo(rule.Type, slot))
                    return rule.Type;

            _context.Warnings.Add($"#{slot.NodeId} is a {Pacing.RestType} over its rule's limits: no calm room fits there and a fight would break the pacing.");
            return Pacing.RestType;
        }

        private bool CanFallBackTo(MapNodeType type, MapSlot slot)
        {
            if (type.IsStructural() || !_ledger.HasRoomFor(type)) return false;
            MapNodeTypeRule rule = Content.GetRule(type);
            return rule == null || _limits.CanPlace(rule, slot);
        }

        private float FillWeight(MapNodeTypeRule rule, MapSlot slot)
        {
            if (_ledger.CountOf(rule.Type) >= Tuning.Max(rule) || !_limits.CanPlace(rule, slot)) return 0f;
            if (!rule.Type.IsFight() && !_limits.CalmAllows(slot)) return 0f;

            float weight = Tuning.Weight(rule);
            if (rule.PreferDeadEnds && slot.IsDeadEnd)       weight *= DeadEndWeightMultiplier;
            if (rule.WantsSpace && slot.FreeNeighbors > 0)   weight *= SpaceWeightMultiplier;
            return weight;
        }
    }
}
