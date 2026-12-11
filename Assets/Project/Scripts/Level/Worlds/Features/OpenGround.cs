using System.Collections.Generic;
using UnityEngine;

namespace CGD.Level
{
    // The open ground a world's builders leave: free floor all of one level, off the routes, the
    // doorways' fronts, the centre spot and anything walled in, handed out as sites (WorldSite)
    // for features to stand on. Squares (Sites) are round sites: a shrine's courtyards, a cave's
    // chambers, a plaza's open corners, the widest first. Strips (Strips) are long narrow areas
    // with a path down them: the middle of a terrace's lane, the longest first and, among equals,
    // the one nearest the room's middle, so what stands there leaves the lane's ends open. Each
    // taken piece and a tile round it are then out of the running. Draws nothing, so the same room
    // always gives the same ground. Handed out one at a time, as they are asked for, so a set
    // that has built all it takes (FeatureSet.BuildOn) leaves the rest of the room unsearched.
    public static class OpenGround
    {
        // What open ground keeps off, besides a site's own keep-out: routes and the floor kept free
        // in front of things, and places walled off as their own.
        private const RoomTileTags Unusable = WorldSite.KeepOut | RoomTileTags.Walkway | RoomTileTags.Access | RoomTileTags.Enclosed;

        // The two ways a strip runs.
        private static readonly Vector2Int[] Along = { Vector2Int.right, Vector2Int.up };

        // Sites of `slot` on the room's open ground, widest first, each `minRadius` to `maxRadius`
        // tiles round its centre, until no more ground that wide is left.
        public static IEnumerable<WorldSite> Sites(RoomStructure structure, SiteSlot slot, int minRadius, int maxRadius)
        {
            var taken = new HashSet<Vector2Int>();
            var built = new List<RectInt>();
            Vector2 wayIn = WorldSite.WayInto(structure);
            while (TryWidest(structure, taken, maxRadius, out Vector2Int centre, out int radius) && radius >= minRadius)
            {
                for (int y = centre.y - radius - 1; y <= centre.y + radius + 1; y++)
                    for (int x = centre.x - radius - 1; x <= centre.x + radius + 1; x++)
                        taken.Add(new Vector2Int(x, y));
                yield return WorldSite.Round(structure, slot, centre, radius, wayIn, built);
            }
        }

        // Area sites of `slot`, `width` tiles across and `minLength` to `maxLength` along, either
        // way round, the longest first (the nearest the room's middle among equals), until no strip
        // that long is left. Each has its path down its middle, from one end to the other.
        public static IEnumerable<WorldSite> Strips(RoomStructure structure, SiteSlot slot, int width, int minLength, int maxLength)
        {
            var taken = new HashSet<Vector2Int>();
            var built = new List<RectInt>();
            Vector2 wayIn = WorldSite.WayInto(structure);
            RectInt bounds = structure.Footprint.Bounds;
            var runs = new int[bounds.width * bounds.height];
            while (TryLongest(structure, taken, width, maxLength, runs, out RectInt strip, out Vector2Int along) && Length(strip, along) >= minLength)
            {
                Vector2Int across = new(along.y, along.x);
                Vector2Int start = strip.min + across * (width / 2);
                var path = new List<Vector2Int>(Length(strip, along));
                for (int i = 0; i < Length(strip, along); i++) path.Add(start + along * i);
                for (int y = strip.yMin - 1; y <= strip.yMax; y++)
                    for (int x = strip.xMin - 1; x <= strip.xMax; x++)
                        taken.Add(new Vector2Int(x, y));
                yield return WorldSite.Area(structure, slot, strip, wayIn, built, path);
            }
        }

        // The longest strip of open ground `width` tiles across from any tile of the footprint,
        // along x or y, as far as `maxLength`; among equals, the one whose middle is nearest the
        // room's. `runs`: scratch, a tile each of the footprint's bounds.
        private static bool TryLongest(RoomStructure structure, HashSet<Vector2Int> taken, int width, int maxLength, int[] runs,
                                       out RectInt strip, out Vector2Int along)
        {
            strip = default;
            along = default;
            int best = 0;
            float bestDistance = float.MaxValue;
            RectInt bounds = structure.Footprint.Bounds;
            Vector2 middle = bounds.center;
            foreach (Vector2Int step in Along)
            {
                CountRuns(structure, taken, step, maxLength, runs);
                var across = new Vector2Int(step.y, step.x);
                foreach (Vector2Int tile in structure.Footprint.Tiles)
                {
                    int length = StripLength(structure, runs, tile, across, width);
                    if (length == 0 || length < best) continue;

                    RectInt rect = step == Vector2Int.right ? new RectInt(tile.x, tile.y, length, width) : new RectInt(tile.x, tile.y, width, length);
                    float distance = (rect.center - middle).sqrMagnitude;
                    if (length == best && distance >= bestDistance) continue;
                    strip = rect;
                    along = step;
                    best = length;
                    bestDistance = distance;
                }
            }
            return best > 0;
        }

        // For every tile, how many open tiles of its level run from it toward `step`, it first, as
        // far as `maxLength`: counted back from the far end, so the room is gone over once.
        private static void CountRuns(RoomStructure structure, HashSet<Vector2Int> taken, Vector2Int step, int maxLength, int[] runs)
        {
            RectInt bounds = structure.Footprint.Bounds;
            for (int y = bounds.yMax - 1; y >= bounds.yMin; y--)
                for (int x = bounds.xMax - 1; x >= bounds.xMin; x--)
                {
                    var tile = new Vector2Int(x, y);
                    int level = structure.LevelOf(tile);
                    if (!IsOpen(structure, taken, tile, level))
                    {
                        runs[RunIndex(bounds, tile)] = 0;
                        continue;
                    }
                    Vector2Int next = tile + step;
                    int onward = bounds.Contains(next) && structure.LevelOf(next) == level ? runs[RunIndex(bounds, next)] : 0;
                    runs[RunIndex(bounds, tile)] = Mathf.Min(maxLength, 1 + onward);
                }
        }

        // How long a strip `width` tiles across from `tile` toward `across` runs: the shortest of
        // their runs, all of one level.
        private static int StripLength(RoomStructure structure, int[] runs, Vector2Int tile, Vector2Int across, int width)
        {
            RectInt bounds = structure.Footprint.Bounds;
            int level = structure.LevelOf(tile);
            int length = runs[RunIndex(bounds, tile)];
            for (int i = 1; i < width && length > 0; i++)
            {
                Vector2Int beside = tile + across * i;
                if (!bounds.Contains(beside) || structure.LevelOf(beside) != level) return 0;
                length = Mathf.Min(length, runs[RunIndex(bounds, beside)]);
            }
            return length;
        }

        private static int RunIndex(RectInt bounds, Vector2Int tile) => (tile.y - bounds.yMin) * bounds.width + (tile.x - bounds.xMin);

        private static int Length(RectInt strip, Vector2Int along) => along == Vector2Int.right ? strip.width : strip.height;

        // The tile with the widest square of open ground round it (the first in the footprint's
        // order among equals), and how many tiles that square reaches from it.
        private static bool TryWidest(RoomStructure structure, HashSet<Vector2Int> taken, int maxRadius, out Vector2Int centre, out int radius)
        {
            centre = default;
            radius = -1;
            foreach (Vector2Int tile in structure.Footprint.Tiles)
            {
                if (!IsOpen(structure, taken, tile, structure.LevelOf(tile))) continue;
                int reach = Reach(structure, taken, tile, maxRadius);
                if (reach <= radius) continue;
                centre = tile;
                radius = reach;
                if (radius == maxRadius) break;
            }
            return radius >= 0;
        }

        // How far round `tile` the square of open ground on its level reaches, up to `maxRadius`.
        private static int Reach(RoomStructure structure, HashSet<Vector2Int> taken, Vector2Int tile, int maxRadius)
        {
            int level = structure.LevelOf(tile);
            for (int r = 1; r <= maxRadius; r++)
                for (int y = tile.y - r; y <= tile.y + r; y++)
                    for (int x = tile.x - r; x <= tile.x + r; x++)
                    {
                        // Only the ring this step adds: the inside was checked on the step before.
                        if (Mathf.Abs(x - tile.x) != r && Mathf.Abs(y - tile.y) != r) continue;
                        if (!IsOpen(structure, taken, new Vector2Int(x, y), level)) return r - 1;
                    }
            return maxRadius;
        }

        private static bool IsOpen(RoomStructure structure, HashSet<Vector2Int> taken, Vector2Int tile, int level) =>
            structure.IsFree(tile) && !structure.Has(tile, Unusable) && structure.LevelOf(tile) == level && !taken.Contains(tile);
    }
}
