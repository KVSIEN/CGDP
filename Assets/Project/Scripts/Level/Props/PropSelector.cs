using System.Collections.Generic;
using UnityEngine;
using CGD.Core;

namespace CGD.Level
{
    // Picks which candidate spot a placement tries next, by its PropSelection: anywhere,
    // spread out, in patches, in a row, across the longest open sightline, in view of the
    // way in, packed outward from the middle, or on the sneak route's longest open stretch.
    // Candidates that have stopped being placeable are dropped from the pool on the way.
    internal sealed class PropSelector
    {
        // Spread looks at this many candidates per pick and takes the one farthest from the rest.
        private const int SpreadSamples = 8;
        // Cluster looks at this many and takes the one nearest the rest, and now and then starts a new patch.
        private const int ClusterSamples = 12;
        private const float NewPatchChance = 0.12f;
        // For Line, a step across the room costs this many steps along it, so a row fills before another starts.
        private const float LineAcrossWeight = 6f;
        // Cover only goes where it breaks an open stretch at least this many tiles long.
        private const int CoverMinRun = 4;

        // A solid Bridge piece standing on the route itself, rather than beside it, counts as this
        // much farther (squared tiles) from the stretch's middle: the route is walked round it.
        private const float BridgeOnRouteCost = 9f;

        // Showcase picks among the spots seen from the arrival at least this share as far in as the farthest.
        private const float ShowcaseDepthShare = 0.75f;

        private readonly PropPlacementRules _rules;
        // What a standing eye sees (the arrival's view, for Showcase) and what a crouching one does (for Cover).
        private readonly SightlineMap _sight;
        private readonly SightlineMap _coverSight;
        // Cover seeks the longest crouched sightline in any direction when this is given (IsovistUse.Cover), else the longest run.
        private readonly RoomVisibility _visibility;
        private readonly RandomStream _random;
        private readonly RectInt _bounds;
        private readonly RoomStructure _structure;
        // Everything placed so far: Bridge reads the concealment among it.
        private readonly IReadOnlyList<PlannedProp> _planned;
        // The middle of everything placed, for Spread.
        private readonly List<Vector2> _centres = new();
        // Made on the first Showcase: few placements use it.
        private ArrivalSight _arrivalSight;

        // `coverVisibility`: what a crouching eye sees in every direction, for Cover (IsovistUse.Cover).
        public PropSelector(PropPlacementRules rules, SightlineMap sight, SightlineMap coverSight, RandomStream random,
                            RoomStructure structure, IReadOnlyList<PlannedProp> planned, RoomVisibility coverVisibility = null)
        {
            _planned   = planned;
            _rules     = rules;
            _sight     = sight;
            _coverSight = coverSight;
            _visibility = coverVisibility;
            _random    = random;
            _structure = structure;
            _bounds    = structure.Footprint.Bounds;
        }

        public void NotePlaced(Vector2 centre) => _centres.Add(centre);

        // The index of the candidate to try next, or -1 when none is left. Candidates that stopped
        // being placeable are dropped on the way (floor only ever gets taken, never freed).
        internal int Select(RoomPropPlacement placement, List<PropCandidate> pool, List<RectInt> own) => placement.Selection switch
        {
            PropSelection.Spread => SelectSpread(placement, pool, own),
            PropSelection.Cover  => SelectCover(placement, pool, own),
            PropSelection.Cluster => SelectCluster(placement, pool, own),
            PropSelection.Line   => SelectLine(placement, pool, own),
            PropSelection.Showcase => SelectShowcase(placement, pool, own),
            PropSelection.Centred => SelectCentred(placement, pool, own),
            PropSelection.Bridge => SelectBridge(placement, pool, own),
            _                    => SelectRandom(placement, pool, own),
        };

        // The free spot nearest the room's middle, or what the placement stands Near: each pick
        // grows the same block outward, so a count fills rows and columns with no gaps instead
        // of scattering. Equally near spots are taken in the shuffled pool's order.
        private int SelectCentred(RoomPropPlacement placement, List<PropCandidate> pool, List<RectInt> own)
        {
            DropUnplaceable(placement, pool, own);

            int best = -1;
            float bestDistance = float.MaxValue;
            for (int i = 0; i < pool.Count; i++)
            {
                if (!_rules.Eligible(pool[i], placement)) continue;

                float distance = _rules.FocusDistance(pool[i].Rect, placement);
                if (distance >= bestDistance - 0.001f) continue;
                best = i;
                bestDistance = distance;
            }
            return best;
        }

        // A spot seen from the doorway a player arrives by, toward the far end: of those seen,
        // one at random from the deepest quarter, so the room's landmark is the first thing in
        // view without always taking the same corner. Nothing seen (or no arrival): anywhere.
        private int SelectShowcase(RoomPropPlacement placement, List<PropCandidate> pool, List<RectInt> own)
        {
            if (!_structure.Arrival.HasValue) return SelectRandom(placement, pool, own);

            DropUnplaceable(placement, pool, own);
            _arrivalSight ??= new ArrivalSight(_structure, _sight.Blocking);
            Vector2 arrival = _structure.Arrival.Value + Vector2.one * 0.5f;

            var seen = new List<int>();
            float deepest = 0f;
            for (int i = 0; i < pool.Count; i++)
            {
                if (!_rules.Eligible(pool[i], placement) || !_arrivalSight.Sees(pool[i].Rect)) continue;
                seen.Add(i);
                deepest = Mathf.Max(deepest, Vector2.Distance(pool[i].Rect.center, arrival));
            }
            if (seen.Count == 0) return SelectRandom(placement, pool, own);

            var deep = new List<int>();
            foreach (int i in seen)
                if (Vector2.Distance(pool[i].Rect.center, arrival) >= deepest * ShowcaseDepthShare) deep.Add(i);
            return deep[_random.Range(0, deep.Count)];
        }

        // The pool is shuffled, so its last usable entry is a random one.
        private int SelectRandom(RoomPropPlacement placement, List<PropCandidate> pool, List<RectInt> own)
        {
            for (int i = pool.Count - 1; i >= 0; i--)
            {
                if (!_rules.Placeable(pool[i], placement, own)) pool.RemoveAt(i);
                else if (_rules.Eligible(pool[i], placement)) return i;
            }
            return -1;
        }

        // Mitchell's best candidate: of a few random candidates, the one farthest from every prop
        // already placed — an approximation of blue noise that is cheap and never clumps.
        private int SelectSpread(RoomPropPlacement placement, List<PropCandidate> pool, List<RectInt> own)
        {
            int best = -1;
            float bestDistance = -1f;
            int seen = 0;
            for (int i = pool.Count - 1; i >= 0 && seen < SpreadSamples; i--)
            {
                if (!_rules.Placeable(pool[i], placement, own))
                {
                    pool.RemoveAt(i);
                    if (best > i) best--;
                    continue;
                }
                if (!_rules.Eligible(pool[i], placement)) continue;

                seen++;
                float distance = DistanceToPlaced(pool[i].Rect.center, placement, own);
                if (distance <= bestDistance) continue;
                best = i;
                bestDistance = distance;
            }
            return best;
        }

        // Of a few random candidates, the one nearest what this placement has already put down, so
        // props gather in patches; the odd one starts a new patch elsewhere.
        private int SelectCluster(RoomPropPlacement placement, List<PropCandidate> pool, List<RectInt> own)
        {
            if (own.Count == 0 || _random.Chance(NewPatchChance)) return SelectRandom(placement, pool, own);

            int best = -1;
            float bestDistance = float.MaxValue;
            int seen = 0;
            for (int i = pool.Count - 1; i >= 0 && seen < ClusterSamples; i--)
            {
                if (!_rules.Placeable(pool[i], placement, own))
                {
                    pool.RemoveAt(i);
                    if (best > i) best--;
                    continue;
                }
                if (!_rules.Eligible(pool[i], placement)) continue;

                seen++;
                float distance = DistanceToOwn(pool[i].Rect.center, own);
                if (distance >= bestDistance) continue;
                best = i;
                bestDistance = distance;
            }
            return best;
        }

        // The candidate that carries on the row already started: the nearest to what is placed,
        // counting a step across the room as dearer than one along it. The first one goes anywhere.
        private int SelectLine(RoomPropPlacement placement, List<PropCandidate> pool, List<RectInt> own)
        {
            if (own.Count == 0) return SelectRandom(placement, pool, own);

            DropUnplaceable(placement, pool, own);

            int best = -1;
            float bestCost = float.MaxValue;
            for (int i = pool.Count - 1; i >= 0; i--)
            {
                if (!_rules.Eligible(pool[i], placement)) continue;

                float cost = LineCost(pool[i].Rect.center, own);
                if (cost >= bestCost) continue;
                best = i;
                bestCost = cost;
            }
            return best;
        }

        // Keeps the pool's order (it was shuffled) and allocates nothing.
        private void DropUnplaceable(RoomPropPlacement placement, List<PropCandidate> pool, List<RectInt> own)
        {
            int kept = 0;
            for (int i = 0; i < pool.Count; i++)
                if (_rules.Placeable(pool[i], placement, own)) pool[kept++] = pool[i];
            pool.RemoveRange(kept, pool.Count - kept);
        }

        private float LineCost(Vector2 point, List<RectInt> own)
        {
            bool wide = _bounds.width >= _bounds.height;
            float nearest = float.MaxValue;
            foreach (RectInt rect in own)
            {
                Vector2 apart = rect.center - point;
                float along  = Mathf.Abs(wide ? apart.x : apart.y);
                float across = Mathf.Abs(wide ? apart.y : apart.x);
                nearest = Mathf.Min(nearest, along + LineAcrossWeight * across);
            }
            return nearest;
        }

        // The candidate that hides the middle of the longest open stretch on the room's sneak route
        // (RoomStealthRoute): a decoration (a patch of grass, a shadow) lying on it, anything solid
        // standing beside it, off the route itself where it can. Each pick reads the route again,
        // so a count chains hiding spots down the route instead of piling them on one gap. A room
        // with no route, or none left open, gets cover across its longest lane (a decoration: spread out).
        private int SelectBridge(RoomPropPlacement placement, List<PropCandidate> pool, List<RectInt> own)
        {
            RoomStealthRoute route = RoomStealthRoute.Find(_structure, RoomTraitMeasure.ConcealedFloor(_structure, _planned));
            if (route == null || route.Gap == 0 || route.WorstStretch.Count == 0) return BridgeFallback(placement, pool, own);

            DropUnplaceable(placement, pool, own);
            IReadOnlyList<Vector2Int> stretch = route.WorstStretch;
            Vector2 middle = (Vector2)stretch[stretch.Count / 2] + Vector2.one * 0.5f;
            var onRoute = new HashSet<Vector2Int>(route.Path);

            int best = -1;
            float bestCost = float.MaxValue;
            for (int i = 0; i < pool.Count; i++)
            {
                if (!_rules.Eligible(pool[i], placement)) continue;

                RectInt rect = pool[i].Rect;
                if (!Bridges(rect, stretch, placement.Decor)) continue;

                float cost = (rect.center - middle).sqrMagnitude;
                if (!placement.Decor && Overlaps(rect, onRoute)) cost += BridgeOnRouteCost;
                if (cost >= bestCost) continue;
                best = i;
                bestCost = cost;
            }
            return best >= 0 ? best : BridgeFallback(placement, pool, own);
        }

        private int BridgeFallback(RoomPropPlacement placement, List<PropCandidate> pool, List<RectInt> own) =>
            placement.Decor ? SelectSpread(placement, pool, own) : SelectCover(placement, pool, own);

        // Whether a prop on `rect` hides a tile of the stretch: lying on it (a decoration) or
        // standing beside it, a step away along a row or column (anything solid).
        private static bool Bridges(RectInt rect, IReadOnlyList<Vector2Int> stretch, bool decor)
        {
            foreach (Vector2Int tile in stretch)
            {
                if (decor)
                {
                    if (rect.Contains(tile)) return true;
                    continue;
                }
                int dx = tile.x < rect.xMin ? rect.xMin - tile.x : tile.x >= rect.xMax ? tile.x - rect.xMax + 1 : 0;
                int dy = tile.y < rect.yMin ? rect.yMin - tile.y : tile.y >= rect.yMax ? tile.y - rect.yMax + 1 : 0;
                if (dx + dy == 1) return true;
            }
            return false;
        }

        private static bool Overlaps(RectInt rect, HashSet<Vector2Int> tiles)
        {
            foreach (Vector2Int tile in rect.allPositionsWithin)
                if (tiles.Contains(tile)) return true;
            return false;
        }

        // The candidate on the longest open line of sight for someone crouched, so each piece cuts
        // the room's worst firing lane where nothing yet hides them; stops when nothing is left to break.
        private int SelectCover(RoomPropPlacement placement, List<PropCandidate> pool, List<RectInt> own)
        {
            DropUnplaceable(placement, pool, own);

            int best = -1;
            float bestRun = CoverMinRun - 1;
            for (int i = pool.Count - 1; i >= 0; i--)
            {
                if (!_rules.Eligible(pool[i], placement)) continue;

                float run = LongestSightFrom(pool[i].Rect.min);
                if (run <= bestRun) continue;
                best = i;
                bestRun = run;
            }
            return best;
        }

        // How many tiles long the longest open stretch through a tile is: along its row or column, or in
        // any direction (the line from middle to middle, and the tile it starts on).
        private float LongestSightFrom(Vector2Int tile) =>
            _visibility != null ? _visibility.Reach(tile) + 1f : _coverSight.LongestRun(tile);

        // How far a point is from the nearest prop (squared: only ever compared): of everything in
        // the room for furniture, of this placement's own for decorations (which aren't in the
        // room's list).
        private float DistanceToPlaced(Vector2 point, RoomPropPlacement placement, List<RectInt> own)
        {
            if (placement.Decor) return DistanceToOwn(point, own);

            float nearest = float.MaxValue;
            foreach (Vector2 centre in _centres)
                nearest = Mathf.Min(nearest, (centre - point).sqrMagnitude);
            return nearest;
        }

        private static float DistanceToOwn(Vector2 point, List<RectInt> own)
        {
            float nearest = float.MaxValue;
            foreach (RectInt rect in own)
                nearest = Mathf.Min(nearest, (rect.center - point).sqrMagnitude);
            return nearest;
        }
    }
}
