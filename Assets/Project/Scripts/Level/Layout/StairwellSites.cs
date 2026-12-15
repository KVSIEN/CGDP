using System;
using System.Collections.Generic;
using UnityEngine;

namespace CGD.Level
{
    // Where an outside stairwell between two rooms is worth trying (LevelLayoutBuilder routes the
    // corridors to it): every free place of every shape around both rooms, ranked by the corridor
    // tiles it would at least need. A corridor reaches an entry straight out from the shaft (it may
    // not run along it), so an entry turned away from its room costs the way round the shaft, and
    // the shaft ends up beside the rooms with its entries facing them, wherever the rooms are, even
    // stacked one right over the other. A room's corridor leaves from one of its doorway spots, so
    // where it has few (a curved room's straight stretches), the walk is counted from those. The
    // builder routes the best few and keeps the shortest.
    internal static class StairwellSites
    {
        // How far round the two rooms a shaft may stand, past its own size.
        private const int Reach = 6;
        // Corridor tiles a less wanted shape (StairwellPlaces.ShapesFor) must save to be tried first.
        private const int ShapeTiles = 3;

        public readonly struct Site
        {
            public Site(StairwellPlaces.Place place, int leastTiles, int shapeCost)
            {
                Place      = place;
                LeastTiles = leastTiles;
                ShapeCost  = shapeCost;
            }

            public StairwellPlaces.Place Place { get; }
            // The fewest corridor tiles, both decks together, the place could be reached with.
            public int LeastTiles { get; }
            // Tiles counted against a less wanted shape.
            public int ShapeCost { get; }
            // What the list is ranked by: the least tiles and the shape's cost. Corridors routed to
            // it compare by their own tiles and the same shape cost (CostWith).
            public int Rank => LeastTiles + ShapeCost;

            public int CostWith(int corridorTiles) => corridorTiles + ShapeCost;
        }

        // The free places round `lower` and `upper` (their floor plans' bounds), the fewest corridor
        // tiles first. Freedom is checked as the list is read: the caller stops after a few.
        public static IEnumerable<Site> Ranked(RectInt lower, RectInt upper, IReadOnlyList<StairwellShape> shapes, int width, int length,
                                        Func<Vector2Int, bool> freeLow, Func<Vector2Int, bool> freeUp) =>
            Ranked(lower, upper, tile => StepsFrom(lower, tile), tile => StepsFrom(upper, tile), shapes, width, length, freeLow, freeUp);

        // The same, with the walk from each room to a tile counted by `toLower` and `toUpper` (its
        // steps from the room's floor, through one of its doorways: StepsToDoors).
        public static IEnumerable<Site> Ranked(RectInt lower, RectInt upper, Func<Vector2Int, int> toLower, Func<Vector2Int, int> toUpper,
                                               IReadOnlyList<StairwellShape> shapes, int width, int length,
                                               Func<Vector2Int, bool> freeLow, Func<Vector2Int, bool> freeUp)
        {
            int longest = Mathf.Max(width, length) + Reach;
            Vector2Int min = Vector2Int.Min(lower.min, upper.min) - Vector2Int.one * longest;
            Vector2Int max = Vector2Int.Max(lower.max, upper.max) + Vector2Int.one * longest;
            var centres = new RectInt(min, max - min);
            // Tens of thousands of places, whose entries share far fewer tiles.
            var entries = new RectInt(centres.min - Vector2Int.one * (longest + 1), centres.size + Vector2Int.one * (2 * longest + 2));
            toLower = RememberedOver(entries, toLower);
            toUpper = RememberedOver(entries, toUpper);

            var sites = new List<Site>();
            var places = new List<StairwellPlaces.Place>();
            for (int tier = 0; tier < shapes.Count; tier++)
            {
                places.Clear();
                StairwellPlaces.AddWithin(places, centres, shapes[tier], width, length);
                foreach (StairwellPlaces.Place place in places)
                {
                    int tiles = LeastTiles(toLower, place, place.LowerEntry) + LeastTiles(toUpper, place, place.UpperEntry);
                    sites.Add(new Site(place, tiles, tier * ShapeTiles));
                }
            }

            foreach (Site site in ByRank(sites))
                if (StairwellPlaces.Fits(site.Place, freeLow, freeUp)) yield return site;
        }

        // `sites` by rank, those of equal rank in the order they were found. Ranks are small counts
        // of tiles, so they are sorted by counting each rank (a comparison sort of the tens of
        // thousands of sites cost far more).
        private static Site[] ByRank(List<Site> sites)
        {
            int highest = 0;
            foreach (Site site in sites) highest = Mathf.Max(highest, site.Rank);
            var next = new int[highest + 2];   // the first slot of each rank, once summed
            foreach (Site site in sites) next[site.Rank + 1]++;
            for (int rank = 1; rank < next.Length; rank++) next[rank] += next[rank - 1];

            var sorted = new Site[sites.Count];
            foreach (Site site in sites) sorted[next[site.Rank]++] = site;
            return sorted;
        }

        // The corridor from a doorway of a room in `bounds` to `entry`: from the tile outside the
        // room's wall to the tile the corridor comes from, straight out of the shaft, and the entry.
        public static int LeastTiles(RectInt bounds, StairwellPlaces.Place place, Vector2Int entry) =>
            LeastTiles(tile => StepsFrom(bounds, tile), place, entry);

        private static int LeastTiles(Func<Vector2Int, int> toRoom, StairwellPlaces.Place place, Vector2Int entry)
        {
            Vector2Int from = entry + place.OutwardAt(entry);
            return Mathf.Max(1, toRoom(from)) + 1;
        }

        // Steps from a room's floor to `tile` through the nearest of the doorways whose outside tiles
        // are `outsides` (the doorway's own step counted); null when there are none.
        public static Func<Vector2Int, int> StepsToDoors(IReadOnlyList<Vector2Int> outsides)
        {
            if (outsides.Count == 0) return null;
            return tile =>
            {
                int nearest = int.MaxValue;
                foreach (Vector2Int outside in outsides)
                    nearest = Mathf.Min(nearest, Mathf.Abs(outside.x - tile.x) + Mathf.Abs(outside.y - tile.y));
                return nearest + 1;
            };
        }

        // `steps`, worked out once for each tile of `area` (and every time outside it).
        private static Func<Vector2Int, int> RememberedOver(RectInt area, Func<Vector2Int, int> steps)
        {
            const int Unknown = int.MinValue;
            var grid = new TileGrid(area);
            var known = new int[grid.Count];
            Array.Fill(known, Unknown);
            return tile =>
            {
                if (!grid.Contains(tile)) return steps(tile);
                int index = grid.IndexOf(tile);
                if (known[index] == Unknown) known[index] = steps(tile);
                return known[index];
            };
        }

        // Steps from a tile to the nearest tile of `bounds` (0 inside it).
        public static int StepsFrom(RectInt bounds, Vector2Int tile)
        {
            int dx = Mathf.Max(0, Mathf.Max(bounds.xMin - tile.x, tile.x - (bounds.xMax - 1)));
            int dy = Mathf.Max(0, Mathf.Max(bounds.yMin - tile.y, tile.y - (bounds.yMax - 1)));
            return dx + dy;
        }
    }
}
