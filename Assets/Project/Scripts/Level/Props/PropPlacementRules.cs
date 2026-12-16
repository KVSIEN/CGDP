using System.Collections.Generic;
using UnityEngine;

namespace CGD.Level
{
    // Where a RoomPropPlacement may put a prop in one room: the candidate spots (tiles and
    // facing) that suit its tags, zone, flow band, walls, lattice, distance from the routes and from what
    // it stands near, and whether a spot is still placeable now that other props have taken
    // floor. RoomPropPlanner chooses among them.
    internal sealed partial class PropPlacementRules
    {
        // A footprint that grows with the room is tried at this many sizes above its smallest.
        private const int GrowSteps = 5;

        private readonly RoomStructure _structure;
        private readonly Vector2 _anchor;
        private readonly RectInt _bounds;
        // The firing lanes a barrier turns across: what someone crouched sees along rows and columns.
        private readonly SightlineMap _sight;
        private readonly int _mainZone;
        private readonly Vector2Int _latticeOrigin;
        private readonly RouteMap _routes;
        // What each keyed placement has put down so far (RoomPropPlacement.Key), for Near.
        private readonly IReadOnlyDictionary<string, List<RectInt>> _keyed;
        // Every activity area marked out so far (RoomPropPlacement.Area): no other area overlaps or touches one.
        private readonly IReadOnlyList<RectInt> _areas;
        // Whether the room has floor above and below the doorways' level, for Floor.
        private readonly bool _hasRaised, _hasSunken;
        // The floor either side of a gap in an inner wall: the way through, which no solid prop blocks.
        private readonly HashSet<Vector2Int> _wallGaps = new();
        // The widest gap in an inner wall still read as a way through rather than the end of a wall.
        private const int MaxGapTiles = 3;
        // Per placement, whether it puts down searchable furniture (PropSearch): asked for every
        // candidate spot, so looked up once per room plan.
        private readonly Dictionary<RoomPropPlacement, bool> _searchable = new();

        public PropPlacementRules(RoomStructure structure, Vector2 anchor, SightlineMap sight, RouteMap routes,
                                  IReadOnlyDictionary<string, List<RectInt>> keyed, IReadOnlyList<RectInt> areas)
        {
            _keyed         = keyed;
            _areas         = areas;
            _structure     = structure;
            _anchor        = anchor;
            _bounds        = structure.Footprint.Bounds;
            _sight         = sight;
            _routes        = routes;
            _mainZone      = structure.LargestZone;
            _latticeOrigin = new Vector2Int(Mathf.FloorToInt(anchor.x), Mathf.FloorToInt(anchor.y));
            foreach (Vector2Int tile in structure.Footprint.Tiles)
            {
                int level = structure.LevelOf(tile);
                _hasRaised |= level > 0;
                _hasSunken |= level < 0;
                if (InWallGap(structure, tile)) _wallGaps.Add(tile);
            }
        }

        // Whether `tile` stands in a gap of an inner wall: the edge to a neighbour is open while the
        // same line is walled within MaxGapTiles on both sides of it.
        private static bool InWallGap(RoomStructure structure, Vector2Int tile)
        {
            foreach (Vector2Int through in new[] { Vector2Int.right, Vector2Int.left, Vector2Int.up, Vector2Int.down })
            {
                Vector2Int beyond = tile + through;
                if (!structure.Contains(beyond) || structure.IsPartitioned(tile, beyond)) continue;
                var along = new Vector2Int(through.y, through.x);
                if (WalledWithin(structure, tile, through, along) && WalledWithin(structure, tile, through, -along)) return true;
            }
            return false;
        }

        private static bool WalledWithin(RoomStructure structure, Vector2Int tile, Vector2Int through, Vector2Int along)
        {
            for (int step = 1; step < MaxGapTiles; step++)
            {
                Vector2Int side = tile + along * step;
                if (!structure.Contains(side)) return false;
                if (structure.IsPartitioned(side, side + through)) return true;
            }
            return false;
        }

        internal static Vector2Int FootprintOf(RoomPropPlacement placement) =>
            new(Mathf.Max(1, placement.Footprint.x), Mathf.Max(1, placement.Footprint.y));

        // The footprints to try, largest first: for a placement that grows with the room, its
        // share of the room's sides, then a few steps smaller down to its Footprint; otherwise
        // just the Footprint.
        internal List<Vector2Int> Footprints(RoomPropPlacement placement)
        {
            Vector2Int least = FootprintOf(placement);
            var sizes = new List<Vector2Int>();
            if (placement.GrowsWithRoom)
            {
                int longSide  = Mathf.Max(_bounds.width, _bounds.height);
                int shortSide = Mathf.Min(_bounds.width, _bounds.height);
                var grown = new Vector2Int(Mathf.Max(least.x, Mathf.FloorToInt(longSide * placement.Grow.x)),
                                           Mathf.Max(least.y, Mathf.FloorToInt(shortSide * placement.Grow.y)));
                for (int step = GrowSteps; step > 0; step--)
                {
                    float t = (float)step / GrowSteps;
                    var size = new Vector2Int(Mathf.RoundToInt(Mathf.Lerp(least.x, grown.x, t)), Mathf.RoundToInt(Mathf.Lerp(least.y, grown.y, t)));
                    if (size != least && !sizes.Contains(size)) sizes.Add(size);
                }
            }
            sizes.Add(least);
            return sizes;
        }

        // Only loose clutter on a single tile takes any angle. Anything turned with intent (toward
        // the centre, toward what it stands near) snaps to the nearest quarter turn, so benches,
        // cases and seats stand square to the room instead of at odd angles.
        internal static bool HasFreeYaw(RoomPropPlacement placement, Vector2Int size) =>
            size == Vector2Int.one && placement.Clearance == 0 && !placement.Symmetric && placement.Facing == PropFacing.Random;

        // How far a spot is from where a Centred placement fills outward from: what it stands
        // Near when it has a Near, otherwise the room's middle.
        internal float FocusDistance(RectInt rect, RoomPropPlacement placement)
        {
            if (placement.StandsNear && TryNearest(rect, placement.Near, int.MaxValue, out RectInt target))
                return PropGrid.TileDistance(rect, target) + (rect.center - target.center).magnitude * 0.01f;
            return (rect.center - _anchor).magnitude;
        }

        // Grid cells of the given pitch, counted from the room's middle.
        private bool OnLattice(Vector2Int origin, Vector2Int pitch) =>
            Mod(origin.x - _latticeOrigin.x, Mathf.Max(1, pitch.x)) == 0 && Mod(origin.y - _latticeOrigin.y, Mathf.Max(1, pitch.y)) == 0;

        private static int Mod(int value, int by) => (value % by + by) % by;

        // Front along the longer axis of the room, toward its middle (+x/-x in a wide room, +y/-y in a tall one).
        private int RotationAlongRoom(Vector2 point) => _bounds.width >= _bounds.height
            ? (point.x <= _anchor.x ? 1 : 3)
            : (point.y <= _anchor.y ? 0 : 2);

        private int RotationToward(Vector2 point) => PropGrid.RotationToward(point, _anchor);
    }
}
