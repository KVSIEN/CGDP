using System.Collections.Generic;
using UnityEngine;

namespace CGD.Level
{
    // The large-scale layout inside one room: tile tags, pillars, inner walls and the zones
    // they divide the room into. Filled by RoomStructurePlanner and the room function's
    // RoomStructureRules; read by the geometry and the room populator.
    //
    // Everything that takes floor (pillars, props) goes through TryClaim, which refuses a
    // claim that would seal off part of the room or block an entrance: whatever the dressing
    // does, every free tile stays reachable from every doorway.
    //
    // Parts of the floor can stand a level up or down (TryAddElevation), joined to the floor
    // round them by stairs. Walking (CanStep) crosses a change of level only by a flight of
    // stairs, so "reachable" means reachable both ways; dropping off an open ledge (CanDropDown)
    // is a way down only, and never counts toward it.
    //
    // Split by concern across partial files, all fields and the tile queries here: Parts (rooms built
    // on their own), Props (pillars, blocks, fixtures), Walls (inner walls, gaps, spaces, roofs),
    // Elevation (levels, stairs, galleries, lifts) and Zones.
    public partial class RoomStructure
    {
        private const RoomTileTags KeepClear = RoomTileTags.Walkway | RoomTileTags.NearDoor | RoomTileTags.Centre | RoomTileTags.Structure | RoomTileTags.Stairs | RoomTileTags.Overpass
                                             | RoomTileTags.Enclosed;
        // What can't be walked through.
        private const RoomTileTags Solid = RoomTileTags.Structure | RoomTileTags.Prop;
        // What nothing new may be put on.
        private const RoomTileTags Taken = Solid | RoomTileTags.Access | RoomTileTags.Stairs | RoomTileTags.Landing | RoomTileTags.Overpass;

        private readonly List<StructurePillar> _pillars = new();
        private readonly List<FeatureTry> _features = new();
        private readonly List<StructureFixture> _fixtures = new();
        private readonly List<PartitionEdge> _partitions = new();
        private readonly List<DiagonalWall> _diagonals = new();
        // The room's own walls that run off the tile edges (a curved or angled room's outline), in
        // tile units with the floor on their left: what props are kept out of (PropWallClearance).
        private readonly List<(Vector2 from, Vector2 to)> _slantedWalls = new();
        // Props standing in diagonal walls' open halves, by tile and the half's normal, and their heights.
        private readonly Dictionary<(Vector2Int, Vector2Int), float> _halfProps = new();
        private readonly List<PartitionEdge> _openings = new();
        private readonly List<Vector2Int> _entrances = new();
        private readonly List<RaisableEntrance> _raisable = new();
        private readonly List<StructureSpace> _spaces = new();
        private readonly List<string> _leftOut = new();
        private readonly List<StructurePocket> _pockets = new();
        // The whole floor while part of it is set aside (SetAside), and the set-aside tiles' tags
        // as they were; null otherwise.
        private RoomFootprint _wholeFootprint;
        private Dictionary<int, RoomTileTags> _setAsideTags;
        // Doorways that still divide zones: the gap in a building's wall opens onto the next
        // room, but the two stay separate places.
        private readonly HashSet<(Vector2Int, Vector2Int)> _sealedOpenings = new();
        // The room's own walls with nothing behind them, by tile and side (MarkHull).
        private readonly HashSet<(Vector2Int, Vector2Int)> _hull = new();
        // The room's own walls shared with a room standing wall to wall with it (MarkSharedWall).
        private readonly HashSet<(Vector2Int, Vector2Int)> _sharedWalls = new();

        // Everything known per tile, as flat arrays over the footprint's bounds: the prop planner,
        // the sightlines and the reachability check (run for every prop tried) read these
        // thousands of times a room, so they need no hashing, and a copy is a few array copies.
        // Inner walls are stored on the tile below or left of them: _wallEast[i] is the edge
        // between tile i and the one east of it, _wallNorth[i] the one north of it.
        private readonly TileGrid _grid;
        private readonly bool[] _floor;
        private readonly RoomTileTags[] _tags;
        private readonly int[] _zones;
        private readonly bool[] _solid;
        // Tiles filled by a block of solid (TryAddBlock): zones run round them, not through.
        private readonly bool[] _blocks;
        private readonly bool[] _wallEast;
        private readonly bool[] _wallNorth;
        // The floor's levels, stairs, raised and sunken areas and decks.
        private readonly RoomLevels _levels;
        // How tall the prop on a tile stands above its floor (SetPropHeight), so low ones are seen
        // over (SightBlocking); infinite until said, as a prop of unknown height may be any height.
        private readonly float[] _propHeight;
        private int _solidCount;
        private int _blockedCount;
        // Whether the floor stays one piece (StaysConnected): asked for every prop tried.
        private readonly RoomReachability _reach;

        public RoomStructure(RoomFootprint footprint, float wallHeight) : this(footprint, wallHeight, new TileGrid(footprint.Bounds)) { }

        // On `grid` rather than the footprint's own bounds: a part of a room (PartOf) shares the
        // room's grid, so it is absorbed tile for tile.
        private RoomStructure(RoomFootprint footprint, float wallHeight, TileGrid grid)
        {
            Footprint  = footprint;
            WallHeight = wallHeight;

            _grid      = grid;
            _floor     = new bool[_grid.Count];
            _tags      = new RoomTileTags[_floor.Length];
            _zones     = new int[_floor.Length];
            _solid     = new bool[_floor.Length];
            _blocks    = new bool[_floor.Length];
            _wallEast  = new bool[_floor.Length];
            _wallNorth = new bool[_floor.Length];
            _levels    = new RoomLevels(_grid, wallHeight);
            _propHeight = new float[_floor.Length];
            System.Array.Fill(_propHeight, float.PositiveInfinity);
            foreach (Vector2Int tile in footprint.Tiles) _floor[IndexOf(tile)] = true;
            _reach     = new RoomReachability(this, _grid, _floor, _solid, _wallEast, _wallNorth);
        }

        public RoomFootprint Footprint  { get; private set; }
        public float         WallHeight { get; }

        public IReadOnlyList<StructurePillar> Pillars    => _pillars;
        public IReadOnlyList<StructureFixture> Fixtures  => _fixtures;
        public IReadOnlyList<PartitionEdge>   Partitions => _partitions;
        public IReadOnlyList<DiagonalWall>    Diagonals  => _diagonals;
        // Doorways cut through inner walls, framed by a lintel (Height = the clear height).
        public IReadOnlyList<PartitionEdge>   Openings   => _openings;
        // The floor tile inside each doorway.
        public IReadOnlyList<Vector2Int>      Entrances  => _entrances;
        // The entrances the floor may be raised in front of (AllowRaisedEntrance); none unless allowed.
        public IReadOnlyList<RaisableEntrance> RaisableEntrances => _raisable;
        // The walled-off places inside the room (rooms of a building, the streets round it), each
        // furnished by its own function. Empty for an ordinary room.
        public IReadOnlyList<StructureSpace> Spaces => _spaces;
        // Rooms a building's plan asked for that its floor had no space for (the Room Lab says so).
        public IReadOnlyList<string> LeftOut => _leftOut;
        // Parts of the room built as another world (WorldPocketBuilder: a cave mouth in the highlands).
        public IReadOnlyList<StructurePocket> Pockets => _pockets;
        // The floor tile inside the doorway a player comes in by (RoomFlowPlanner): null when no
        // doorway leads back toward Start (the Start room itself), so nothing reads the room's flow.
        public Vector2Int? Arrival { get; private set; }
        public int ZoneCount { get; private set; } = 1;
        // The levels this room's floor may take (AllowLevels); both 0 until allowed, so a room stays
        // flat. Decks above the floor (overpasses) aren't held to it, only to the ceiling (AllowsDeck).
        public int LowestLevel  => _levels.LowestLevel;
        public int HighestLevel => _levels.HighestLevel;
        // The raised and sunken parts of the floor, with their stairs.
        public IReadOnlyList<ElevatedArea> Elevations => _levels.Elevations;
        public bool HasElevation => _levels.Elevations.Count > 0 || _levels.HasGround;
        // Whether the floor is rolling ground (TrySetGround: BIO's highlands).
        public bool HasGround => _levels.HasGround;
        // Whether this tile is rolling ground: in a room with a pocket, part of the floor may be.
        public bool IsGround(Vector2Int tile) => Contains(tile) && _levels.IsGround(tile);
        // Rolling ground's detail finer than its levels (GroundSurface), or null.
        public GroundRelief Relief { get; private set; }
        // Decks crossing the room above its floor (TryAddOverpass).
        public IReadOnlyList<Overpass> Overpasses => _levels.Overpasses;
        // The zone with the most floor (0 when the room is one zone).
        public int LargestZone { get; private set; }

        // Whether the tile is part of this room's floor (the footprint's tiles, without hashing).
        public bool Contains(Vector2Int tile) => InBounds(tile) && _floor[IndexOf(tile)];

        // An independent copy, to try a furnishing on without touching this structure.
        public RoomStructure Copy()
        {
            var copy = new RoomStructure(Footprint, WallHeight, _grid);
            copy._pillars.AddRange(_pillars);
            copy._features.AddRange(_features);
            copy._fixtures.AddRange(_fixtures);
            copy._partitions.AddRange(_partitions);
            copy._diagonals.AddRange(_diagonals);
            foreach (var (half, height) in _halfProps) copy._halfProps[half] = height;
            copy._slantedWalls.AddRange(_slantedWalls);
            copy._openings.AddRange(_openings);
            copy._entrances.AddRange(_entrances);
            copy._raisable.AddRange(_raisable);
            copy._spaces.AddRange(_spaces);
            copy._leftOut.AddRange(_leftOut);
            copy._pockets.AddRange(_pockets);
            _levels.CopyTo(copy._levels);
            copy._sealedOpenings.UnionWith(_sealedOpenings);
            copy._hull.UnionWith(_hull);
            copy._sharedWalls.UnionWith(_sharedWalls);
            System.Array.Copy(_zones, copy._zones, _zones.Length);
            System.Array.Copy(_blocks, copy._blocks, _blocks.Length);
            System.Array.Copy(_wallEast, copy._wallEast, _wallEast.Length);
            System.Array.Copy(_wallNorth, copy._wallNorth, _wallNorth.Length);
            copy._blockedCount = _blockedCount;
            copy.Arrival       = Arrival;
            copy.ZoneCount     = ZoneCount;
            copy.LargestZone   = LargestZone;
            copy.Relief        = Relief;
            copy.TakeFloorFrom(this);
            if (_reach.KnownWhole) copy._reach.Know();
            return copy;
        }

        // Takes on another structure's tags and taken floor: a copy of this room that was
        // furnished (or tried) on its own, kept as the real thing. Walls, pillars and zones are
        // left as they are, so `other` must have been copied from this structure.
        public void TakeFloorFrom(RoomStructure other)
        {
            if (other._tags.Length != _tags.Length) throw new System.ArgumentException("Not a copy of this room.", nameof(other));
            System.Array.Copy(other._tags, _tags, _tags.Length);
            System.Array.Copy(other._solid, _solid, _solid.Length);
            System.Array.Copy(other._propHeight, _propHeight, _propHeight.Length);
            _solidCount = other._solidCount;
            _reach.Forget();
        }

        public RoomTileTags TagsAt(Vector2Int tile) => InBounds(tile) ? _tags[IndexOf(tile)] : RoomTileTags.None;
        public bool Has(Vector2Int tile, RoomTileTags tags) => (TagsAt(tile) & tags) != 0;

        // Tiles outside the footprint's bounds carry no tags: tagging one does nothing.
        public void Tag(Vector2Int tile, RoomTileTags tags)
        {
            if (!InBounds(tile)) return;
            int index = IndexOf(tile);
            RoomTileTags before = _tags[index];
            _tags[index] = before | tags;

            bool becameSolid = (before & Solid) == 0 && (tags & Solid) != 0;
            if (!becameSolid || !_floor[index]) return;
            _solid[index] = true;
            _solidCount++;
            _reach.Forget();
        }

        public void AddEntrance(Vector2Int tile)
        {
            if (!_entrances.Contains(tile)) _entrances.Add(tile);
        }

        // Lets the floor in front of an entrance be raised up to `highest` levels (RaisableEntrance),
        // so its doorway opens onto a landing; `outward` is the side of it the doorway is on.
        public void AllowRaisedEntrance(Vector2Int entrance, Vector2Int outward, int highest)
        {
            if (highest <= 0 || !_entrances.Contains(entrance)) return;
            _raisable.RemoveAll(raisable => raisable.Tile == entrance);
            _raisable.Add(new RaisableEntrance(entrance, outward, highest));
        }

        // One of the entrances: the one the player arrives by. The planner sets it before the
        // structure rules run, and RoomFlowPlanner.Mark again with the threshold and goal.
        public void SetArrival(Vector2Int entrance)
        {
            if (!_entrances.Contains(entrance)) throw new System.ArgumentException("The arrival must be one of the room's entrances.", nameof(entrance));
            Arrival = entrance;
        }

        // Which part of the room a tile is in, once inner walls have split it (0 when none).
        public int ZoneOf(Vector2Int tile) => InBounds(tile) ? _zones[IndexOf(tile)] : 0;

        // Floor nothing has claimed: not a route, doorway, centre spot or pillar.
        public bool IsOpen(Vector2Int tile) => Contains(tile) && !Has(tile, KeepClear);

        // Whether an inner wall stands between two neighbouring tiles (false for tiles that
        // aren't neighbours).
        public bool IsPartitioned(Vector2Int a, Vector2Int b)
        {
            if (_blockedCount == 0 || !TryEdge(a, b, out bool[] walls, out int index)) return false;
            return walls[index];
        }

        // Floor nothing has built on or reserved: room for a new prop.
        public bool IsFree(Vector2Int tile) => Contains(tile) && !Has(tile, Taken);

        // Whether a wall (the room's or an inner one) stands on this side of the tile.
        public bool IsWall(Vector2Int tile, Vector2Int side) =>
            !Contains(tile + side) || IsPartitioned(tile, tile + side);

        // Whether the room's own wall on this side of the tile has nothing behind it: no room,
        // corridor or stairwell, so a door there could lead somewhere out of sight. Known once the
        // level is laid out (LevelLayoutBuilder); a room on its own has none.
        public bool IsHull(Vector2Int tile, Vector2Int side) => _hull.Contains((tile, side));

        public void MarkHull(Vector2Int tile, Vector2Int side)
        {
            if (Contains(tile) && !Contains(tile + side)) _hull.Add((tile, side));
        }

        // Whether the room's own wall on this side of the tile is shared with another room's floor
        // behind it (rooms wall to wall): like an inner wall, it stands half on this room's floor,
        // its face in from the tile's edge. Known once the level is laid out (LevelLayoutBuilder).
        public bool IsSharedWall(Vector2Int tile, Vector2Int side) => _sharedWalls.Contains((tile, side));

        public void MarkSharedWall(Vector2Int tile, Vector2Int side)
        {
            if (Contains(tile) && !Contains(tile + side)) _sharedWalls.Add((tile, side));
        }

        // Takes the tiles for `tag` (Structure or Prop) if they are all free and the room stays
        // whole: every other free tile still reachable from every doorway, no doorway blocked.
        public bool TryClaim(IReadOnlyList<Vector2Int> tiles, RoomTileTags tag)
        {
            foreach (Vector2Int tile in tiles)
                if (!IsFree(tile)) return false;
            if (!StaysConnected(tiles)) return false;

            foreach (Vector2Int tile in tiles) Tag(tile, tag);
            // Just checked: the floor left is one piece.
            _reach.Know();
            return true;
        }

        // Gives tiles back that a prop stood on, so it can be moved. Frees them for good: unlike
        // TryClaim there is nothing to check, as taking floor away is the only thing that can cut a room.
        public void Release(IReadOnlyList<Vector2Int> tiles, RoomTileTags tag)
        {
            foreach (Vector2Int tile in tiles)
            {
                if (!InBounds(tile)) continue;
                int index = IndexOf(tile);
                _tags[index] &= ~tag;
                if ((tag & RoomTileTags.Prop) != 0) _propHeight[index] = float.PositiveInfinity;
                if (!_solid[index] || (_tags[index] & Solid) != 0) continue;
                _solid[index] = false;
                _solidCount--;
                _reach.Forget();
            }
        }

        // How tall the prop on a tile stands above its floor: 0 with no prop, infinite when nobody
        // said (SetPropHeight).
        public float PropHeightAt(Vector2Int tile) =>
            Has(tile, RoomTileTags.Prop) ? _propHeight[IndexOf(tile)] : 0f;

        // Says how tall the prop on a tile stands (PropHeights), once it has claimed the tile.
        public void SetPropHeight(Vector2Int tile, float height)
        {
            if (InBounds(tile)) _propHeight[IndexOf(tile)] = Mathf.Max(0f, height);
        }

        // Whether every free tile can still be walked to from every doorway if `claimed` were
        // taken too (a room with no doorway starts from its first free tile). The walk starts at
        // one doorway only, so the others count among the free tiles it has to reach: starting
        // from all of them at once would pass a room cut into pieces that each keep a doorway.
        // Walking goes side to side, and round a corner through a diagonal wall's open half (CanPassHalf).
        public bool StaysConnected(IReadOnlyList<Vector2Int> claimed) =>
            EntrancesOpen(claimed) && _reach.StaysWhole(claimed, FirstEntrance, FreeCount);

        // Whether every doorway's tile is still free of solids with `claimed` taken.
        private bool EntrancesOpen(IReadOnlyList<Vector2Int> claimed)
        {
            foreach (Vector2Int entrance in _entrances)
                if (Includes(claimed, entrance) || Has(entrance, Solid)) return false;
            return true;
        }

        // Where a walk through the room starts: its first doorway (null: any free tile).
        private Vector2Int? FirstEntrance => _entrances.Count > 0 ? _entrances[0] : null;
        private int FreeCount => Footprint.Count - _solidCount;

        // Whether walking between two side-by-side tiles crosses between their levels (RoomReachability).
        internal bool JoinsLevels(Vector2Int a, Vector2Int b) => _levels.Join(a, b);

        internal bool HasDiagonals => _diagonals.Count > 0;

        private int IndexOf(Vector2Int tile) => _grid.IndexOf(tile);

        private bool InBounds(Vector2Int tile) => _grid.Contains(tile);

        // The wall array and index holding the edge between two neighbouring tiles.
        private bool TryEdge(Vector2Int a, Vector2Int b, out bool[] walls, out int index)
        {
            Vector2Int low = a.x < b.x || a.y < b.y ? a : b;
            Vector2Int step = (a.x < b.x || a.y < b.y ? b : a) - low;
            walls = step == Vector2Int.right ? _wallEast : step == Vector2Int.up ? _wallNorth : null;
            index = walls != null && InBounds(low) ? IndexOf(low) : -1;
            return index >= 0;
        }

        private void SetPartitioned(Vector2Int a, Vector2Int b, bool blocked)
        {
            if (!TryEdge(a, b, out bool[] walls, out int index) || walls[index] == blocked) return;
            walls[index] = blocked;
            _blockedCount += blocked ? 1 : -1;
            _reach.Forget();
        }

    }
}
