using System.Collections.Generic;
using UnityEngine;

namespace CGD.Level
{
    // Choosing what goes in a placement: how many, where they may stand and which candidates fit.
    public partial class RoomPropPlanner
    {
        // `own`: what this placement has put down, added to as it goes. A placement that grows
        // with the room tries its largest footprint first, then smaller ones for what is left.
        private int Fill(RoomPropPlacement placement, int count, bool required, ICollection<int> zones, List<RectInt> own)
        {
            int placed = 0;
            foreach (Vector2Int size in _rules.Footprints(placement))
            {
                placed += FillAt(size, placement, count - placed, required, zones, own);
                if (placed >= count || _hitFillCap) break;
            }
            return placed;
        }

        private int FillAt(Vector2Int size, RoomPropPlacement placement, int count, bool required, ICollection<int> zones, List<RectInt> own)
        {
            if (placement.Selection == PropSelection.Flank) return FillFlanks(size, placement, count, required, zones, own);

            List<PropCandidate> pool = _rules.Candidates(placement, size, zones);
            _random.Shuffle(pool);

            int placed = 0;
            while (placed < count)
            {
                if (!required && OverFill(placement, size.x * size.y, zones))
                {
                    _hitFillCap = true;
                    break;
                }

                int index = _selector.Select(placement, pool, own);
                if (index < 0) break;

                PropCandidate chosen = pool[index];
                pool.RemoveAt(index);
                if (!TryPlace(chosen, placement, size, own, zones)) continue;

                placed++;
                if (placed < count && placement.Symmetric && TryPlaceTwin(chosen, placement, size, own, required, zones)) placed++;
            }
            return placed;
        }

        // Pairs either side of what the placement frames (PropFlanks), nearest the way in first,
        // each as close to its anchor as both of the pair fit, until `count` (rounded up to a pair).
        // A pair only goes down whole, so the frame stays symmetric.
        private int FillFlanks(Vector2Int size, RoomPropPlacement placement, int count, bool required, ICollection<int> zones, List<RectInt> own)
        {
            IReadOnlyList<RectInt> keyed = placement.StandsNear && _keyed.TryGetValue(placement.Near, out List<RectInt> rects) ? rects : null;
            int placed = 0;
            foreach (PropFlanks.Anchor anchor in PropFlanks.Anchors(_structure, placement, keyed))
            {
                if (placed >= count) break;
                if (!required && OverFill(placement, 2 * size.x * size.y, zones))
                {
                    _hitFillCap = true;
                    break;
                }

                for (int gap = placement.FlankGap; gap <= placement.FlankGap + PropFlanks.MaxGap; gap++)
                {
                    var (first, second) = PropFlanks.Pair(anchor, size, gap);
                    if (!FlankFits(first, placement, size, zones, own)) continue;
                    var withFirst = new List<RectInt>(own) { first.Rect };
                    if (!FlankFits(second, placement, size, zones, withFirst)) continue;
                    if (!TryPlace(first, placement, size, own, zones)) continue;
                    if (TryPlace(second, placement, size, own, zones)) placed++;
                    placed++;
                    break;
                }
            }
            return placed;
        }

        private bool FlankFits(PropCandidate candidate, RoomPropPlacement placement, Vector2Int size, ICollection<int> zones, List<RectInt> own) =>
            _rules.Suits(candidate, placement, size, checkLattice: false, zones) && _rules.Placeable(candidate, placement, own);

        // The mirror image of a placed prop, if the room has the floor for it.
        private bool TryPlaceTwin(PropCandidate placed, RoomPropPlacement placement, Vector2Int size, List<RectInt> own, bool required,
                                  ICollection<int> zones)
        {
            PropCandidate twin = Mirror(placed);
            if (twin.Rect.Equals(placed.Rect) || (!required && OverFill(placement, size.x * size.y, zones))) return false;
            return _rules.Suits(twin, placement, size, checkLattice: false, zones) && _rules.Placeable(twin, placement, own) && TryPlace(twin, placement, size, own, zones);
        }

        // Across the line down the middle of the room's long side.
        private PropCandidate Mirror(PropCandidate candidate)
        {
            RectInt rect = candidate.Rect;
            if (_bounds.width >= _bounds.height)
            {
                var flipped = new RectInt(rect.xMin, _bounds.yMin + _bounds.yMax - rect.yMax, rect.width, rect.height);
                return new PropCandidate(flipped, candidate.Rotation % 2 == 0 ? (candidate.Rotation + 2) % 4 : candidate.Rotation);
            }
            var turned = new RectInt(_bounds.xMin + _bounds.xMax - rect.xMax, rect.yMin, rect.width, rect.height);
            return new PropCandidate(turned, candidate.Rotation % 2 == 1 ? (candidate.Rotation + 2) % 4 : candidate.Rotation);
        }
    }
}
