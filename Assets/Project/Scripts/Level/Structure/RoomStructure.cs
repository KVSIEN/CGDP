using System.Collections.Generic;
using CGD.Algorithms;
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
    public class RoomStructure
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

        // --- Parts built on their own (WorldPocketBuilder) ------------------------------

        // Takes `tiles` (free floor) out of the room until TakeBackSetAside: whatever is built
        // meanwhile (a world's outside) sees no floor there and leaves them as they were.
        public void SetAside(IReadOnlyCollection<Vector2Int> tiles)
        {
            if (_wholeFootprint != null) throw new System.InvalidOperationException("Part of the room is already set aside.");
            foreach (Vector2Int tile in tiles)
                if (!IsFree(tile)) throw new System.ArgumentException($"{tile} is not free floor.", nameof(tiles));

            _wholeFootprint = Footprint;
            _reach.Forget();
            _setAsideTags = new Dictionary<int, RoomTileTags>(tiles.Count);
            Footprint = Footprint.Without(tiles);
            foreach (Vector2Int tile in tiles)
            {
                int index = IndexOf(tile);
                _floor[index] = false;
                _setAsideTags[index] = _tags[index];
            }
        }

        // The floor set aside is the room's again, as bare as it was: whatever was tagged on it
        // meanwhile (a rule marking round its own work) is undone.
        public void TakeBackSetAside()
        {
            if (_wholeFootprint == null) return;
            _reach.Forget();
            foreach (Vector2Int tile in _wholeFootprint.Tiles) _floor[IndexOf(tile)] = true;
            foreach (var (index, tags) in _setAsideTags) _tags[index] = tags;
            Footprint = _wholeFootprint;
            _wholeFootprint = null;
            _setAsideTags = null;
        }

        public void RemoveEntrance(Vector2Int tile)
        {
            _entrances.Remove(tile);
            _raisable.RemoveAll(raisable => raisable.Tile == tile);
            if (Arrival == tile) Arrival = null;
        }

        // A bare structure for `area` of this room (its floor tiles there), on this room's grid, its
        // walls as high and its floor allowed the same levels: built on its own, then Absorbed.
        public RoomStructure PartOf(RectInt area)
        {
            var tiles = new List<Vector2Int>();
            foreach (Vector2Int tile in area.allPositionsWithin)
                if (Contains(tile)) tiles.Add(tile);
            var part = new RoomStructure(new RoomFootprint(tiles), WallHeight, _grid);
            part.AllowLevels(LowestLevel, HighestLevel);
            return part;
        }

        // Takes in what was built on a part of this room (PartOf), tile for tile: its tags, solid
        // floor, blocks, walls, levels, ground and relief, and its pillars, fixtures, walls, doorways,
        // spaces and pockets. Its entrances and arrival were its own and are left out. Zones are
        // assigned afresh afterwards (AssignZones). The part's floor must be bare here.
        public void Absorb(RoomStructure part)
        {
            if (!part._grid.Bounds.Equals(_grid.Bounds)) throw new System.ArgumentException("Not a part of this room.", nameof(part));
            _reach.Forget();

            foreach (Vector2Int tile in part.Footprint.Tiles)
            {
                int index = IndexOf(tile);
                _tags[index] |= part._tags[index];
                _propHeight[index] = part._propHeight[index];
                _blocks[index] |= part._blocks[index];
                if (part._solid[index] && !_solid[index] && _floor[index])
                {
                    _solid[index] = true;
                    _solidCount++;
                }
            }
            AbsorbWalls(part._wallEast, _wallEast);
            AbsorbWalls(part._wallNorth, _wallNorth);
            _levels.Absorb(part._levels, part.Footprint.Tiles);
            Relief ??= part.Relief;

            _pillars.AddRange(part._pillars);
            _features.AddRange(part._features);
            _fixtures.AddRange(part._fixtures);
            _partitions.AddRange(part._partitions);
            _diagonals.AddRange(part._diagonals);
            foreach (var (half, height) in part._halfProps) _halfProps[half] = height;
            _openings.AddRange(part._openings);
            _sealedOpenings.UnionWith(part._sealedOpenings);
            _spaces.AddRange(part._spaces);
            _leftOut.AddRange(part._leftOut);
            _pockets.AddRange(part._pockets);
        }

        private void AbsorbWalls(bool[] from, bool[] into)
        {
            for (int i = 0; i < from.Length; i++)
            {
                if (!from[i] || into[i]) continue;
                into[i] = true;
                _blockedCount++;
            }
        }

        public void AddPocket(StructurePocket pocket) => _pockets.Add(pocket);

        // The pocket covering this tile, or null.
        public StructurePocket? PocketAt(Vector2Int tile)
        {
            foreach (StructurePocket pocket in _pockets)
                if (pocket.Area.Contains(tile)) return pocket;
            return null;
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

        // A free-standing pillar takes the tile it stands on, which must be open and not cut
        // the room in two. One set into the walls (freeStanding = false) takes no floor. A height
        // under the room's wall height makes a broken stump.
        public bool TryAddPillar(Vector2 position, float width, GameObject prefab, bool freeStanding = true, float height = 0f)
        {
            var tile = new Vector2Int(Mathf.FloorToInt(position.x), Mathf.FloorToInt(position.y));
            if (freeStanding)
            {
                if (!IsOpen(tile) || !TryClaim(new[] { tile }, RoomTileTags.Structure)) return false;
            }
            _pillars.Add(new StructurePillar(position, width, prefab, height, freeStanding));
            return true;
        }

        // A block of solid filling `tile` (StructurePillar.Block: a cave's rock), on open floor and
        // only where the room stays whole. Unlike a column it stays put when walls go up beside it.
        public bool TryAddBlock(Vector2Int tile, float width, GameObject prefab) => TryAddBlocks(new[] { tile }, width, prefab);

        // Blocks filling every one of `tiles` (TryAddBlock), all together or none: a tower's core.
        public bool TryAddBlocks(IReadOnlyList<Vector2Int> tiles, float width, GameObject prefab)
        {
            foreach (Vector2Int tile in tiles)
                if (!IsOpen(tile)) return false;
            if (!TryClaim(tiles, RoomTileTags.Structure)) return false;
            foreach (Vector2Int tile in tiles)
            {
                _pillars.Add(new StructurePillar(tile + Vector2.one * 0.5f, width, prefab, block: true));
                _blocks[IndexOf(tile)] = true;
            }
            return true;
        }

        // Takes blocks put up by TryAddBlocks down again, freeing their floor: for a piece that
        // turned out not to fit after its blocks stood.
        public void RemoveBlocks(IReadOnlyList<Vector2Int> tiles)
        {
            Release(tiles, RoomTileTags.Structure);
            foreach (Vector2Int tile in tiles)
            {
                _blocks[IndexOf(tile)] = false;
                _pillars.RemoveAll(pillar => pillar.Block && pillar.Position == tile + Vector2.one * 0.5f);
            }
        }

        // The world features its sites tried to build, in order (WorldSite.TryBuild).
        public IReadOnlyList<FeatureTry> Features => _features;

        // Notes a feature a site tried, and whether it stood.
        public void NoteFeature(WorldFeature feature, SiteSlot slot, bool stood) => _features.Add(new FeatureTry(feature, slot, stood));

        // A prop stood at a set spot (StructureFixture). It takes no floor: the caller keeps what it needs clear.
        public void AddFixture(StructureFixture fixture) => _fixtures.Add(fixture);

        // Whether a fixture already stands in `tile`: on its floor, over it or on one of its
        // walls. Fixtures that take no floor (a gate over a path, pipes on an alley's wall) are
        // only found this way, so two features laying along the same tiles don't stand one in the other.
        public bool HasFixtureIn(Vector2Int tile)
        {
            foreach (StructureFixture fixture in _fixtures)
                if (Vector2Int.FloorToInt(fixture.Position) == tile) return true;
            return false;
        }

        // A prop of `height` metres stood on the middle of `tile`, a tile it has claimed (TryClaim
        // with Prop), its +Z toward `facing`: seen over or cover, as its height says.
        public void StandFixture(Vector2Int tile, Vector2Int facing, GameObject prefab, float height)
        {
            SetPropHeight(tile, height);
            AddFixture(new StructureFixture(tile + Vector2.one * 0.5f, facing, prefab));
        }

        // Moves the free-standing columns a full-height inner or 45° wall passes closer to than a
        // tile from their middle: a column squeezed against a wall reads as a mistake, never as
        // built. Each steps to the nearest open floor clear of walls and other columns, on its own
        // floor level, as long as the room stays whole; one with nowhere to go is taken away, its
        // tile free floor again. Low walls and counters may run past a column, as a row of slot
        // banks does. Returns how many were taken away.
        public int MovePillarsOffWalls()
        {
            int removed = 0;
            for (int i = _pillars.Count - 1; i >= 0; i--)
            {
                StructurePillar pillar = _pillars[i];
                if (!pillar.FreeStanding || pillar.Block || !HasWallWithin(pillar.Position, PillarWallReach)) continue;
                Vector2Int from = Vector2Int.FloorToInt(pillar.Position);
                Release(new[] { from }, RoomTileTags.Structure);
                if (TryFindPillarStep(pillar, i, LevelOf(from), out Vector2 to))
                {
                    _pillars[i] = new StructurePillar(to, pillar.Width, pillar.Prefab, pillar.Height);
                    continue;
                }
                _pillars.RemoveAt(i);
                removed++;
            }
            return removed;
        }

        // How close a full-height wall may pass to a column's middle, in tiles.
        private const float PillarWallReach = 1f;
        // How close two columns may stand once one has moved, middle to middle.
        private const float PillarSpacing = 1.5f;

        // Nearest first, and among equally near the step leaving the column farthest from a wall.
        private static readonly Vector2Int[][] PillarSteps =
        {
            new[] { Vector2Int.up, Vector2Int.down, Vector2Int.left, Vector2Int.right },
            new[] { new Vector2Int(1, 1), new Vector2Int(-1, 1), new Vector2Int(1, -1), new Vector2Int(-1, -1) },
            new[] { new Vector2Int(0, 2), new Vector2Int(0, -2), new Vector2Int(-2, 0), new Vector2Int(2, 0) },
        };

        // Claims the tile it steps to.
        private bool TryFindPillarStep(StructurePillar pillar, int index, int level, out Vector2 to)
        {
            foreach (Vector2Int[] ring in PillarSteps)
            {
                to = default;
                float clearest = 0f;
                foreach (Vector2Int step in ring)
                {
                    Vector2 at = pillar.Position + step;
                    Vector2Int tile = Vector2Int.FloorToInt(at);
                    if (!IsOpen(tile) || Has(tile, RoomTileTags.Edge) || LevelOf(tile) != level || HasPillarNear(at, index)) continue;
                    float clear = WallDistance(at);
                    if (clear >= PillarWallReach && clear > clearest) { clearest = clear; to = at; }
                }
                if (clearest > 0f && TryClaim(new[] { Vector2Int.FloorToInt(to) }, RoomTileTags.Structure)) return true;
            }
            to = default;
            return false;
        }

        private bool HasPillarNear(Vector2 point, int except)
        {
            for (int i = 0; i < _pillars.Count; i++)
                if (i != except && _pillars[i].FreeStanding && Vector2.Distance(_pillars[i].Position, point) < PillarSpacing) return true;
            return false;
        }

        // Whether a full-height inner or 45° wall passes within `reach` tiles of a point.
        private bool HasWallWithin(Vector2 point, float reach) => WallDistance(point) < reach;

        // How far the nearest full-height inner or 45° wall passes from a point, in tiles; infinite with none.
        private float WallDistance(Vector2 point)
        {
            float nearest = float.PositiveInfinity;
            foreach (PartitionEdge edge in _partitions)
            {
                if (CoverHeights.IsLow(edge.Height)) continue;
                // The edge between the two tiles: one tile long, on their shared side.
                Vector2 middle = (Vector2)(edge.Tile + edge.Other) * 0.5f + Vector2.one * 0.5f;
                var along = new Vector2(edge.Side.y, edge.Side.x) * 0.5f;
                nearest = Mathf.Min(nearest, DistanceToSegment(point, middle - along, middle + along));
            }
            foreach (DiagonalWall wall in _diagonals)
                if (!CoverHeights.IsLow(wall.Height)) nearest = Mathf.Min(nearest, DistanceToSegment(point, wall.From, wall.To));
            return nearest;
        }

        private static float DistanceToSegment(Vector2 point, Vector2 from, Vector2 to)
        {
            Vector2 along = to - from;
            float t = Mathf.Clamp01(Vector2.Dot(point - from, along) / along.sqrMagnitude);
            return Vector2.Distance(point, from + along * t);
        }

        // Stands 45° walls across tiles (DiagonalWall), all or none: each on open floor (no route,
        // doorway front, centre spot, stairs or anything built or put down), one to a tile, and
        // only if the room stays whole with their tiles taken. Each tile becomes Structure.
        public bool TryAddDiagonals(IReadOnlyList<DiagonalWall> walls)
        {
            if (walls == null || walls.Count == 0) return false;

            var tiles = new List<Vector2Int>(walls.Count);
            foreach (DiagonalWall wall in walls)
            {
                if (!IsOpen(wall.Tile) || Includes(tiles, wall.Tile)) return false;
                tiles.Add(wall.Tile);
            }
            // Listed first, so the room is judged whole with walking round them through their halves.
            _diagonals.AddRange(walls);
            _reach.Forget();
            if (TryClaim(tiles, RoomTileTags.Structure)) return true;
            _diagonals.RemoveRange(_diagonals.Count - walls.Count, walls.Count);
            _reach.Forget();
            return false;
        }

        public IReadOnlyList<(Vector2 from, Vector2 to)> SlantedWalls => _slantedWalls;

        // Takes the room's outline (RoomOutline, floor on the left of each piece) and keeps the
        // pieces that leave the tile edges.
        public void SetOutline(IEnumerable<(Vector2 from, Vector2 to)> segments)
        {
            _slantedWalls.Clear();
            foreach (var (from, to) in segments)
                if (!Mathf.Approximately(from.x, to.x) && !Mathf.Approximately(from.y, to.y)) _slantedWalls.Add((from, to));
        }

        // A prop standing in one half of a diagonal wall's tile (DiagonalWall), the half facing
        // `normal`, `height` metres tall: one to a half. Takes no floor of the grid, which the wall
        // already holds.
        public bool TryAddHalfProp(Vector2Int tile, Vector2Int normal, float height)
        {
            if (!TryGetDiagonal(tile, out DiagonalWall wall) || wall.NormalToward(tile + DiagonalWall.SidesOf(normal).Item1) != normal) return false;
            if (_halfProps.ContainsKey((tile, normal))) return false;
            _halfProps[(tile, normal)] = Mathf.Max(0f, height);
            return true;
        }

        public bool HasHalfProp(Vector2Int tile, Vector2Int normal) => _halfProps.ContainsKey((tile, normal));

        // How tall the prop in a half stands above the floor (0 with none).
        public float HalfPropHeight(Vector2Int tile, Vector2Int normal) =>
            _halfProps.TryGetValue((tile, normal), out float height) ? height : 0f;

        // Whether someone walks from `from` round a corner to `to` through the open half of the
        // diagonal wall's tile between them: `to` a diagonal step from `from`, the tile at one
        // of the two ways round holding a diagonal whose half opens onto both, all three on one
        // level and no inner wall across either edge.
        public bool CanPassHalf(Vector2Int from, Vector2Int to)
        {
            Vector2Int step = to - from;
            if (_diagonals.Count == 0 || Mathf.Abs(step.x) != 1 || Mathf.Abs(step.y) != 1) return false;
            foreach (Vector2Int via in new[] { from + new Vector2Int(step.x, 0), from + new Vector2Int(0, step.y) })
            {
                if (!TryGetDiagonal(via, out DiagonalWall wall) || !wall.SameHalf(from - via, to - via)) continue;
                if (LevelOf(from) != LevelOf(via) || LevelOf(to) != LevelOf(via)) continue;
                if (IsPartitioned(from, via) || IsPartitioned(via, to)) continue;
                return true;
            }
            return false;
        }

        // The diagonal wall across a tile, if one stands there.
        public bool TryGetDiagonal(Vector2Int tile, out DiagonalWall wall)
        {
            foreach (DiagonalWall diagonal in _diagonals)
                if (diagonal.Tile == tile)
                {
                    wall = diagonal;
                    return true;
                }
            wall = default;
            return false;
        }

        private static bool Includes(IReadOnlyList<Vector2Int> tiles, Vector2Int tile)
        {
            for (int i = 0; i < tiles.Count; i++)
                if (tiles[i] == tile) return true;
            return false;
        }

        // Adds the edges only if the room stays whole: every free tile (pillars and props counted
        // as in the way) still reachable from every doorway. An edge holds one thing: where a
        // wall already stands, the taller of the two is kept, so a half wall never stands inside
        // a full one; where a doorway stands, it is left open and the rest of the walls go up.
        public bool TryAddPartition(IReadOnlyList<PartitionEdge> edges)
        {
            bool wasWhole = _reach.KnownWhole;
            // Only edges that weren't walled already are taken back if the room would split.
            var added = new List<PartitionEdge>(edges.Count);
            foreach (PartitionEdge edge in edges)
            {
                if (IsPartitioned(edge.Tile, edge.Other) || HasOpening(edge.Tile, edge.Other)) continue;
                SetPartitioned(edge.Tile, edge.Other, true);
                added.Add(edge);
            }
            if (EntrancesOpen(System.Array.Empty<Vector2Int>()) && _reach.StaysWholeAcross(added, wasWhole, FirstEntrance, FreeCount))
            {
                foreach (PartitionEdge edge in edges)
                    if (!HasOpening(edge.Tile, edge.Other)) KeepTallerWall(edge);
                return true;
            }
            foreach (PartitionEdge edge in added) SetPartitioned(edge.Tile, edge.Other, false);
            // As it was before the walls went up.
            if (wasWhole) _reach.Know();
            return false;
        }

        // Puts `edge` on its tile edge, or, where a wall already stands there, keeps the taller
        // one: it divides zones if either did, and keeps the standing wall's gap while that
        // still fits.
        private void KeepTallerWall(PartitionEdge edge)
        {
            int index = WallIndex(edge.Tile, edge.Other);
            if (index < 0)
            {
                _partitions.Add(edge);
                return;
            }

            PartitionEdge standing = _partitions[index];
            PartitionEdge taller = WallTop(edge) > WallTop(standing) ? edge : standing;
            WallGap gap = WallGaps.Fits(standing.Gap, taller.Height, WallHeight) ? standing.Gap : WallGap.None;
            _partitions[index] = new PartitionEdge(taller.Tile, taller.Other, taller.Height,
                                                   edge.DividesZones || standing.DividesZones, taller.HasDoor, gap, taller.Look);
        }

        // How tall an inner wall stands (a full-height one, Height 0, the room's wall height).
        private float WallTop(PartitionEdge edge) => edge.Height > 0f ? Mathf.Min(edge.Height, WallHeight) : WallHeight;

        // Cuts a window or a crawlspace through the inner wall between two neighbouring tiles. Only
        // through a wall tall enough to keep a lintel over it, between two floor tiles on the same
        // level, and not where it already has one. The edge stays walled: nobody walks through it
        // upright, so the room's reachability, zones and routes don't change.
        public bool TryCutGap(Vector2Int a, Vector2Int b, WallGap gap)
        {
            if (gap == WallGap.None || !Contains(a) || !Contains(b) || !IsPartitioned(a, b) || LevelOf(a) != LevelOf(b)) return false;

            int index = WallIndex(a, b);
            if (index < 0) return false;
            PartitionEdge edge = _partitions[index];
            if (edge.Gap != WallGap.None || !WallGaps.Fits(gap, edge.Height, WallHeight)) return false;

            _partitions[index] = edge.WithGap(gap);
            return true;
        }

        // The opening cut through the inner wall between two tiles (None for no wall, or a solid one).
        public WallGap GapOn(Vector2Int a, Vector2Int b)
        {
            if (!IsPartitioned(a, b)) return WallGap.None;
            int index = WallIndex(a, b);
            return index < 0 ? WallGap.None : _partitions[index].Gap;
        }

        // Where in Partitions the inner wall between two tiles is (-1 for none): an edge holds one.
        private int WallIndex(Vector2Int a, Vector2Int b)
        {
            for (int i = 0; i < _partitions.Count; i++)
                if (SameEdge(_partitions[i], a, b)) return i;
            return -1;
        }

        private static bool SameEdge(PartitionEdge edge, Vector2Int a, Vector2Int b) =>
            (edge.Tile == a && edge.Other == b) || (edge.Tile == b && edge.Other == a);

        // `separatesZones`: the doorway joins two places that stay separate zones (a classroom and
        // its hall), unlike a gap in a divider, which keeps the room's two halves one space.
        // Nothing is opened where a wall or a doorway already stands: the room was found whole
        // with that wall in place, so the doorway isn't needed to reach anything.
        public void AddOpening(PartitionEdge opening, bool separatesZones = false)
        {
            if (IsPartitioned(opening.Tile, opening.Other) || HasOpening(opening.Tile, opening.Other)) return;
            _openings.Add(opening);
            if (separatesZones) _sealedOpenings.Add(Key(opening.Tile, opening.Other));
        }

        // Whether a doorway (Openings) stands on the edge between two tiles.
        private bool HasOpening(Vector2Int a, Vector2Int b)
        {
            foreach (PartitionEdge opening in _openings)
                if (SameEdge(opening, a, b)) return true;
            return false;
        }

        // Marks the zone holding `tile` as a place of its own, to be furnished by `function`.
        // Call before AssignZones or after: the zone is looked up from the tile when needed.
        // `area`: the tiles it covers, when it is a rectangle (shown as its own label in the overview).
        // `roofed`: the space is a building standing in an open-air room, so it gets a roof.
        // `annex`: a hut or kiosk standing in a room that stays its own place round it.
        public void AddSpace(Vector2Int tile, RoomFunction function, string name, RoomLayout layout = null, bool roofed = false,
                             bool annex = false, RectInt? area = null, float storeyHeight = 0f) =>
            _spaces.Add(new StructureSpace(tile, function, name, layout, roofed, annex, area, storeyHeight));

        // The place with a known area that covers this tile (the smallest first), or null.
        public StructureSpace? SpaceAt(Vector2Int tile)
        {
            StructureSpace? found = null;
            foreach (StructureSpace space in _spaces)
                if (space.Covers(tile) && (!found.HasValue || space.Area.width * space.Area.height < found.Value.Area.width * found.Value.Area.height))
                    found = space;
            return found;
        }

        // The zones of the room's own floor when annexes stand in it: every zone but theirs.
        // Null when there is no annex (the whole room). Needs the zones assigned.
        public ICollection<int> ZonesOutsideAnnexes()
        {
            HashSet<int> annexZones = null;
            foreach (StructureSpace space in _spaces)
                if (space.Annex) (annexZones ??= new HashSet<int>()).Add(ZoneOf(space.Tile));
            if (annexZones == null) return null;

            var open = new HashSet<int>();
            for (int zone = 0; zone < ZoneCount; zone++)
                if (!annexZones.Contains(zone)) open.Add(zone);
            return open;
        }

        public void NoteLeftOut(string room) => _leftOut.Add(room);

        // Whether any space or pocket has a roof of its own.
        public bool HasRoofs
        {
            get
            {
                foreach (StructureSpace space in _spaces)
                    if (space.Roofed) return true;
                foreach (StructurePocket pocket in _pockets)
                    if (pocket.Roofed) return true;
                return false;
            }
        }

        // Whether the tile is under a roof of its own: in a roofed space (a building) or a roofed
        // pocket (a cave mouth in the highlands). Needs the zones assigned.
        public bool IsRoofed(Vector2Int tile) =>
            Contains(tile) && (PocketAt(tile) is { Roofed: true } || IsInRoofedSpace(tile));

        // Whether the tile is inside a roofed space: a building standing in the room, as opposed to
        // a pocket whose whole world lies under its roof. What covers open ground stops at the one
        // and not the other. Needs the zones assigned.
        public bool IsInRoofedSpace(Vector2Int tile)
        {
            if (_spaces.Count == 0 || !Contains(tile)) return false;

            int zone = ZoneOf(tile);
            foreach (StructureSpace space in _spaces)
                if (space.Roofed && ZoneOf(space.Tile) == zone) return true;
            return false;
        }

        // The smallest rectangle holding every tile of the zone `tile` is in. Needs the zones assigned.
        public bool TryZoneBounds(Vector2Int tile, out RectInt bounds)
        {
            int zone = ZoneOf(tile);
            Vector2Int min = new(int.MaxValue, int.MaxValue), max = new(int.MinValue, int.MinValue);
            foreach (Vector2Int other in Footprint.Tiles)
            {
                if (ZoneOf(other) != zone) continue;
                min = Vector2Int.Min(min, other);
                max = Vector2Int.Max(max, other);
            }
            bounds = min.x > max.x ? default : new RectInt(min, max - min + Vector2Int.one);
            return min.x <= max.x;
        }

        // Where the roof over this tile is: its building's storey height when the building has one
        // and it is lower than the room's walls, else the room's wall height. A pocket's roof is
        // the room's, so only a roofed space can lower it. Needs the zones assigned.
        public float RoofHeight(Vector2Int tile)
        {
            if (!Contains(tile)) return WallHeight;

            int zone = ZoneOf(tile);
            foreach (StructureSpace space in _spaces)
                if (space.Roofed && space.StoreyHeight > 0f && ZoneOf(space.Tile) == zone) return Mathf.Min(space.StoreyHeight, WallHeight);
            return WallHeight;
        }

        // Whether an inner wall can't stand on the edge between two tiles: a route crosses it, or
        // a doorway or pillar is right beside it.
        public bool EdgeMustStayOpen(Vector2Int a, Vector2Int b)
        {
            const RoomTileTags Beside = RoomTileTags.NearDoor | RoomTileTags.Structure | RoomTileTags.Stairs | RoomTileTags.Landing;
            return (Has(a, RoomTileTags.Walkway) && Has(b, RoomTileTags.Walkway)) || Has(a, Beside) || Has(b, Beside);
        }

        // --- Levels ---------------------------------------------------------------------

        // Lets the floor take levels from `lowest` to `highest` (clamped to RoomElevation's), so
        // elevation rules may raise or sink parts of it. Level 0 is always allowed.
        public void AllowLevels(int lowest, int highest) => _levels.Allow(lowest, highest);

        // Whether the room's floor can stand at `level`: one the room allows, with Headroom under
        // the ceiling. Every rule that raises or sinks floor goes through it.
        public bool AllowsFloor(int level) => _levels.AllowsFloor(level);

        // Whether a deck can stand at `level`: anywhere the ceiling leaves Headroom over it. Decks
        // are a layer of their own over the floor (footbridges, and later balconies and upper
        // decks), so a room whose floor keeps within a level of its doorways can still have them
        // higher up, as high as the room is tall.
        public bool AllowsDeck(int level) => _levels.AllowsDeck(level);

        // The most tiers a feature stepping `direction` (+1 up, -1 down) from the doorways' level
        // can have here, up to `wanted`, each `rise` levels over the one before it; 0 when not even one stands.
        public int TiersAllowed(int direction, int wanted, int rise = 1) => _levels.TiersAllowed(direction, wanted, rise);

        // The tile's floor level (0 off the floor).
        public int LevelOf(Vector2Int tile) => _levels.LevelOf(tile);

        // The flight of stairs on a tile, if there is one.
        public bool TryGetStairs(Vector2Int tile, out StairFlight stairs) => _levels.TryGetStairs(tile, out stairs);

        // The elevated area a tile is part of; null on the doorways' level.
        public ElevatedArea AreaOf(Vector2Int tile) => _levels.AreaOf(tile);

        // Whether someone can walk between two neighbouring floor tiles, both ways: no wall
        // between them, and the same level, or a flight of stairs leading from one to the other.
        // What stands on the tiles is not looked at.
        public bool CanStep(Vector2Int a, Vector2Int b) =>
            AreNeighbours(a, b) && Contains(a) && Contains(b) && !IsPartitioned(a, b) && _levels.Join(a, b);

        // Whether someone can drop from `from` to the floor a level below it: an open ledge with
        // no wall or guard on it. A way down only: climbing back up needs the stairs.
        public bool CanDropDown(Vector2Int from, Vector2Int to)
        {
            if (!AreNeighbours(from, to) || !Contains(from) || !Contains(to) || IsPartitioned(from, to)) return false;
            return _levels.IsOpenDrop(from, to);
        }

        // Whether the floor changes level between two neighbouring tiles where no stairs lead:
        // the edge of a platform or the rim of a sunken floor.
        public bool IsLedge(Vector2Int a, Vector2Int b) =>
            AreNeighbours(a, b) && Contains(a) && Contains(b) && LevelOf(a) != LevelOf(b) && !_levels.Join(a, b);

        // What stands along the ledge between two neighbouring tiles (LedgeGuard): None where they
        // are no ledge, or an open one.
        public LedgeGuard GuardOn(Vector2Int a, Vector2Int b) => IsLedge(a, b) ? _levels.GuardBetween(a, b) : LedgeGuard.None;

        // Lays the whole floor as rolling ground, each tile at `levelOf`'s level: hills where
        // neighbours a level apart meet in a walkable slope (CanStep crosses it both ways, with no
        // stairs), and cliffs where they are further apart (ledges: a drop one way, cover from
        // below). All or nothing, and only on a floor not yet raised or sunk anywhere: every level
        // one the room allows, every doorway on level 0, and the room as whole as it was, so every
        // cliff has a way round it. `relief`: its detail finer than the levels, or null for none.
        public bool TrySetGround(System.Func<Vector2Int, int> levelOf, GroundRelief relief = null)
        {
            if (HasElevation) return false;
            foreach (Vector2Int tile in Footprint.Tiles)
                if (!AllowsFloor(levelOf(tile))) return false;
            foreach (Vector2Int entrance in _entrances)
                if (levelOf(entrance) != 0) return false;

            foreach (Vector2Int tile in Footprint.Tiles) _levels.SetGround(tile, levelOf(tile));
            _reach.Forget();
            if (!StaysConnected(System.Array.Empty<Vector2Int>()))
            {
                _levels.ClearGround();
                _reach.Forget();
                return false;
            }
            Relief = relief;
            return true;
        }

        // Raises or sinks `area`'s tiles to its level with its stairs, if the room stays sound
        // (see TryAddElevations).
        public bool TryAddElevation(ElevatedArea area) => area != null && TryAddElevations(new[] { area });

        // As TryAddElevations, for areas built to lift a raisable entrance (a landing at a doorway
        // whose corridor climbs): they may take the floor in front of it, as far as its corridor climbs.
        public bool TryRaiseEntrance(IReadOnlyList<ElevatedArea> areas) => TryAddElevations(areas, liftsEntrance: true, anyFloor: false);

        // Raises or sinks every area together, or none of them, if the room stays sound:
        //   - each level is one the room allows (AllowsFloor), and the tiles are flat, free floor
        //     (a Section also takes what pillars and cut-off floor stand on, and lifts it with
        //     the rest), none of it in front of a doorway (so everyone arrives on the doorways' level;
        //     TryRaiseEntrance alone may lift a raisable one, RaisableEntrances, with the floor in front
        //     of it, no higher than its corridor climbs), no tile in two areas; areas added together may be tiers of one feature, each standing on the
        //     one below it (the lower tier's tiles carrying the upper tier's stairs);
        //   - no tile of an area ends up more levels from its neighbour than the area's flights climb
        //     (ElevatedArea.Rise: one, but for an area reached by long flights);
        //   - each flight climbs a level a step from its foot to its head over flat floor, with
        //     nothing on either landing and no wall across it, stands clear of a doorway's front and
        //     the centre spot, and leads onto or off its own area; a long flight's steps all stand
        //     on the same area as its first (or on none);
        //   - every free tile is still reachable from every doorway, both ways.
        // Routes and the centre spot may be raised or sunk: the stairs carry a route on, and
        // the rules choose whether to (a sunken court round the centrepiece, a lane the route
        // runs along). Adding them together lets terraces lean on each other's stairs.
        public bool TryAddElevations(IReadOnlyList<ElevatedArea> areas) => TryAddElevations(areas, liftsEntrance: false, anyFloor: false);

        // As TryAddElevation, for an area laid on flat floor of any one level rather than only
        // level 0: a tower on a hill's plateau or a terrace (RaisedFeature). Its Level is where its
        // top ends up; its tiles all stand on one level, a different one. On rolling ground its
        // tiles and its flights' become built floor (no longer ground).
        public bool TryAddElevationOn(ElevatedArea area) => area != null && TryAddElevations(new[] { area }, liftsEntrance: false, anyFloor: true);

        private bool TryAddElevations(IReadOnlyList<ElevatedArea> areas, bool liftsEntrance, bool anyFloor = false)
        {
            if (areas == null || areas.Count == 0) return false;

            var claimed = new HashSet<Vector2Int>();
            foreach (ElevatedArea area in areas)
            {
                if (area == null || area.Tiles.Count == 0) return false;
                int floor = anyFloor ? LevelOf(area.Tiles[0]) : 0;
                if (area.Level == floor || !AllowsFloor(area.Level)) return false;
                foreach (Vector2Int tile in area.Tiles)
                    if (!CanChangeLevel(area.Kind, tile) || LevelOf(tile) != floor || !claimed.Add(tile)) return false;
            }
            if (!EntrancesStaySound(areas, claimed, liftsEntrance)) return false;

            // Each flight and corner piece takes a tile of its own; landings may be shared (two
            // slopes side by side onto one mound), but nothing stands on another's landing.
            var flights = new HashSet<Vector2Int>();
            var landings = new HashSet<Vector2Int>();
            foreach (ElevatedArea area in areas)
            {
                foreach (StairFlight stairs in area.Stairs)
                {
                    if (Mathf.Abs(stairs.Up.x) + Mathf.Abs(stairs.Up.y) != 1) return false;
                    if (!IsFree(stairs.Foot) || !IsFree(stairs.Head) || !CanLayFlight(stairs, areas, claimed, liftsEntrance, flights)) return false;
                    landings.Add(stairs.Foot);
                    landings.Add(stairs.Head);
                }
                foreach (GroundCorner corner in area.Corners)
                    if (Mathf.Abs(corner.Up.x) != 1 || Mathf.Abs(corner.Up.y) != 1 || !IsFree(corner.Tile) || !flights.Add(corner.Tile)
                        || (Has(corner.Tile, RoomTileTags.NearDoor) && !(liftsEntrance && InFrontOfRaisedOnly(corner.Tile, claimed, FlightKeepsOff)))) return false;
            }
            foreach (Vector2Int tile in flights)
                if (landings.Contains(tile)) return false;

            _levels.Add(areas);
            _reach.Forget();
            foreach (ElevatedArea area in areas) TagStairs(area, true);
            if (StepsAreSound(areas) && StaysConnected(System.Array.Empty<Vector2Int>()))
            {
                _levels.Keep();
                return true;
            }

            for (int i = areas.Count - 1; i >= 0; i--) TagStairs(areas[i], false);
            _levels.Remove(areas);
            _reach.Forget();
            return false;
        }

        // Lays a deck across the room above its floor (Overpass), if it fits:
        //   - its level has headroom under the ceiling (AllowsDeck), whatever the floor's range;
        //   - the deck runs straight over floor at least OverpassClearance levels below it, free,
        //     not in front of a doorway or over the centre spot, under no other deck and with no
        //     wall along it;
        //   - each flight stands on free, flat floor one level below the deck, clear of a doorway's
        //     front and the centre, with its landing behind it on the same level and no wall across;
        //   - the room stays whole with the flights' tiles taken, so the deck is never the only way.
        // The flights' tiles become solid (no one walks the floor under a flight), their landings
        // Landing, and the floor under the deck Overpass: walked under, but nothing is put there.
        public bool TryAddOverpass(Overpass overpass)
        {
            if (overpass == null || overpass.Deck.Count == 0 || !AllowsDeck(overpass.Level)) return false;

            const RoomTileTags NotUnder = RoomTileTags.NearDoor | RoomTileTags.Centre | RoomTileTags.Overpass;
            Vector2Int previous = overpass.Stairs[0].Tile;
            foreach (Vector2Int tile in overpass.Deck)
            {
                if (!IsFree(tile) || Has(tile, NotUnder) || IsPartitioned(previous, tile)) return false;
                if (overpass.Level - LevelOf(tile) < RoomElevation.OverpassClearance) return false;
                previous = tile;
            }
            if (IsPartitioned(previous, overpass.Stairs[1].Tile)) return false;

            const RoomTileTags NotOnStairs = RoomTileTags.NearDoor | RoomTileTags.Centre;
            var flights = new Vector2Int[overpass.Stairs.Count];
            for (int i = 0; i < overpass.Stairs.Count; i++)
            {
                StairFlight stairs = overpass.Stairs[i];
                int below = overpass.Level - 1;
                if (!IsFree(stairs.Tile) || Has(stairs.Tile, NotOnStairs) || _levels.HasStairs(stairs.Tile)) return false;
                if (LevelOf(stairs.Tile) != below || !Contains(stairs.Foot) || LevelOf(stairs.Foot) != below) return false;
                if (Has(stairs.Foot, RoomTileTags.Structure | RoomTileTags.Prop | RoomTileTags.Stairs) || IsPartitioned(stairs.Foot, stairs.Tile)) return false;
                flights[i] = stairs.Tile;
            }
            if (!StaysConnected(flights)) return false;

            foreach (Vector2Int tile in overpass.Deck) Tag(tile, RoomTileTags.Overpass);
            foreach (StairFlight stairs in overpass.Stairs)
            {
                Tag(stairs.Tile, RoomTileTags.Structure);
                Tag(stairs.Foot, RoomTileTags.Landing);
            }
            _levels.AddOverpass(overpass);
            return true;
        }

        // Lays a balcony along a wall (Gallery), if it fits:
        //   - its level leaves standing room under it (GalleryClearance) and headroom over it (AllowsDeck);
        //   - every tile of its run is free, flat floor against the wall (the tile toward Wall off the
        //     floor plan), not in front of a doorway, over the centre spot or under another deck, and
        //     nothing partitions the run;
        //   - the floor at each stair's foot is flat and open to it;
        //   - a turning gallery's lower flight and landing off the wall are free, flat floor too;
        //   - the room stays whole with the stairs' tiles and a lift's shaft taken, so it is never the only way.
        // The stairs' tiles, a landing's and the shaft become solid, the stairs' feet Landing, and the floor under
        // the deck Overpass: walked under (the lift is boarded there), but nothing is put there.
        // `entrance`: the gallery a doorway onto the deck above opens onto (LevelDoorway.EntranceGallery: a tall
        // hall's, or a keep's outside stair), laid before any rule: it may stand near the floor's doorways and
        // the centre, never on a doorway's tile. It meets the deck above's floor, so the room's own ceiling is no
        // limit (a hall's is lifted over it; a keep's stair stands in the open, with nothing of that deck over it).
        public bool TryAddGallery(Gallery gallery, bool entrance = false)
        {
            if (gallery == null || gallery.Deck.Count == 0 || gallery.Level < RoomElevation.GalleryClearance) return false;
            if (!entrance && !AllowsDeck(gallery.Level)) return false;

            RoomTileTags notOnRun = entrance ? RoomTileTags.Overpass : RoomTileTags.NearDoor | RoomTileTags.Centre | RoomTileTags.Overpass;
            for (int i = 0; i < gallery.Run.Count; i++)
            {
                Vector2Int tile = gallery.Run[i];
                if (!IsFree(tile) || Has(tile, notOnRun) || LevelOf(tile) != 0 || Contains(tile + gallery.Wall)) return false;
                if (entrance && _entrances.Contains(tile)) return false;
                if (i > 0 && IsPartitioned(gallery.Run[i - 1], tile)) return false;
            }
            var stairs = new List<Vector2Int>(gallery.Solid);
            var onRun = new HashSet<Vector2Int>(gallery.Run);
            foreach (GalleryFlight flight in gallery.Stairs)
            {
                if (flight.Step != 0) continue;
                Vector2Int foot = flight.Tile - flight.Up;
                if (!Contains(foot) || LevelOf(foot) != 0 || Has(foot, RoomTileTags.Structure | RoomTileTags.Prop | RoomTileTags.Stairs)) return false;
                if (IsPartitioned(foot, flight.Tile)) return false;
            }
            // A turning gallery's lower flight and landing, and an approach's flights, stand off the
            // wall, on the floor as its run does. The lift's shaft, at the run's end, is solid
            // floor-to-deck as the stairs are: the cab stands in it.
            foreach (Vector2Int tile in stairs)
            {
                if (onRun.Contains(tile)) continue;
                if (!IsFree(tile) || Has(tile, notOnRun) || LevelOf(tile) != 0) return false;
                if (entrance && _entrances.Contains(tile)) return false;
            }
            if (!StaysConnected(stairs)) return false;

            // An approach's deck is solid to the top: nothing walks under it.
            if (!gallery.Approaches)
                foreach (Vector2Int tile in gallery.Deck) Tag(tile, RoomTileTags.Overpass);
            foreach (Vector2Int tile in stairs) Tag(tile, RoomTileTags.Structure);
            foreach (Vector2Int foot in gallery.Feet) Tag(foot, RoomTileTags.Landing);
            _levels.AddGallery(gallery);
            return true;
        }

        // Balconies along the room's walls (TryAddGallery).
        public IReadOnlyList<Gallery> Galleries => _levels.Galleries;

        // Lays a deck from one gallery to another facing it (Skybridge), if it fits:
        //   - both ends are deck tiles of galleries at its level, the first's open side toward the
        //     second and the second's back toward the first, no ladder onto either end from that side;
        //   - every tile between is floor at least GalleryClearance under it, not built on (a
        //     pillar, a tower core, a stair's or lift's shaft) and under no other deck; nothing on the
        //     floor is taken, so the room stays as whole as it was;
        //   - it leaves headroom over it (AllowsDeck).
        // The floor under it becomes Overpass: walked under, but nothing more is put there.
        public bool TryAddSkybridge(Skybridge bridge)
        {
            if (bridge == null || bridge.Deck.Count == 0 || !AllowsDeck(bridge.Level)) return false;
            if (!GalleryEnd(bridge.Start, bridge.Along, bridge.Level) || !GalleryEnd(bridge.End, -bridge.Along, bridge.Level)) return false;

            foreach (Vector2Int tile in bridge.Deck)
            {
                if (!Contains(tile) || Has(tile, RoomTileTags.Structure | RoomTileTags.Overpass) || _levels.HasStairs(tile)) return false;
                if (bridge.Level - LevelOf(tile) < RoomElevation.GalleryClearance) return false;
                foreach (LiftShaft lift in _levels.Lifts)
                    if (lift.Tile == tile) return false;
            }

            foreach (Vector2Int tile in bridge.Deck) Tag(tile, RoomTileTags.Overpass);
            _levels.AddSkybridge(bridge);
            return true;
        }

        // A gallery's deck tile at `level` whose open side is toward `open`, no ladder onto it from there.
        private bool GalleryEnd(Vector2Int tile, Vector2Int open, int level)
        {
            Gallery gallery = GalleryAbove(tile);
            return gallery != null && gallery.Level == level && gallery.Wall == -open && LedgeLadderOnto(tile, open) == null;
        }

        // Decks from one gallery to another (TryAddSkybridge).
        public IReadOnlyList<Skybridge> Skybridges => _levels.Skybridges;

        // The skybridge meeting the gallery deck tile `tile` from side `side`, if one does.
        public Skybridge SkybridgeOnto(Vector2Int tile, Vector2Int side)
        {
            foreach (Skybridge bridge in _levels.Skybridges)
                if (bridge.Meets(tile, side)) return bridge;
            return null;
        }

        // The gallery whose deck stands above a tile, if one does (an approach's is solid to it).
        public Gallery GalleryAbove(Vector2Int tile) => Has(tile, RoomTileTags.Overpass | RoomTileTags.Structure) ? _levels.GalleryAbove(tile) : null;

        // Sets a ladder up the side of a deck or a tall ledge (LedgeLadder), if it fits: its top is
        // a gallery's or an overpass's deck tile at its level, or free floor at its level, no
        // flight on it (a long-flight platform's top, a deep pit's rim); at least LeastRise over its foot; its foot,
        // beside the top, is free floor (not under a deck, on stairs or kept clear for them) with
        // no wall between the two; and that side of the top has no ladder yet. The foot is kept
        // clear (Landing), and on raised floor the top too. It takes no floor, so the room stays as
        // whole as it was: a way up besides the stairs, never instead of them.
        public bool TryAddLedgeLadder(LedgeLadder ladder)
        {
            if (ladder == null || !IsFree(ladder.Foot) || Mathf.Abs(ladder.Back.x) + Mathf.Abs(ladder.Back.y) != 1) return false;
            if (ladder.Level - LevelOf(ladder.Foot) < LedgeLadder.LeastRise || IsPartitioned(ladder.Foot, ladder.Top)) return false;
            int deck = GalleryAbove(ladder.Top)?.Level ?? OverpassAbove(ladder.Top)?.Level ?? int.MinValue;
            bool onFloor = deck == int.MinValue && IsFree(ladder.Top) && !_levels.HasStairs(ladder.Top);
            if (onFloor) deck = LevelOf(ladder.Top);
            if (deck != ladder.Level) return false;
            foreach (LedgeLadder other in _levels.LedgeLadders)
                if (other.Top == ladder.Top && other.Back == ladder.Back) return false;

            Tag(ladder.Foot, RoomTileTags.Landing);
            if (onFloor) Tag(ladder.Top, RoomTileTags.Landing);
            _levels.AddLedgeLadder(ladder);
            return true;
        }

        // Ladders up the sides of decks (TryAddLedgeLadder).
        public IReadOnlyList<LedgeLadder> LedgeLadders => _levels.LedgeLadders;

        // Stands a lift on its own (LiftShaft: a tower core's; a gallery's comes with it,
        // TryAddGallery), if it fits: its shaft free floor at its bottom level, against something
        // solid (the room's wall, a wall or a block) on its panels' side; the floor it is boarded
        // from at the bottom free, at that level and open to it; the floor at the top free raised
        // floor at its top level, at least LeastRise over the bottom; and the room whole with the
        // shaft taken. The shaft becomes solid and both boarding tiles Landing, kept clear.
        public bool TryAddLift(LiftShaft lift)
        {
            if (lift == null || lift.Top - lift.Bottom < LedgeLadder.LeastRise) return false;
            bool backed = IsWall(lift.Tile, lift.Wall) || Has(lift.Tile + lift.Wall, RoomTileTags.Structure);
            if (!backed || !IsFree(lift.Tile) || LevelOf(lift.Tile) != lift.Bottom) return false;
            if (!IsFree(lift.BottomFloor) || LevelOf(lift.BottomFloor) != lift.Bottom || IsPartitioned(lift.Tile, lift.BottomFloor)) return false;
            if (!IsFree(lift.TopFloor) || LevelOf(lift.TopFloor) != lift.Top || _levels.HasStairs(lift.TopFloor) || IsPartitioned(lift.Tile, lift.TopFloor)) return false;
            if (!TryClaim(new[] { lift.Tile }, RoomTileTags.Structure)) return false;

            Tag(lift.BottomFloor, RoomTileTags.Landing);
            Tag(lift.TopFloor, RoomTileTags.Landing);
            _levels.AddLift(lift);
            return true;
        }

        // Lifts standing on their own (TryAddLift); a gallery's is its own (Gallery.Lift).
        public IReadOnlyList<LiftShaft> Lifts => _levels.Lifts;

        // The ladder climbing onto this deck tile from the side toward `from`, if one does.
        public LedgeLadder LedgeLadderOnto(Vector2Int top, Vector2Int from)
        {
            foreach (LedgeLadder ladder in _levels.LedgeLadders)
                if (ladder.Top == top && ladder.Back == -from) return ladder;
            return null;
        }

        // The overpass whose deck crosses above a tile, if one does.
        public Overpass OverpassAbove(Vector2Int tile)
        {
            return Has(tile, RoomTileTags.Overpass) ? _levels.OverpassAbove(tile) : null;
        }

        // How near a doorway's front tile (TagNearDoor's reach) counts as in front of it, and how far
        // from a raised one's a flight or corner piece keeps: its landing stays flat floor.
        private const int NearDoorReach = 2;
        private const int FlightKeepsOff = 2;

        // Floor in front of a doorway changes level only lifting a raisable entrance: every tile of
        // it in front of raisable entrances only, each of them raised with it (in `claimed`); each
        // entrance raised no higher than its corridor climbs, and never sunk.
        private bool EntrancesStaySound(IReadOnlyList<ElevatedArea> areas, HashSet<Vector2Int> claimed, bool liftsEntrance)
        {
            foreach (ElevatedArea area in areas)
                foreach (Vector2Int tile in area.Tiles)
                {
                    if (Has(tile, RoomTileTags.NearDoor) && !(liftsEntrance && InFrontOfRaisedOnly(tile, claimed, 0))) return false;
                    if (!_entrances.Contains(tile)) continue;
                    int at = _raisable.FindIndex(raisable => raisable.Tile == tile);
                    if (at < 0 || area.Level <= 0 || area.Level > _raisable[at].Highest) return false;
                }
            return true;
        }

        // Whether every entrance a tile in front of a doorway is in front of is a raisable one
        // being raised (in `claimed`), at least `keepOff` steps from it. Always false in a room
        // with no raisable entrance, which keeps its doorways' fronts on level 0 as it always has.
        private bool InFrontOfRaisedOnly(Vector2Int tile, HashSet<Vector2Int> claimed, int keepOff)
        {
            if (_raisable.Count == 0) return false;
            foreach (Vector2Int entrance in _entrances)
            {
                int distance = Mathf.Abs(tile.x - entrance.x) + Mathf.Abs(tile.y - entrance.y);
                if (distance > NearDoorReach) continue;
                if (distance < keepOff || !claimed.Contains(entrance) || !_raisable.Exists(raisable => raisable.Tile == entrance)) return false;
            }
            return true;
        }

        // Whether a flight's steps can be laid: each on free floor, clear of the centre spot and of
        // a doorway's front (but lifting a raisable entrance), on a tile no other flight takes, no
        // wall across the climb from its foot to its head; and a long flight's steps flat, on
        // the level and the area (of `areas`, or none) its first step is on, so each step can
        // stand a level over the one before it and go back to that level if the areas are taken back.
        private bool CanLayFlight(StairFlight stairs, IReadOnlyList<ElevatedArea> areas, HashSet<Vector2Int> claimed, bool liftsEntrance,
                                  HashSet<Vector2Int> flights)
        {
            int bottom = LevelOf(stairs.Tile);
            int bottomArea = AreaIndexOf(areas, stairs.Tile);
            Vector2Int previous = stairs.Foot;
            for (int step = 0; step < stairs.Rise; step++)
            {
                Vector2Int tile = stairs.StepAt(step);
                if (Has(tile, RoomTileTags.Centre) || !IsFree(tile) || !flights.Add(tile) || IsPartitioned(previous, tile)) return false;
                if (Has(tile, RoomTileTags.NearDoor) && !(liftsEntrance && InFrontOfRaisedOnly(tile, claimed, FlightKeepsOff))) return false;
                if (step > 0 && (LevelOf(tile) != bottom || AreaIndexOf(areas, tile) != bottomArea)) return false;
                previous = tile;
            }
            return !IsPartitioned(previous, stairs.Head);
        }

        // Which of `areas` a tile is in, -1 for none.
        private static int AreaIndexOf(IReadOnlyList<ElevatedArea> areas, Vector2Int tile)
        {
            for (int i = 0; i < areas.Count; i++)
                foreach (Vector2Int t in areas[i].Tiles)
                    if (t == tile) return i;
            return -1;
        }

        // Once raised: no tile of an area more levels from a neighbour than its flights climb, and
        // every flight climbing a level a step onto or off its area.
        // Free floor; for a section also floor only structure stands on, which rises with it.
        private bool CanChangeLevel(ElevationKind kind, Vector2Int tile) =>
            IsFree(tile) || (kind == ElevationKind.Section && Contains(tile) && (TagsAt(tile) & Taken) == RoomTileTags.Structure);

        private bool StepsAreSound(IReadOnlyList<ElevatedArea> areas)
        {
            foreach (ElevatedArea area in areas)
            {
                int rise = area.Rise;
                foreach (Vector2Int tile in area.Tiles)
                    foreach (Vector2Int side in GridNeighbours.Four)
                        if (Contains(tile + side) && Mathf.Abs(area.Level - LevelOf(tile + side)) > rise) return false;

                foreach (StairFlight stairs in area.Stairs)
                {
                    int low = LevelOf(stairs.Tile);
                    if (LevelOf(stairs.Foot) != low || LevelOf(stairs.Head) != low + stairs.Rise) return false;
                    for (int step = 1; step < stairs.Rise; step++)
                        if (LevelOf(stairs.StepAt(step)) != low + step) return false;
                    if (AreaOf(stairs.Tile) != area && AreaOf(stairs.Head) != area) return false;
                }

                foreach (GroundCorner corner in area.Corners)
                    if (LevelOf(corner.Tile + corner.Up) != LevelOf(corner.Tile) + 1) return false;
            }
            return true;
        }

        // Tags (or takes back) an area's stairs, their landings and its corner pieces; its levels
        // are set in RoomLevels.
        private void TagStairs(ElevatedArea area, bool adding)
        {
            foreach (StairFlight stairs in area.Stairs)
            {
                foreach (Vector2Int tile in new[] { stairs.Foot, stairs.Head })
                    SetTag(tile, RoomTileTags.Landing, adding);
                for (int step = 0; step < stairs.Rise; step++)
                    SetTag(stairs.StepAt(step), RoomTileTags.Stairs, adding);
            }

            // A corner piece is solid ground, like a pillar.
            foreach (GroundCorner corner in area.Corners)
            {
                if (adding) Tag(corner.Tile, RoomTileTags.Structure);
                else Release(new[] { corner.Tile }, RoomTileTags.Structure);
            }
        }

        // Stairs and landings are never solid, so they can be untagged without the solid count.
        private void SetTag(Vector2Int tile, RoomTileTags tag, bool on)
        {
            if (on) Tag(tile, tag);
            else _tags[IndexOf(tile)] &= ~tag;
        }

        private static bool AreNeighbours(Vector2Int a, Vector2Int b) => Mathf.Abs(a.x - b.x) + Mathf.Abs(a.y - b.y) == 1;

        // Zones are the pieces the partition lines cut the floor into, gaps counted as
        // closed: a kitchen stays its own zone even with an opening into the dining room. Blocks
        // of solid bound zones as walls do (a cave chamber closed by its rock and a short wall is
        // a zone of its own); each block takes the zone of the floor beside it.
        public void AssignZones()
        {
            ZoneCount = CountZones(assign: true);
            LargestZone = FindLargestZone();
        }

        private int FindLargestZone()
        {
            var sizes = new int[ZoneCount];
            foreach (Vector2Int tile in Footprint.Tiles) sizes[ZoneOf(tile)]++;

            int largest = 0;
            for (int zone = 1; zone < sizes.Length; zone++)
                if (sizes[zone] > sizes[largest]) largest = zone;
            return largest;
        }

        // Connected pieces of floor. With assign, a partition's gap is treated as closed too
        // (the whole partition line separates zones); without it only the walls block.
        private int CountZones(bool assign)
        {
            var lines = assign ? PartitionLines() : null;
            var seen = new HashSet<Vector2Int>();
            int zones = 0;

            foreach (Vector2Int start in Footprint.Tiles)
            {
                if (_blocks[IndexOf(start)] || !seen.Add(start)) continue;
                var open = new Stack<Vector2Int>();
                open.Push(start);
                while (open.Count > 0)
                {
                    Vector2Int tile = open.Pop();
                    if (assign) _zones[IndexOf(tile)] = zones;
                    foreach (Vector2Int side in GridNeighbours.Four)
                    {
                        Vector2Int next = tile + side;
                        if (!Contains(next) || seen.Contains(next) || _blocks[IndexOf(next)]) continue;
                        if (IsPartitioned(tile, next)) continue;
                        if (_sealedOpenings.Contains(Key(tile, next))) continue;
                        if (lines != null && lines.Contains(Key(tile, next))) continue;
                        seen.Add(next);
                        open.Push(next);
                    }
                }
                zones++;
            }
            if (assign) GiveBlocksZones();
            return zones;
        }

        // Each block the zone of a floor tile beside it (the first found), or the first zone.
        private void GiveBlocksZones()
        {
            foreach (Vector2Int tile in Footprint.Tiles)
            {
                int index = IndexOf(tile);
                if (!_blocks[index]) continue;
                _zones[index] = 0;
                foreach (Vector2Int side in GridNeighbours.Four)
                {
                    Vector2Int next = tile + side;
                    if (!Contains(next) || _blocks[IndexOf(next)]) continue;
                    _zones[index] = _zones[IndexOf(next)];
                    break;
                }
            }
        }

        // Every edge on a partition's line across the room, gaps included.
        private HashSet<(Vector2Int, Vector2Int)> PartitionLines()
        {
            var lines = new HashSet<(Vector2Int, Vector2Int)>();
            foreach (PartitionEdge edge in _partitions)
            {
                if (!edge.DividesZones) continue;

                var along = new Vector2Int(edge.Side.y, edge.Side.x);
                foreach (int step in new[] { 1, -1 })
                    for (Vector2Int a = edge.Tile; Contains(a) && Contains(a + edge.Side); a += along * step)
                        lines.Add(Key(a, a + edge.Side));
            }
            return lines;
        }

        private static (Vector2Int, Vector2Int) Key(Vector2Int a, Vector2Int b) =>
            a.x < b.x || a.y < b.y ? (a, b) : (b, a);
    }
}
