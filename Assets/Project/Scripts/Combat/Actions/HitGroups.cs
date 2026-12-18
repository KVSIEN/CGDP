using System.Collections.Generic;

namespace CGD.Combat
{
    // Several hit volumes of one attack that strike as one, the way fighting games resolve a
    // move's hitboxes: a target several of a group's volumes touch on the same tick takes only
    // the highest-priority one (the first offered on a tie), and each group strikes a target
    // once per timeline. So a hammer's head and its shaft, or a blade's sweet spot and the rest
    // of it, can be separate events without the shaft landing first and the head never counting.
    // Events in no group (0) hit straight away with their own dedup and never come here.
    // Grouped hits land once every event has ticked, so an event later on the same frame that
    // acts on what was struck (an If Hit push) sees them from the next frame.
    public sealed class HitGroups
    {
        private readonly List<OfferedHit> _offers  = new();
        private readonly List<OfferedHit> _winners = new();
        // (group, target) → its offer this tick.
        private readonly Dictionary<(int, IDamageable), int> _offerOf = new();
        private readonly HashSet<(int, IDamageable)> _struck = new();

        public bool HasOffers => _offers.Count > 0;

        public bool HasStruck(int group, IDamageable target) => _struck.Contains((group, target));

        public void Offer(in OfferedHit hit)
        {
            var key = (hit.Group, hit.Target);
            if (_struck.Contains(key)) return;

            if (_offerOf.TryGetValue(key, out int index))
            {
                if (hit.Priority > _offers[index].Priority) _offers[index] = hit;
                return;
            }
            _offerOf.Add(key, _offers.Count);
            _offers.Add(hit);
        }

        // This tick's winning hits, in the order their targets were first offered, each now
        // counted as struck by its group. The list is reused: apply it before the next tick.
        public IReadOnlyList<OfferedHit> TakeWinners()
        {
            _winners.Clear();
            foreach (OfferedHit hit in _offers)
            {
                _winners.Add(hit);
                _struck.Add((hit.Group, hit.Target));
            }
            _offers.Clear();
            _offerOf.Clear();
            return _winners;
        }

        public void Clear()
        {
            _offers.Clear();
            _offerOf.Clear();
            _winners.Clear();
            _struck.Clear();
        }
    }
}
