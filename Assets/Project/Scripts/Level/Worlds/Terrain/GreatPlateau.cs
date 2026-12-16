using System.Collections.Generic;
using UnityEngine;
using CGD.Core;

namespace CGD.Level
{
    // Whether a highland room has a great plateau, a square of flat ground wide enough for a castle
    // (the set's Grounds features), and which site it takes. Rolled by chance from a stream of its
    // own, so rooms without one are built as they would be without it.
    internal sealed class GreatPlateau
    {
        // Tiles a site may move, either way, to make room for the plateau.
        private const int Shift = 4;

        private readonly FeatureSet _features;
        private readonly HighlandFlow _flow;
        private readonly float _chance;
        private readonly int _halfWidth;
        private readonly int _plateauRadius;
        private readonly int _doorRadius;
        private readonly int _loops;

        // `halfWidth`: tiles from the plateau's centre each way. `plateauRadius`, `doorRadius`,
        // `loops`: the rule's, for what the plateau must clear.
        public GreatPlateau(FeatureSet features, HighlandFlow flow, float chance, int halfWidth, int plateauRadius, int doorRadius, int loops)
        {
            _features      = features;
            _flow          = flow;
            _chance        = chance;
            _halfWidth     = halfWidth;
            _plateauRadius = plateauRadius;
            _doorRadius    = doorRadius;
            _loops         = loops;
        }

        // The site, or -1 for none: the farthest from the way in that has room for its square within
        // Shift tiles of where it stands, moved there. The square stands two tiles inside the walls,
        // clear of the doorways' ground and off what every site keeps clear (the doorways' fronts,
        // the centre spot). The sites near enough to crowd it are left out of `skeleton`.
        public int Choose(ref HighlandSkeleton skeleton, RoomStructure structure, Vector2 wayIn, RandomStream random)
        {
            if (_chance <= 0f || _features == null || !_features.Builds(SiteSlot.Grounds)) return -1;
            if (!random.Fork("great plateau").Chance(_chance)) return -1;

            foreach (int site in Order(skeleton, wayIn))
            {
                if (!TryCentre(structure, skeleton.SiteAt(site), out Vector2Int centre)) continue;
                HighlandSkeleton cleared = skeleton.ClearedRound(site, centre, _halfWidth + _plateauRadius + 2, _loops, out int kept);
                if (!OpensBeforeIt(cleared, kept, wayIn)) continue;
                skeleton = cleared;
                return kept;
            }
            return -1;
        }

        // The sites it is tried on, in turn. Without a flow, the farthest from the way in first.
        // With one, the site at the stronghold's rank first, then the others outward from it, the
        // farther of two as far from it first; never the nearest site while there are others.
        private List<int> Order(HighlandSkeleton skeleton, Vector2 wayIn)
        {
            if (!_flow.Exists)
            {
                var order = new List<int>(skeleton.SiteCount);
                for (int site = 0; site < skeleton.SiteCount; site++) order.Add(site);
                order.Sort((a, b) => (skeleton.SiteAt(b) - wayIn).sqrMagnitude.CompareTo((skeleton.SiteAt(a) - wayIn).sqrMagnitude));
                return order;
            }

            List<int> ranked = HighlandFlow.Ranked(skeleton, wayIn);
            int strongRank = _flow.StrongholdRank(ranked.Count);
            var byRank = new List<int>(ranked.Count);
            for (int rank = 0; rank < ranked.Count; rank++)
                if (rank > 0 || ranked.Count == 1) byRank.Add(rank);
            byRank.Sort((a, b) =>
            {
                int byGap = Mathf.Abs(a - strongRank).CompareTo(Mathf.Abs(b - strongRank));
                return byGap != 0 ? byGap : b.CompareTo(a);
            });
            return byRank.ConvertAll(rank => ranked[rank]);
        }

        // Whether the walk still opens on the beats before the stronghold with the plateau at
        // `great`: with a flow that has beats before it, a site is left nearer the way in. Always without one.
        private bool OpensBeforeIt(HighlandSkeleton skeleton, int great, Vector2 wayIn) =>
            _flow.StrongholdBeat <= 0 || HighlandFlow.Ranked(skeleton, wayIn).IndexOf(great) > 0;

        // The open tile nearest `site` (within Shift tiles, either way) whose square has room.
        private bool TryCentre(RoomStructure structure, Vector2Int site, out Vector2Int centre)
        {
            for (int reach = 0; reach <= Shift; reach++)
                for (int y = site.y - reach; y <= site.y + reach; y++)
                    for (int x = site.x - reach; x <= site.x + reach; x++)
                    {
                        if (Mathf.Max(Mathf.Abs(x - site.x), Mathf.Abs(y - site.y)) != reach) continue;
                        centre = new Vector2Int(x, y);
                        if (structure.IsOpen(centre) && Fits(structure, centre)) return true;
                    }
            centre = default;
            return false;
        }

        private bool Fits(RoomStructure structure, Vector2Int centre)
        {
            RectInt bounds = structure.Footprint.Bounds, square = WorldSite.SquareAround(centre, _halfWidth);
            if (square.xMin < bounds.xMin + 2 || square.yMin < bounds.yMin + 2 || square.xMax > bounds.xMax - 2 || square.yMax > bounds.yMax - 2) return false;
            return !NearAny(structure.Entrances, centre, _halfWidth + _doorRadius + 2) && !KeepsOut(structure, square);
        }

        private static bool KeepsOut(RoomStructure structure, RectInt square)
        {
            foreach (Vector2Int tile in square.allPositionsWithin)
                if (structure.Has(tile, WorldSite.KeepOut)) return true;
            return false;
        }

        private static bool NearAny(IReadOnlyList<Vector2Int> tiles, Vector2Int centre, int reach)
        {
            foreach (Vector2Int tile in tiles)
                if (Mathf.Max(Mathf.Abs(tile.x - centre.x), Mathf.Abs(tile.y - centre.y)) <= reach) return true;
            return false;
        }
    }
}
