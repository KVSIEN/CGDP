using System.Collections.Generic;
using CGD.Algorithms;
using UnityEngine;

namespace CGD.Level
{
    // Where a RoomPropPlacement may put a prop in one room: the candidate spots (tiles and
    // facing) that suit its tags, zone, flow band, walls, lattice, distance from the routes and from what
    // it stands near, and whether a spot is still placeable now that other props have taken
    // floor. RoomPropPlanner chooses among them.
    internal sealed class PropPlacementRules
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
                return TileDistance(rect, target) + (rect.center - target.center).magnitude * 0.01f;
            return (rect.center - _anchor).magnitude;
        }

        // `zones`: only spots wholly inside these zones (null = anywhere in the room).
        internal List<PropCandidate> Candidates(RoomPropPlacement placement, Vector2Int size, ICollection<int> zones = null)
        {
            var candidates = new List<PropCandidate>();
            int rotations = HasFreeYaw(placement, size) ? 1 : 4;
            // Thousands of spots overlap on the same tiles: each tile is judged once, and a tile that
            // fails rules out every spot from it, which all cover it.
            var floor = new FloorFit(this, placement, zones);
            foreach (Vector2Int tile in _structure.Footprint.Tiles)
            {
                if (!floor.TileSuits(tile) || !OnLattice(tile, placement.Lattice)) continue;
                for (int rotation = 0; rotation < rotations; rotation++)
                {
                    Vector2Int extent = rotation % 2 == 0 ? size : new Vector2Int(size.y, size.x);
                    var candidate = new PropCandidate(new RectInt(tile, extent), rotation);
                    if (floor.Suits(candidate.Rect) && SuitsBeyondFloor(candidate, placement, size)) candidates.Add(candidate);
                }
            }
            return candidates;
        }

        // What can't change while the room is furnished: the floor plan, tags, zones and walls.
        internal bool Suits(PropCandidate candidate, RoomPropPlacement placement, Vector2Int size, bool checkLattice, ICollection<int> zones = null)
        {
            RectInt rect = candidate.Rect;
            if (checkLattice && !OnLattice(rect.min, placement.Lattice)) return false;
            bool matchesOn = placement.On == RoomTileTags.None;
            RoomTileTags avoid = AvoidedBy(placement);
            for (int y = rect.yMin; y < rect.yMax; y++)
                for (int x = rect.xMin; x < rect.xMax; x++)
                {
                    var tile = new Vector2Int(x, y);
                    if (!TileSuits(tile, placement, avoid, zones)) return false;
                    if (_structure.Has(tile, placement.On)) matchesOn = true;
                    if (x + 1 < rect.xMax && !_structure.CanStep(tile, tile + Vector2Int.right)) return false;
                    if (y + 1 < rect.yMax && !_structure.CanStep(tile, tile + Vector2Int.up))    return false;
                }
            return matchesOn && SuitsBeyondFloor(candidate, placement, size);
        }

        // Decor is walked over, so only solid props keep off the way round (RoomFlank.Reserve).
        private static RoomTileTags AvoidedBy(RoomPropPlacement placement) =>
            placement.Avoid | RoomTileTags.Stairs | (placement.Decor ? RoomTileTags.None : RoomTileTags.FlankLane);

        // Whether one tile of a spot suits the placement on its own. A spot suits when every tile
        // does, one has the placement's On tag (if it names one), and it stands on one piece of
        // floor: no wall through it, and all of it on one level (CanStep between its tiles).
        private bool TileSuits(Vector2Int tile, RoomPropPlacement placement, RoomTileTags avoid, ICollection<int> zones)
        {
            if (!_structure.Contains(tile) || _structure.Has(tile, avoid)) return false;
            if (!placement.Decor && _wallGaps.Contains(tile)) return false;
            if (zones != null && !zones.Contains(_structure.ZoneOf(tile))) return false;
            if (placement.Zone == PropZone.Largest && _structure.ZoneOf(tile) != _mainZone) return false;
            if (placement.Zone == PropZone.Others  && _structure.ZoneOf(tile) == _mainZone) return false;
            if (placement.Zone == PropZone.Raised  && _structure.LevelOf(tile) <= 0) return false;
            if (!RoomFlowPlanner.InBand(_structure, tile, placement.Band)) return false;
            return OnFloor(tile, placement.Floor);
        }

        // Suits' floor checks for one placement, with each tile judged once (TileSuits, and whether
        // it has the placement's On tag) for the thousands of spots asked about together.
        private sealed class FloorFit
        {
            private readonly RoomStructure _structure;
            private readonly TileGrid _grid;
            private readonly bool[] _suits;
            private readonly bool[] _on;

            public FloorFit(PropPlacementRules rules, RoomPropPlacement placement, ICollection<int> zones)
            {
                _structure = rules._structure;
                _grid = new TileGrid(rules._bounds);
                _suits = new bool[_grid.Count];
                RoomTileTags avoid = AvoidedBy(placement);
                bool needsOn = placement.On != RoomTileTags.None;
                if (needsOn) _on = new bool[_grid.Count];
                foreach (Vector2Int tile in _structure.Footprint.Tiles)
                {
                    int index = _grid.IndexOf(tile);
                    _suits[index] = rules.TileSuits(tile, placement, avoid, zones);
                    if (needsOn) _on[index] = _structure.Has(tile, placement.On);
                }
            }

            public bool TileSuits(Vector2Int tile) => _grid.Contains(tile) && _suits[_grid.IndexOf(tile)];

            public bool Suits(RectInt rect)
            {
                bool matchesOn = _on == null;
                for (int y = rect.yMin; y < rect.yMax; y++)
                    for (int x = rect.xMin; x < rect.xMax; x++)
                    {
                        var tile = new Vector2Int(x, y);
                        if (!TileSuits(tile)) return false;
                        if (_on != null && _on[_grid.IndexOf(tile)]) matchesOn = true;
                        if (x + 1 < rect.xMax && !_structure.CanStep(tile, tile + Vector2Int.right)) return false;
                        if (y + 1 < rect.yMax && !_structure.CanStep(tile, tile + Vector2Int.up))    return false;
                    }
                return matchesOn;
            }
        }

        // The rest of Suits, past the floor under the spot.
        private bool SuitsBeyondFloor(PropCandidate candidate, RoomPropPlacement placement, Vector2Int size)
        {
            RectInt rect = candidate.Rect;
            if (!SuitsRoutes(rect, placement)) return false;
            if (placement.StandsNear && !TryNearest(rect, placement.Near, placement.NearDistance, out _)) return false;
            if (placement.StandsWithin && !IsWithin(rect, placement.Within)) return false;

            if (!FrontStaysOpen(candidate, placement, size)) return false;

            switch (placement.Facing)
            {
                case PropFacing.AgainstWall:
                    Vector2Int back = -candidate.Forward;
                    SideSpan(rect, back, out Vector2Int first, out Vector2Int along, out int length);
                    for (int i = 0; i < length; i++)
                        if (!_structure.IsWall(first + along * i, back) || (placement.OnHull && !_structure.IsHull(first + along * i, back))) return false;
                    return true;
                // Seats told to face what they stand near, with nothing named, face into the room rather than any way at all.
                case PropFacing.TowardCentre when !HasFreeYaw(placement, size):
                case PropFacing.TowardNear when !placement.StandsNear && !HasFreeYaw(placement, size):
                    return candidate.Rotation == RotationToward(rect.center);
                case PropFacing.AgainstDiagonal:
                    return size == Vector2Int.one && TryDiagonalBeside(rect.min, out _);
                case PropFacing.AlongRoom:
                    return candidate.Rotation == RotationAlongRoom(rect.center);
                case PropFacing.TowardNear when placement.StandsNear && !HasFreeYaw(placement, size):
                    return TryNearest(rect, placement.Near, int.MaxValue, out RectInt target)
                           && candidate.Rotation == RotationToward(rect.center, target.center);
                default:
                    return true;
            }
        }

        // Searchable furniture spills what it holds out of its front, so it never faces a wall it
        // would spill into. Pieces against a wall face away from it already; loose clutter, which
        // takes any angle, is turned clear of walls once its spot is chosen (OpenFacing).
        private bool FrontStaysOpen(PropCandidate candidate, RoomPropPlacement placement, Vector2Int size)
        {
            if (placement.Facing is PropFacing.AgainstWall or PropFacing.AgainstDiagonal || HasFreeYaw(placement, size)) return true;
            if (!IsSearchable(placement)) return true;
            if (!FacesOpen(candidate.Rect, candidate.Forward)) return false;
            // Turned 45° more: its front looks between this quarter turn and the next.
            return placement.Facing != PropFacing.Diagonal || FacesOpen(candidate.Rect, GridNeighbours.Four[(candidate.Rotation + 1) % 4]);
        }

        internal bool IsSearchable(RoomPropPlacement placement)
        {
            if (!_searchable.TryGetValue(placement, out bool searchable))
                _searchable[placement] = searchable = PropSearch.AnySearchable(placement.Prefabs);
            return searchable;
        }

        // Whether no wall, column or built piece stands along a rectangle's `side`.
        private bool FacesOpen(RectInt rect, Vector2Int side)
        {
            SideSpan(rect, side, out Vector2Int first, out Vector2Int along, out int length);
            for (int i = 0; i < length; i++)
                if (IsBlocked(first + along * i, side)) return false;
            return true;
        }

        private bool IsBlocked(Vector2Int tile, Vector2Int side) =>
            _structure.IsWall(tile, side) || _structure.Has(tile + side, RoomTileTags.Structure);

        // A loose piece's angle, turned a quarter at a time until its front looks away from any
        // wall or column beside its tile; as it was when every side is walled.
        internal float OpenFacing(Vector2Int tile, float yaw)
        {
            for (int turn = 0; turn < 4; turn++)
            {
                float turned = yaw + turn * 90f;
                int rotation = ((Mathf.RoundToInt(turned / 90f) % 4) + 4) % 4;
                if (!IsBlocked(tile, GridNeighbours.Four[rotation])) return turned;
            }
            return yaw;
        }

        // The 45° wall across a tile beside `tile`, if any: what an AgainstDiagonal prop stands against.
        internal bool TryDiagonalBeside(Vector2Int tile, out DiagonalWall wall)
        {
            wall = default;
            if (_structure.Diagonals.Count == 0) return false;
            foreach (Vector2Int side in GridNeighbours.Four)
                if (_structure.TryGetDiagonal(tile + side, out wall)) return true;
            return false;
        }

        // Floor is kept to where the room has that floor: in a room that got no platform or pit,
        // its pieces go on the ground floor like any others, so the room keeps its furniture.
        private bool OnFloor(Vector2Int tile, PropFloor floor)
        {
            if ((floor == PropFloor.Raised && !_hasRaised) || (floor == PropFloor.Sunken && !_hasSunken)) return true;
            int level = _structure.LevelOf(tile);
            return floor switch
            {
                PropFloor.Ground => level == 0,
                PropFloor.Raised => level > 0,
                PropFloor.Sunken => level < 0,
                _                => true,
            };
        }

        // Whether `rect` lies wholly inside one of the areas the placements keyed `key` marked out.
        private bool IsWithin(RectInt rect, string key)
        {
            if (!_keyed.TryGetValue(key, out List<RectInt> areas)) return false;
            foreach (RectInt area in areas)
                if (rect.xMin >= area.xMin && rect.yMin >= area.yMin && rect.xMax <= area.xMax && rect.yMax <= area.yMax) return true;
            return false;
        }

        // The nearest of what the placements keyed `key` have put down, within `reach` steps.
        internal bool TryNearest(RectInt rect, string key, int reach, out RectInt nearest)
        {
            nearest = default;
            if (string.IsNullOrEmpty(key) || !_keyed.TryGetValue(key, out List<RectInt> placed)) return false;

            int best = int.MaxValue;
            foreach (RectInt other in placed)
            {
                int steps = TileDistance(rect, other);
                if (steps > reach || steps >= best) continue;
                best    = steps;
                nearest = other;
            }
            return best != int.MaxValue;
        }

        private bool SuitsRoutes(RectInt rect, RoomPropPlacement placement)
        {
            if (placement.NearRoute <= 0 && placement.OffRoute <= 0) return true;
            if (!_routes.HasRoutes) return true;

            int steps = _routes.DistanceOf(rect);
            if (placement.NearRoute > 0 && steps > placement.NearRoute) return false;
            return placement.OffRoute <= 0 || (steps >= placement.OffRoute && steps != RouteMap.Unreached);
        }

        // What changes as props go down: free floor, spacing and access. A decoration only needs
        // to keep off pillars and props.
        internal bool Placeable(PropCandidate candidate, RoomPropPlacement placement, List<RectInt> own)
        {
            RectInt rect = candidate.Rect;
            for (int y = rect.yMin; y < rect.yMax; y++)
                for (int x = rect.xMin; x < rect.xMax; x++)
                {
                    var tile = new Vector2Int(x, y);
                    if (placement.Decor && !placement.Area ? _structure.Has(tile, SightBlocking.Tiles) : !_structure.IsFree(tile)) return false;
                }

            // An area is a patch of its own: apart from every other one.
            if (placement.Area)
                foreach (RectInt other in _areas)
                    if (TileDistance(rect, other) <= 1) return false;

            foreach (RectInt other in own)
                if (TileDistance(rect, other) <= placement.Spacing) return false;

            if (placement.MinEmpty > 0 && !IsBare(rect, placement.MinEmpty)) return false;
            return placement.Decor || placement.Clearance == 0 || ClearanceIsOpen(candidate, placement.Clearance);
        }

        // Whether no prop or pillar stands within `reach` tiles round a rectangle, in its own zone:
        // what stands behind a wall doesn't furnish this room.
        private bool IsBare(RectInt rect, int reach)
        {
            int zone = _structure.ZoneOf(rect.min);
            for (int y = rect.yMin - reach; y < rect.yMax + reach; y++)
                for (int x = rect.xMin - reach; x < rect.xMax + reach; x++)
                {
                    var tile = new Vector2Int(x, y);
                    if (_structure.ZoneOf(tile) == zone && _structure.Has(tile, RoomTileTags.Prop | RoomTileTags.Structure)) return false;
                }
            return true;
        }

        // Whether a barrier-like prop would face the way its sightline runs.
        internal bool Eligible(PropCandidate candidate, RoomPropPlacement placement)
        {
            if (placement.Facing != PropFacing.AcrossSightline) return true;

            (int alongX, int alongY) = _sight.Runs(candidate.Rect.min);
            bool facesX = candidate.Rotation % 2 == 1;
            return alongX == alongY || facesX == (alongX > alongY);
        }

        private bool ClearanceIsOpen(PropCandidate candidate, int depth)
        {
            Vector2Int forward = candidate.Forward;
            SideSpan(candidate.Rect, forward, out Vector2Int first, out Vector2Int along, out int length);
            for (int i = 0; i < length; i++)
            {
                Vector2Int tile = first + along * i;
                for (int step = 0; step < depth; step++)
                {
                    Vector2Int next = tile + forward;
                    if (!_structure.CanStep(tile, next)
                        || _structure.Has(next, RoomTileTags.Structure | RoomTileTags.Prop)) return false;
                    tile = next;
                }
            }
            return true;
        }

        // The tiles along one side of a rectangle: the first, the step to the next, and how many.
        internal static void SideSpan(RectInt rect, Vector2Int side, out Vector2Int first, out Vector2Int step, out int length)
        {
            if (side.y != 0)
            {
                first  = new Vector2Int(rect.xMin, side.y > 0 ? rect.yMax - 1 : rect.yMin);
                step   = Vector2Int.right;
                length = rect.width;
            }
            else
            {
                first  = new Vector2Int(side.x > 0 ? rect.xMax - 1 : rect.xMin, rect.yMin);
                step   = Vector2Int.up;
                length = rect.height;
            }
        }

        // Steps between the nearest tiles of two rectangles, the larger of the two axes: side by
        // side is 1, one empty tile between is 2 (the Chebyshev distance of two single tiles).
        private static int TileDistance(RectInt a, RectInt b)
        {
            int dx = Mathf.Max(0, Mathf.Max(a.xMin - (b.xMax - 1), b.xMin - (a.xMax - 1)));
            int dy = Mathf.Max(0, Mathf.Max(a.yMin - (b.yMax - 1), b.yMin - (a.yMax - 1)));
            return Mathf.Max(dx, dy);
        }

        // Grid cells of the given pitch, counted from the room's middle.
        private bool OnLattice(Vector2Int origin, Vector2Int pitch) =>
            Mod(origin.x - _latticeOrigin.x, Mathf.Max(1, pitch.x)) == 0 && Mod(origin.y - _latticeOrigin.y, Mathf.Max(1, pitch.y)) == 0;

        private static int Mod(int value, int by) => (value % by + by) % by;

        // Front along the longer axis of the room, toward its middle (+x/-x in a wide room, +y/-y in a tall one).
        private int RotationAlongRoom(Vector2 point) => _bounds.width >= _bounds.height
            ? (point.x <= _anchor.x ? 1 : 3)
            : (point.y <= _anchor.y ? 0 : 2);

        private int RotationToward(Vector2 point) => RotationToward(point, _anchor);

        // The quarter turn whose front points most nearly from `point` to `target`.
        internal static int RotationToward(Vector2 point, Vector2 target)
        {
            Vector2 toward = target - point;
            if (toward.sqrMagnitude < 0.01f) return 0;
            return Mathf.Abs(toward.x) > Mathf.Abs(toward.y) ? (toward.x > 0f ? 1 : 3) : (toward.y > 0f ? 0 : 2);
        }
    }
}
