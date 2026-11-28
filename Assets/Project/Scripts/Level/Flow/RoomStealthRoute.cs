using System.Collections.Generic;
using CGD.Algorithms;
using UnityEngine;

namespace CGD.Level
{
    // The way a sneaking player crosses a fight room from hiding spot to hiding spot, after The
    // Last of Us: its arenas let a player creep from the way in to the far end ducked behind
    // half walls, counters and cars, or lying in tall grass, never more than a short dash from the
    // next piece of cover. The same pieces then serve an open fight, as low cover to shoot over.
    //
    // A tile is hidden when something beside it shelters a crouching body (RoomCover: a prop,
    // a pillar, an inner wall, a half wall along a ledge, a platform's face) or a concealment
    // patch (grass, a shadow pocket) lies on it. The room's own walls don't count: hugging them
    // in plain view of the room is no hiding place. The threshold is the player's foothold, where
    // nobody starts or patrols (RoomEnemyPlanner), so it counts as hidden too.
    //
    // Of every way from the arrival to the far end (RoomFlank's: the farthest doorway in the goal,
    // else the farthest goal tile), the route is one whose longest run of exposed tiles is the
    // shortest, and of those the shortest way; its Gap is that run. The player may crawl through
    // a crawlspace on the way (enemies can't follow). Where every way crosses more
    // than MaxSearchGap open tiles in a row, it is simply the shortest way.
    public sealed class RoomStealthRoute
    {
        // Open tiles a sneaking player may have to cross between two hiding spots: two tiles (6 m
        // at 3 m a tile) is a dash, more is a stretch where any enemy looking that way sees them.
        public const int MaxGap = 2;

        // Beyond runs this long the route is just the shortest way: the room has no sneak route worth the name.
        public const int MaxSearchGap = 8;

        private const RoomTileTags Solid = RoomTileTags.Structure | RoomTileTags.Prop;

        private readonly List<Vector2Int> _path;
        private readonly List<Vector2Int> _worstStretch;

        private RoomStealthRoute(int gap, List<Vector2Int> path, List<Vector2Int> worstStretch)
        {
            Gap           = gap;
            _path         = path;
            _worstStretch = worstStretch;
        }

        // The longest run of exposed tiles on the route.
        public int Gap { get; }
        public bool IsCovered => Gap <= MaxGap;
        // From the arrival to the far end.
        public IReadOnlyList<Vector2Int> Path => _path;
        // The exposed tiles of the route's longest run, in order: where one more piece of cover or
        // a patch of concealment helps most.
        public IReadOnlyList<Vector2Int> WorstStretch => _worstStretch;

        // Whether a sneak route means anything in the room: as for a flank, it has a way in and is big enough.
        public static bool Applies(RoomStructure structure) => RoomFlank.Applies(structure);

        // 1 for a fight room a sneaking player can't cross without a long open stretch, as a level
        // off its priorities (RoomTraitFit); 0 when it can, or when no route applies.
        public static int Miss(RoomStructure structure, ICollection<Vector2Int> concealed)
        {
            RoomStealthRoute route = Find(structure, concealed);
            return route == null || route.IsCovered ? 0 : 1;
        }

        public static bool IsHidden(RoomStructure structure, Vector2Int tile, ICollection<Vector2Int> concealed)
        {
            if (structure.Has(tile, RoomTileTags.Threshold)) return true;
            if (concealed != null && concealed.Contains(tile)) return true;
            foreach (Vector2Int side in GridNeighbours.Four)
                if (RoomCover.Shelters(structure, tile, tile + side)) return true;
            return false;
        }

        // The route through the room as it stands, props included. `concealed`: the floor
        // concealment lies on (RoomTraitMeasure.ConcealedFloor; null = none). Null when no route
        // applies (no way in, a small room, no far end).
        public static RoomStealthRoute Find(RoomStructure structure, ICollection<Vector2Int> concealed)
        {
            if (!Applies(structure)) return null;

            Vector2Int arrival = structure.Arrival.Value;
            if (structure.Has(arrival, Solid)) return null;
            var steps = new FloorSteps(structure, arrival, Solid);
            if (!RoomFlank.TryFarEnd(structure, steps, arrival, out Vector2Int farEnd)) return null;

            var grid = new TileGrid(structure.Footprint.Bounds);
            var hidden = new bool[grid.Count];
            foreach (Vector2Int tile in structure.Footprint.Tiles)
                if (structure.Contains(tile) && !structure.Has(tile, Solid)) hidden[grid.IndexOf(tile)] = IsHidden(structure, tile, concealed);

            for (int gap = 0; gap <= MaxSearchGap; gap++)
            {
                List<Vector2Int> path = Walk(structure, grid, hidden, arrival, farEnd, gap);
                if (path != null) return new RoomStealthRoute(gap, path, LongestRun(path, grid, hidden));
            }

            // Open ground all the way: the shortest way, and the longest stretch on it.
            List<Vector2Int> shortest = steps.PathTo(farEnd, structure);
            shortest.Reverse();
            List<Vector2Int> stretch = LongestRun(shortest, grid, hidden);
            return new RoomStealthRoute(stretch.Count, shortest, stretch);
        }

        // A shortest way from `from` to `to` that never crosses more than `gap` exposed tiles in a
        // row, or null. A breadth-first walk over (tile, exposed run so far): the run starts again
        // on each hidden tile.
        private static List<Vector2Int> Walk(RoomStructure structure, TileGrid grid, bool[] hidden, Vector2Int from, Vector2Int to, int gap)
        {
            int layers = gap + 1;
            var parent = new int[grid.Count * layers];
            System.Array.Fill(parent, -1);

            int start = State(grid, from, Run(grid, hidden, from, 0), layers);
            if (Run(grid, hidden, from, 0) > gap) return null;
            parent[start] = start;
            var open = new Queue<int>();
            open.Enqueue(start);

            while (open.Count > 0)
            {
                int state = open.Dequeue();
                Vector2Int tile = grid.TileAt(state / layers);
                int run = state % layers;
                if (tile == to) return Trace(parent, state, grid, layers);

                foreach (Vector2Int next in Neighbours(structure, tile))
                {
                    if (!grid.Contains(next) || !structure.Contains(next) || structure.Has(next, Solid)) continue;
                    int nextRun = Run(grid, hidden, next, run);
                    if (nextRun > gap) continue;

                    int nextState = State(grid, next, nextRun, layers);
                    if (parent[nextState] != -1) continue;
                    parent[nextState] = state;
                    open.Enqueue(nextState);
                }
            }
            return null;
        }

        // The four steps a walker takes, and a crouching player's through a crawlspace, then round
        // a corner through a diagonal wall's open half, as FloorSteps walks.
        private static IEnumerable<Vector2Int> Neighbours(RoomStructure structure, Vector2Int tile)
        {
            foreach (Vector2Int side in GridNeighbours.Four)
                if (structure.CanStep(tile, tile + side) || structure.GapOn(tile, tile + side) == WallGap.Crawlspace) yield return tile + side;
            if (structure.Diagonals.Count == 0) yield break;
            foreach (Vector2Int corner in GridNeighbours.Eight)
                if (GridNeighbours.IsDiagonal(corner) && structure.CanPassHalf(tile, tile + corner)) yield return tile + corner;
        }

        private static int Run(TileGrid grid, bool[] hidden, Vector2Int tile, int run) => hidden[grid.IndexOf(tile)] ? 0 : run + 1;

        private static int State(TileGrid grid, Vector2Int tile, int run, int layers) => grid.IndexOf(tile) * layers + run;

        private static List<Vector2Int> Trace(int[] parent, int state, TileGrid grid, int layers)
        {
            var path = new List<Vector2Int>();
            while (true)
            {
                path.Add(grid.TileAt(state / layers));
                if (parent[state] == state) break;
                state = parent[state];
            }
            path.Reverse();
            return path;
        }

        // The longest run of exposed tiles along the path (the first of equally long ones).
        private static List<Vector2Int> LongestRun(List<Vector2Int> path, TileGrid grid, bool[] hidden)
        {
            int bestStart = 0, bestLength = 0, start = 0;
            for (int i = 0; i <= path.Count; i++)
            {
                if (i < path.Count && !hidden[grid.IndexOf(path[i])]) continue;
                if (i - start > bestLength)
                {
                    bestStart  = start;
                    bestLength = i - start;
                }
                start = i + 1;
            }
            return path.GetRange(bestStart, bestLength);
        }
    }
}
