using System.Collections.Generic;
using CGD.Algorithms;
using UnityEngine;

namespace CGD.Level
{
    // The spots a placement may take, judged on what can't change while the room is furnished.
    internal sealed partial class PropPlacementRules
    {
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
                    PropGrid.SideSpan(rect, back, out Vector2Int first, out Vector2Int along, out int length);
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
                           && candidate.Rotation == PropGrid.RotationToward(rect.center, target.center);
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
            PropGrid.SideSpan(rect, side, out Vector2Int first, out Vector2Int along, out int length);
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
                int steps = PropGrid.TileDistance(rect, other);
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
    }
}
