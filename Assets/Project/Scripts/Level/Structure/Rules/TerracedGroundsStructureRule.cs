using System;
using System.Collections.Generic;
using CGD.Algorithms;
using UnityEngine;
using CGD.Core;

namespace CGD.Level
{
    // Shrine grounds (TECH's second world): the room climbs in terraces, halls stand on them as
    // buildings, and a gate path leads from the way in up to the hall at the top.
    //
    // The terraces are other rules (Terraces), tried in order until one raises the floor: a climb
    // from the doorways' end where they all sit there, a mound in the middle where they don't, and
    // flat grounds where neither fits. Each hall is a walled, roofed building of one room on floor
    // of one level, its front door on that level, furnished by its own place. The path is the
    // shortest walk from the doorway a player arrives by to the top hall's door, kept clear like a
    // walkway, with a gate over it every few tiles where it runs straight between two free tiles.
    //
    // As a world's outside (WorldForm › Outside, IPlaceHost) the room's own place is the top hall:
    // on the highest terrace, as far from the way in as it fits.
    [CreateAssetMenu(fileName = "TerracedGroundsStructureRule", menuName = "CGD/Level/Structure/Terraced Grounds")]
    public class TerracedGroundsStructureRule : RoomStructureRule, IPlaceHost
    {
        private const RoomTileTags KeepOut = RoomTileTags.NearDoor | RoomTileTags.Centre | RoomTileTags.Structure;
        // Spots looked at for each hall, best first, before giving up on it.
        private const int SpotsTried = 24;

        [Tooltip("Terrace rules tried in order until one raises the floor: a climb first, then a mound. None fits = flat grounds")]
        [SerializeField] private RoomStructureRule[] _terraces = Array.Empty<RoomStructureRule>();

        [Header("Halls")]
        [Tooltip("Smallest and largest inside, in tiles, of the hall that holds the room's own place when it is a world's host")]
        [SerializeField] private Vector2Int _hostMinSize = new(4, 4);
        [SerializeField] private Vector2Int _hostMaxSize = new(5, 6);
        [Tooltip("The grounds' other halls, one picked by weight for each, highest terraces first")]
        [SerializeField] private PavilionKind[] _halls = Array.Empty<PavilionKind>();
        [Tooltip("How many other halls a room big enough gets")]
        [SerializeField] private IntRange _hallCount = new(1, 2);
        [Tooltip("Floor tiles the room needs for each other hall: a smaller room gets fewer, or none")]
        [SerializeField, Min(1)] private int _tilesEach = 120;
        [Tooltip("Free floor kept round each hall, in tiles; the room's own wall may stand in it")]
        [SerializeField, Min(0)] private int _margin = 1;

        [Header("Gate path")]
        [Tooltip("The gate stood over the path, its +Z along it and its posts at the tile's edges. Empty = a path with no gates")]
        [SerializeField] private GameObject _gate;
        [Tooltip("Tiles of path from one gate to the next, at least")]
        [SerializeField, Min(2)] private int _gateSpacing = 3;
        [SerializeField, Min(0)] private int _maxGates = 5;

        public override void Apply(RoomStructure structure, RandomStream random) => Build(structure, random, null);

        public void Apply(RoomStructure structure, RandomStream random, HostedPlace place) => Build(structure, random, place);

        private void Build(RoomStructure structure, RandomStream random, HostedPlace? place)
        {
            LayTerraces(structure, random);

            Vector2Int? from = WayIn(structure);
            var halls = new List<RectInt>();
            Vector2Int? top = null;
            if (place.HasValue && place.Value.Function != null && from.HasValue
                && TryHall(structure, place.Value.Function, place.Value.Layout, null, _hostMinSize, _hostMaxSize, from.Value, host: true, halls, random, out Vector2Int door))
                top = door;

            var path = new HashSet<Vector2Int>();
            if (from.HasValue && (top ?? HighestFar(structure, from.Value)) is Vector2Int goal)
                LayPath(structure, from.Value, goal, path);

            int wanted = Mathf.Min(_hallCount.Evaluate(random), structure.Footprint.Count / _tilesEach);
            for (int i = 0; i < wanted && _halls.Length > 0; i++)
            {
                PavilionKind kind = random.PickWeighted(_halls, k => k != null && k.Function != null ? k.Weight : 0f);
                if (kind == null || kind.Function == null) break;
                TryHall(structure, kind.Function, null, kind.Name, kind.MinSize, kind.MaxSize, from ?? Vector2Int.zero, host: false, halls, random, out _, path);
            }
        }

        // The first terrace rule that raises any floor.
        private void LayTerraces(RoomStructure structure, RandomStream random)
        {
            foreach (RoomStructureRule terraces in _terraces)
            {
                if (terraces == null) continue;
                int before = structure.Elevations.Count;
                terraces.Apply(structure, random);
                if (structure.Elevations.Count > before) return;
            }
        }

        private static Vector2Int? WayIn(RoomStructure structure) =>
            structure.Arrival ?? (structure.Entrances.Count > 0 ? structure.Entrances[0] : null);

        // A hall on the best spot it fits: the host on the highest floor farthest from the way in,
        // the others on the highest floor anywhere. Its front door opens onto floor of its own level,
        // facing the way in where it can. `doorStep`: the floor outside that door.
        private bool TryHall(RoomStructure structure, RoomFunction function, RoomLayout layout, string name, Vector2Int minSize, Vector2Int maxSize,
                             Vector2Int from, bool host, List<RectInt> halls, RandomStream random, out Vector2Int doorStep,
                             HashSet<Vector2Int> path = null)
        {
            doorStep = default;
            Vector2Int size = RollSize(minSize, maxSize, random);
            foreach (RectInt spot in BestSpots(structure, size, from, host, halls, path, random))
            {
                var fronts = new List<Vector2Int>(GridNeighbours.Four);
                Vector2 toWayIn = from - spot.center;
                fronts.Sort((a, b) => Vector2.Dot(b, toWayIn).CompareTo(Vector2.Dot(a, toWayIn)));
                int level = structure.LevelOf(spot.min);
                foreach (Vector2Int front in fronts)
                {
                    BuildingBlueprint blueprint = BuildingLayoutPlanner.OneRoom(spot, front, function, layout, name: name);
                    if (blueprint == null) continue;
                    Vector2Int step = blueprint.FrontDoor.B;
                    if (!structure.Contains(step) || structure.LevelOf(step) != level || structure.Has(step, RoomTileTags.Structure)) continue;
                    if (!BuildingBlueprintWriter.Write(structure, blueprint, shell: true, keepRoutesOpen: false)) continue;
                    halls.Add(spot);
                    doorStep = step;
                    return true;
                }
            }
            return false;
        }

        private static Vector2Int RollSize(Vector2Int minSize, Vector2Int maxSize, RandomStream random)
        {
            var min = Vector2Int.Max(Vector2Int.one * BuildingPlan.MinRoomTiles, minSize);
            var max = Vector2Int.Max(min, maxSize);
            var size = new Vector2Int(random.Range(min.x, max.x + 1), random.Range(min.y, max.y + 1));
            return random.Chance(0.5f) ? new Vector2Int(size.y, size.x) : size;
        }

        // Every spot the hall fits, highest floor first; among equals the host takes the one
        // farthest from the way in, the others a random one. The first few.
        private List<RectInt> BestSpots(RoomStructure structure, Vector2Int size, Vector2Int from, bool host, List<RectInt> halls,
                                        HashSet<Vector2Int> path, RandomStream random)
        {
            RectInt bounds = structure.Footprint.Bounds;
            var spots = new List<RectInt>();
            for (int y = bounds.yMin; y <= bounds.yMax - size.y; y++)
                for (int x = bounds.xMin; x <= bounds.xMax - size.x; x++)
                {
                    var rect = new RectInt(x, y, size.x, size.y);
                    if (Fits(structure, rect, halls, path)) spots.Add(rect);
                }

            random.Shuffle(spots);
            spots.Sort((a, b) =>
            {
                int byLevel = structure.LevelOf(b.min).CompareTo(structure.LevelOf(a.min));
                if (byLevel != 0 || !host) return byLevel;
                return (b.center - from).sqrMagnitude.CompareTo((a.center - from).sqrMagnitude);
            });
            if (spots.Count > SpotsTried) spots.RemoveRange(SpotsTried, spots.Count - SpotsTried);
            return spots;
        }

        // Free floor of one level inside, clear of doorways, the centre and the path, with the
        // margin round it free of structure and other halls (or the room's own wall).
        private bool Fits(RoomStructure structure, RectInt rect, List<RectInt> halls, HashSet<Vector2Int> path)
        {
            int level = structure.LevelOf(rect.min);
            foreach (Vector2Int tile in rect.allPositionsWithin)
                if (!structure.IsFree(tile) || structure.Has(tile, KeepOut) || structure.LevelOf(tile) != level) return false;

            var ring = new RectInt(rect.x - _margin, rect.y - _margin, rect.width + _margin * 2, rect.height + _margin * 2);
            foreach (Vector2Int tile in ring.allPositionsWithin)
            {
                if (!structure.Contains(tile)) continue;
                if (structure.Has(tile, RoomTileTags.Structure | RoomTileTags.Access) || (path != null && path.Contains(tile))) return false;
            }

            var apart = new RectInt(ring.x - 1, ring.y - 1, ring.width + 2, ring.height + 2);
            foreach (RectInt other in halls)
                if (apart.Overlaps(other)) return false;
            return true;
        }

        // Without a top hall the path climbs to the highest floor, as far from the way in as it gets.
        private static Vector2Int? HighestFar(RoomStructure structure, Vector2Int from)
        {
            Vector2Int? best = null;
            foreach (Vector2Int tile in structure.Footprint.Tiles)
            {
                if (!structure.IsFree(tile)) continue;
                if (best == null) { best = tile; continue; }
                int level = structure.LevelOf(tile), bestLevel = structure.LevelOf(best.Value);
                if (level > bestLevel || (level == bestLevel && (tile - from).sqrMagnitude > (best.Value - from).sqrMagnitude))
                    best = tile;
            }
            return best;
        }

        // The shortest walk from the way in to `goal`, kept clear as a walkway, with gates over it.
        private void LayPath(RoomStructure structure, Vector2Int from, Vector2Int goal, HashSet<Vector2Int> path)
        {
            List<Vector2Int> walk = Walk(structure, from, goal);
            if (walk == null) return;

            int lastGate = 0, gates = 0;
            for (int i = 1; i < walk.Count - 1 && _gate != null && gates < _maxGates; i++)
            {
                if (i - lastGate < _gateSpacing || !TryGate(structure, walk, i)) continue;
                lastGate = i;
                gates++;
            }
            foreach (Vector2Int tile in walk)
            {
                path.Add(tile);
                structure.Tag(tile, RoomTileTags.Walkway);
            }
        }

        // A gate over the path at walk[i], where the path runs straight through the tile and the
        // floor either side is free and on its level, so the posts stand clear. The side tiles are
        // kept free of furniture.
        private bool TryGate(RoomStructure structure, List<Vector2Int> walk, int i)
        {
            Vector2Int tile = walk[i], along = walk[i + 1] - tile;
            if (tile - walk[i - 1] != along || !structure.IsFree(tile)) return false;

            var across = new Vector2Int(along.y, along.x);
            Vector2Int left = tile + across, right = tile - across;
            foreach (Vector2Int side in new[] { left, right })
                if (!structure.IsFree(side) || structure.LevelOf(side) != structure.LevelOf(tile)
                    || structure.IsPartitioned(tile, side) || walk.Contains(side)) return false;

            structure.Tag(left, RoomTileTags.Access);
            structure.Tag(right, RoomTileTags.Access);
            structure.AddFixture(new StructureFixture(tile + Vector2.one * 0.5f, along, _gate));
            return true;
        }

        // Breadth-first over walkable floor (stairs included), keeping straight where it can.
        // Null when `goal` can't be walked to.
        private static List<Vector2Int> Walk(RoomStructure structure, Vector2Int from, Vector2Int goal)
        {
            const RoomTileTags Blocked = RoomTileTags.Structure | RoomTileTags.Prop;
            var cameFrom = new Dictionary<Vector2Int, Vector2Int> { [from] = from };
            var open = new Queue<Vector2Int>();
            open.Enqueue(from);
            while (open.Count > 0 && !cameFrom.ContainsKey(goal))
            {
                Vector2Int tile = open.Dequeue();
                Vector2Int heading = tile - cameFrom[tile];
                var steps = new List<Vector2Int>(GridNeighbours.Four);
                if (heading != Vector2Int.zero) { steps.Remove(heading); steps.Insert(0, heading); }
                foreach (Vector2Int step in steps)
                {
                    Vector2Int next = tile + step;
                    if (cameFrom.ContainsKey(next) || structure.Has(next, Blocked) || !structure.CanStep(tile, next)) continue;
                    cameFrom[next] = tile;
                    open.Enqueue(next);
                }
            }
            if (!cameFrom.ContainsKey(goal)) return null;

            var walk = new List<Vector2Int> { goal };
            for (Vector2Int at = goal; at != from; at = cameFrom[at]) walk.Add(cameFrom[at]);
            walk.Reverse();
            return walk;
        }
    }
}
