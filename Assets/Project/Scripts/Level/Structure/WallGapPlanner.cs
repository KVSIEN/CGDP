using System.Collections.Generic;
using UnityEngine;
using CGD.Core;

namespace CGD.Level
{
    // Cuts windows and crawlspaces through a room's full-height inner walls, once its structure
    // and flow are planned (The Last of Us: a window to watch the next space from before going
    // in, a gap to crawl through that the enemies can't follow).
    //   - Windows: each straight run of wall long enough may get one, never at its ends, where the
    //     walk round from one side to the other is longest: where a look through saves the longest
    //     walk to see what is there.
    //   - Crawlspaces: at most one a room, through the wall where crawling saves the longest walk
    //     round, if that walk is long enough to matter.
    // The floor either side of an opening is reserved (RoomTileTags.Access), so no prop stands in
    // front of a window or blocks a crawlspace. Walls stay walls for walking (RoomStructure.TryCutGap),
    // so nothing else about the room changes. Draws from a stream of its own.
    public static class WallGapPlanner
    {
        private const RoomTileTags Blocked = RoomTileTags.Structure | RoomTileTags.Stairs | RoomTileTags.Landing | RoomTileTags.Prop;

        public static void Apply(RoomStructure structure, WallGapSettings settings, RandomStream random)
        {
            if (settings == null || structure.Partitions.Count == 0) return;
            if (settings.WindowChance <= 0f && settings.CrawlspaceChance <= 0f) return;

            RandomStream own = random.Fork("wall gaps");
            foreach (List<PartitionEdge> run in Runs(structure))
                if (run.Count >= settings.MinWindowRun && own.Chance(settings.WindowChance))
                    TryWindow(structure, run, settings.WindowWidth.Evaluate(own), own);
            if (own.Chance(settings.CrawlspaceChance)) TryCrawlspace(structure, settings.MinCrawlShortcut);
        }

        // Straight runs of inner wall tall enough for a window, each in order along its line.
        // An edge walled twice is counted once.
        internal static List<List<PartitionEdge>> Runs(RoomStructure structure)
        {
            var lines = new SortedDictionary<(int, int), SortedDictionary<int, PartitionEdge>>();
            foreach (PartitionEdge edge in structure.Partitions)
            {
                if (!WallGaps.Fits(WallGap.Window, edge.Height, structure.WallHeight)) continue;
                bool horizontal = edge.Side == Vector2Int.up;
                var key = (horizontal ? 0 : 1, horizontal ? edge.Tile.y : edge.Tile.x);
                if (!lines.TryGetValue(key, out var line)) lines[key] = line = new SortedDictionary<int, PartitionEdge>();
                line[horizontal ? edge.Tile.x : edge.Tile.y] = edge;
            }

            var runs = new List<List<PartitionEdge>>();
            foreach (SortedDictionary<int, PartitionEdge> line in lines.Values)
            {
                List<PartitionEdge> run = null;
                int last = int.MinValue;
                foreach (var (at, edge) in line)
                {
                    if (run == null || at != last + 1) runs.Add(run = new List<PartitionEdge>());
                    run.Add(edge);
                    last = at;
                }
            }
            return runs;
        }

        // `width` edges of the run, its two ends kept solid, at the spot whose two sides lie the
        // most steps apart on foot; equally good spots are drawn between.
        private static void TryWindow(RoomStructure structure, List<PartitionEdge> run, int width, RandomStream random)
        {
            width = Mathf.Clamp(width, 1, run.Count - 2);
            var best = new List<int>();
            int bestApart = -1;
            for (int start = 1; start + width <= run.Count - 1; start++)
            {
                int apart = 0;
                bool usable = true;
                for (int i = start; i < start + width && usable; i++)
                {
                    usable = CanOpen(structure, run[i], WallGap.Window);
                    apart = Mathf.Max(apart, WalkRound(structure, run[i]));
                }
                if (!usable || apart < bestApart) continue;
                if (apart > bestApart) best.Clear();
                bestApart = apart;
                best.Add(start);
            }
            if (best.Count == 0) return;

            int from = random.Pick(best);
            for (int i = from; i < from + width; i++) Cut(structure, run[i], WallGap.Window);
        }

        // Through the wall whose two sides are the longest walk apart, when that is far enough.
        private static void TryCrawlspace(RoomStructure structure, int minShortcut)
        {
            PartitionEdge? best = null;
            int bestWalk = minShortcut - 1;
            foreach (PartitionEdge edge in structure.Partitions)
            {
                if (!CanOpen(structure, edge, WallGap.Crawlspace) || BesideWindow(structure, edge)) continue;

                int walk = WalkRound(structure, edge);
                if (walk <= bestWalk) continue;
                best = edge;
                bestWalk = walk;
            }
            if (best.HasValue) Cut(structure, best.Value, WallGap.Crawlspace);
        }

        private static bool CanOpen(RoomStructure structure, PartitionEdge edge, WallGap gap) =>
            structure.Contains(edge.Tile) && structure.Contains(edge.Other)
            && !structure.Has(edge.Tile, Blocked) && !structure.Has(edge.Other, Blocked)
            && structure.LevelOf(edge.Tile) == structure.LevelOf(edge.Other)
            && structure.GapOn(edge.Tile, edge.Other) == WallGap.None
            && WallGaps.Fits(gap, edge.Height, structure.WallHeight);

        // Whether a window is cut in the wall either side of the edge, along its line.
        private static bool BesideWindow(RoomStructure structure, PartitionEdge edge)
        {
            Vector2Int along = edge.Side == Vector2Int.up ? Vector2Int.right : Vector2Int.up;
            foreach (int sign in new[] { -1, 1 })
            {
                Vector2Int tile = edge.Tile + along * sign;
                if (structure.GapOn(tile, tile + edge.Side) == WallGap.Window) return true;
            }
            return false;
        }

        private static void Cut(RoomStructure structure, PartitionEdge edge, WallGap gap)
        {
            if (!structure.TryCutGap(edge.Tile, edge.Other, gap)) return;
            structure.Tag(edge.Tile, RoomTileTags.Access);
            structure.Tag(edge.Other, RoomTileTags.Access);
        }

        // Steps from one side of the wall to the other, round it (0 when there is no way round).
        private static int WalkRound(RoomStructure structure, PartitionEdge edge)
        {
            int walk = FloorSteps.Between(structure, edge.Tile, edge.Other, RoomTileTags.Structure);
            return walk == FloorSteps.Unreached ? 0 : walk;
        }
    }
}
