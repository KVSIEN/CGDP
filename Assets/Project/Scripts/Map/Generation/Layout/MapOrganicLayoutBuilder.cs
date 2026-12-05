using System.Collections.Generic;
using CGD.Core;
using UnityEngine;

namespace CGD.Map
{
    // Organic growth: rooms spread out from Start one at a time, each on a free cell beside
    // a room already placed (Compactness decides whether they fill gaps or push outward),
    // and link to that room — and, by Intersection Chance, to every other room they land
    // beside, so the map grows as a web. When it's full, the Boss goes beside a room with the
    // Exit behind it, so the Boss keeps a single entrance and the route to it emerges rather
    // than being laid down first. Boss Placement picks that room: the one farthest from Start
    // (counting every link), or any room far enough for the Boss to be Min Boss Depth away.
    // When no room is that far, a chain of rooms leads on from the farthest until the Boss
    // is. The passes after this read the main path and branches from the finished graph, so
    // they work unchanged.
    internal class MapOrganicLayoutBuilder
    {
        private const int PlacementAttempts = 64;
        // Candidate spots compared per new room; Compactness picks the most or least crowded.
        private const int Samples = 3;
        private const int NoRoom = -1;

        private readonly MapGenerationContext _context;
        private readonly RandomStream         _random;
        private readonly List<int>            _rooms     = new();
        private readonly List<Vector2Int>     _openCells = new();
        private readonly List<int>            _neighbors = new();
        // This run's Compactness, rolled once from the settings.
        private float                         _compactness;

        public MapOrganicLayoutBuilder(MapGenerationContext context, RandomStream random)
        {
            _context = context;
            _random  = random;
        }

        private MapGraph           Graph   => _context.Graph;
        private MapGrid            Grid    => _context.Grid;
        private MapLayoutSettings  Layout  => _context.Layout;
        private MapOrganicSettings Organic => Layout.Organic;

        public void Build()
        {
            // The same room budget as path-first growth: Start, the path's rooms and the
            // optional ones, then the Boss and Exit.
            int pathRooms = Layout.MainPathLength(Layout.MainPath.Length.Evaluate(_random));
            int optional  = Mathf.Max(0, Layout.OptionalRooms.Evaluate(_random) + _context.Tuning.ExtraOptionalRooms);
            int target    = 1 + pathRooms + optional;
            _compactness  = RollCompactness();

            _rooms.Add(_context.AddRoom(MapNodeType.Start, Vector2Int.zero, NoRoom));
            int failures = 0;
            while (_rooms.Count < target && failures < PlacementAttempts)
                failures = TryGrow() ? 0 : failures + 1;

            if (_rooms.Count < target)
                _context.Warnings.Add($"Grew {_rooms.Count} of {target} rooms — rooms ran out of free sides; raise Max Connections Per Node.");

            PlaceBossAndExit();
        }

        private bool TryGrow()
        {
            bool wantCrowded = _random.Chance(_compactness);
            int parent = NoRoom, bestCrowd = 0;
            Vector2Int cell = default;

            for (int i = 0; i < Samples; i++)
            {
                int candidate = _random.Pick(_rooms);
                if (_context.IsFull(candidate)) continue;

                Grid.CollectOpenNeighbors(Grid.CellOf(candidate), _openCells);
                if (_openCells.Count == 0) continue;

                Vector2Int spot = _random.Pick(_openCells);
                int crowd = Crowd(spot);
                if (parent != NoRoom && (wantCrowded ? crowd <= bestCrowd : crowd >= bestCrowd)) continue;

                parent    = candidate;
                cell      = spot;
                bestCrowd = crowd;
            }
            if (parent == NoRoom) return false;

            int id = _context.AddRoom(_context.Content.FillType, cell, parent);
            _rooms.Add(id);
            Intersect(id, parent);
            return true;
        }

        // Only draws when the settings vary it, so maps without variation keep their seeds' output.
        private float RollCompactness()
        {
            float variation = Organic.CompactnessVariation;
            if (variation <= 0f) return Organic.Compactness;
            return Mathf.Clamp01(Organic.Compactness + _random.Range(-variation, variation));
        }

        // Rooms already beside a cell.
        private int Crowd(Vector2Int cell)
        {
            Grid.CollectNeighborRooms(cell, _neighbors);
            return _neighbors.Count;
        }

        private void Intersect(int id, int parent)
        {
            Grid.CollectNeighborRooms(Grid.CellOf(id), _neighbors);
            foreach (int other in _neighbors)
            {
                if (other == parent || !_random.Chance(Organic.IntersectionChance)) continue;
                if (_context.IsFull(id) || _context.IsFull(other)) continue;
                Graph.Connect(id, other);
            }
        }

        private void PlaceBossAndExit()
        {
            int start = _rooms[0];
            Dictionary<int, int> depth = MapGraphSearch.Distances(Graph, start, includeShortcuts: true);

            var order = new List<int>(_rooms);
            _random.Shuffle(order);

            // With no room far enough, the Boss falls back to the farthest room, which draws a
            // chain out until it is.
            if (Organic.BossPlacement == MapBossPlacement.AnyFarEnough && TryPlaceBossFarEnough(order, depth))
                return;
            PlaceBossFarthest(order, depth);
        }

        // The first room in the shuffled order that fits, so a random one of all that do.
        private bool TryPlaceBossFarEnough(List<int> order, Dictionary<int, int> depth)
        {
            foreach (int id in order)
            {
                if (_context.IsFull(id) || DepthOf(depth, id) + 1 < Layout.MinBossDepth) continue;
                if (!TryFindBossCells(id, out Vector2Int boss, out Vector2Int exit)) continue;

                AddBossAndExit(id, boss, exit);
                return true;
            }
            return false;
        }

        // The farthest room with space beside it for the Boss and, beyond that, the Exit.
        // Ties between equally far rooms fall at random through the shuffled order.
        private void PlaceBossFarthest(List<int> order, Dictionary<int, int> depth)
        {
            int anchor = NoRoom, anchorDepth = -1;
            Vector2Int bossCell = default, exitCell = default;
            foreach (int id in order)
            {
                if (_context.IsFull(id)) continue;
                int steps = DepthOf(depth, id);
                if (steps <= anchorDepth || !TryFindBossCells(id, out Vector2Int boss, out Vector2Int exit)) continue;

                anchor      = id;
                anchorDepth = steps;
                bossCell    = boss;
                exitCell    = exit;
            }

            if (anchor == NoRoom)
            {
                _context.Warnings.Add("No room had space beside it for the Boss and Exit.");
                return;
            }
            // A web grown with many cross links can leave no room deep enough: the way in is
            // drawn out by a chain of rooms off the farthest one, each linked to the last only,
            // while there is space for the chain to go on and still end in a Boss and Exit.
            while (anchorDepth + 1 < Layout.MinBossDepth && TryFindChain(bossCell, out Vector2Int nextBoss, out Vector2Int nextExit))
            {
                anchor = _context.AddRoom(_context.Content.FillType, bossCell, anchor);
                _rooms.Add(anchor);
                anchorDepth++;
                bossCell = nextBoss;
                exitCell = nextExit;
            }
            if (anchorDepth + 1 < Layout.MinBossDepth)
                _context.Warnings.Add($"The Boss is only {anchorDepth + 1} rooms from Start (Min Boss Depth {Layout.MinBossDepth}) — lower Intersection Chance or add rooms.");

            AddBossAndExit(anchor, bossCell, exitCell);
        }

        private void AddBossAndExit(int anchor, Vector2Int bossCell, Vector2Int exitCell)
        {
            int bossId = _context.AddRoom(MapNodeType.Boss, bossCell, anchor);
            _context.AddRoom(MapNodeType.Exit, exitCell, bossId);
        }

        private static int DepthOf(Dictionary<int, int> depth, int id) => depth.TryGetValue(id, out int steps) ? steps : 0;

        // From a free cell the chain is about to take: a free cell beside it for the Boss, other
        // than `from`, with a free cell beyond that for the Exit.
        private bool TryFindChain(Vector2Int from, out Vector2Int boss, out Vector2Int exit)
        {
            Grid.CollectOpenNeighbors(from, _openCells);
            var options = new List<Vector2Int>(_openCells);
            _random.Shuffle(options);

            foreach (Vector2Int cell in options)
            {
                Grid.CollectOpenNeighbors(cell, _openCells);
                _openCells.Remove(from);
                if (_openCells.Count == 0) continue;

                boss = cell;
                exit = _random.Pick(_openCells);
                return true;
            }
            boss = exit = default;
            return false;
        }

        // A free cell beside `id` with another free cell beyond it.
        private bool TryFindBossCells(int id, out Vector2Int boss, out Vector2Int exit)
        {
            Grid.CollectOpenNeighbors(Grid.CellOf(id), _openCells);
            var options = new List<Vector2Int>(_openCells);
            _random.Shuffle(options);

            foreach (Vector2Int cell in options)
            {
                Grid.CollectOpenNeighbors(cell, _openCells);
                if (_openCells.Count == 0) continue;

                boss = cell;
                exit = _random.Pick(_openCells);
                return true;
            }
            boss = exit = default;
            return false;
        }
    }
}
