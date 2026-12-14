using System.Collections.Generic;
using CGD.Algorithms;
using UnityEngine;

namespace CGD.Level
{
    // The floor levels of one room: the level each tile stands at, the flights of stairs and
    // slopes between levels, the raised and sunken areas and the decks over the floor, and how
    // walking crosses from one level to the next. RoomStructure owns one; it keeps the claims
    // (what is free, what stays reachable) and checks a new area before it is set here.
    internal sealed class RoomLevels
    {
        private readonly TileGrid _grid;
        private readonly float _wallHeight;
        private readonly List<ElevatedArea> _elevations = new();
        private readonly List<Overpass> _overpasses = new();
        private readonly List<Gallery> _galleries = new();
        private readonly List<Skybridge> _skybridges = new();
        private readonly List<LedgeLadder> _ledgeLadders = new();
        private readonly List<LiftShaft> _lifts = new();
        // Per tile, as flat arrays over the grid (read on every step of the reachability search):
        // the floor's level (0 = the doorways' level), the flight on it (0 = none, else 1 + its
        // Up's index in GridNeighbours.Four, plus 4 for a slope) and the elevated area it belongs
        // to (0 = none, else 1 + its index).
        private readonly int[] _level;
        private readonly sbyte[] _stairUp;
        private readonly short[] _areaOf;
        // Tiles whose level is rolling ground (SetGround) rather than a raised or sunken area:
        // neighbours a level apart meet in a walkable slope of the ground itself. Null when none.
        private bool[] _ground;
        // For each Add not yet kept or taken back: the tiles it changed, each with the level and
        // ground it had, so Remove puts back the floor an area was laid on (a hill's plateau too).
        private readonly Stack<List<(int index, int level, bool ground)>> _before = new();

        public RoomLevels(TileGrid grid, float wallHeight)
        {
            _grid       = grid;
            _wallHeight = wallHeight;
            _level      = new int[grid.Count];
            _stairUp    = new sbyte[grid.Count];
            _areaOf     = new short[grid.Count];
        }

        public int LowestLevel  { get; private set; }
        public int HighestLevel { get; private set; }
        public IReadOnlyList<ElevatedArea> Elevations => _elevations;
        public IReadOnlyList<Overpass> Overpasses => _overpasses;
        public IReadOnlyList<Gallery> Galleries => _galleries;
        public IReadOnlyList<Skybridge> Skybridges => _skybridges;
        public IReadOnlyList<LedgeLadder> LedgeLadders => _ledgeLadders;
        public IReadOnlyList<LiftShaft> Lifts => _lifts;
        public bool HasGround => _ground != null;

        public bool IsGround(Vector2Int tile) => _ground != null && _grid.Contains(tile) && _ground[_grid.IndexOf(tile)];

        // Makes `copy` (of a room of the same footprint) hold these levels.
        public void CopyTo(RoomLevels copy)
        {
            copy._elevations.AddRange(_elevations);
            copy._overpasses.AddRange(_overpasses);
            copy._galleries.AddRange(_galleries);
            copy._skybridges.AddRange(_skybridges);
            copy._ledgeLadders.AddRange(_ledgeLadders);
            copy._lifts.AddRange(_lifts);
            System.Array.Copy(_level, copy._level, _level.Length);
            System.Array.Copy(_stairUp, copy._stairUp, _stairUp.Length);
            System.Array.Copy(_areaOf, copy._areaOf, _areaOf.Length);
            copy._ground = (bool[])_ground?.Clone();
            copy.LowestLevel  = LowestLevel;
            copy.HighestLevel = HighestLevel;
        }

        // Takes in the levels of a part of the room built on its own (RoomStructure.Absorb), on the
        // same grid: its tiles' levels, flights, areas and ground, and its decks, bridges, ladders and lifts.
        public void Absorb(RoomLevels part, IEnumerable<Vector2Int> tiles)
        {
            int offset = _elevations.Count;
            _elevations.AddRange(part._elevations);
            _overpasses.AddRange(part._overpasses);
            _galleries.AddRange(part._galleries);
            _skybridges.AddRange(part._skybridges);
            _ledgeLadders.AddRange(part._ledgeLadders);
            _lifts.AddRange(part._lifts);
            foreach (Vector2Int tile in tiles)
            {
                int index = _grid.IndexOf(tile);
                _level[index]   = part._level[index];
                _stairUp[index] = part._stairUp[index];
                _areaOf[index]  = part._areaOf[index] > 0 ? (short)(part._areaOf[index] + offset) : (short)0;
                if (part._ground != null && part._ground[index]) (_ground ??= new bool[_level.Length])[index] = true;
            }
        }

        // --- Which levels the room takes ------------------------------------------------

        public void Allow(int lowest, int highest)
        {
            LowestLevel  = Mathf.Min(lowest, 0);
            HighestLevel = Mathf.Max(highest, 0);
        }

        public bool AllowsFloor(int level) => level >= LowestLevel && level <= HighestLevel && HasHeadroom(level);

        public bool AllowsDeck(int level) => HasHeadroom(level);

        // How many of `wanted` tiers fit, each `rise` levels over the one before it.
        public int TiersAllowed(int direction, int wanted, int rise = 1)
        {
            int tiers = 0;
            while (tiers < wanted && AllowsFloor(direction * rise * (tiers + 1))) tiers++;
            return tiers;
        }

        private bool HasHeadroom(int level) => RoomElevation.HeightOf(level) + RoomElevation.Headroom <= _wallHeight;

        // --- What stands where ------------------------------------------------------------

        public int LevelOf(Vector2Int tile) => _grid.Contains(tile) ? _level[_grid.IndexOf(tile)] : 0;

        public bool HasStairs(Vector2Int tile) => _grid.Contains(tile) && _stairUp[_grid.IndexOf(tile)] != 0;

        public bool TryGetStairs(Vector2Int tile, out StairFlight stairs)
        {
            stairs = default;
            if (!HasStairs(tile)) return false;
            int index = _grid.IndexOf(tile);
            stairs = new StairFlight(tile, UpAt(index), _stairUp[index] > GridNeighbours.Four.Length);
            return true;
        }

        public ElevatedArea AreaOf(Vector2Int tile) =>
            _grid.Contains(tile) && _areaOf[_grid.IndexOf(tile)] > 0 ? _elevations[_areaOf[_grid.IndexOf(tile)] - 1] : null;

        public Overpass OverpassAbove(Vector2Int tile)
        {
            foreach (Overpass overpass in _overpasses)
                foreach (Vector2Int deck in overpass.Deck)
                    if (deck == tile) return overpass;
            return null;
        }

        // --- Walking across levels (both tiles neighbours inside the grid) --------------

        // Whether walking can cross between two neighbouring tiles as far as their levels go: the
        // same level, entered along any flight either stands on, or one level apart up a flight.
        public bool Join(Vector2Int a, Vector2Int b)
        {
            int ia = _grid.IndexOf(a), ib = _grid.IndexOf(b);
            Vector2Int step = b - a;
            // Across a wide flight: two flights side by side, climbing the same way from the same level.
            if (_stairUp[ia] != 0 && _stairUp[ib] != 0 && UpAt(ia) == UpAt(ib) && _level[ia] == _level[ib] && !Along(UpAt(ia), step))
                return true;
            if (_stairUp[ia] != 0 && !Along(UpAt(ia), step)) return false;
            if (_stairUp[ib] != 0 && !Along(UpAt(ib), step)) return false;

            int la = _level[ia], lb = _level[ib];
            if (la == lb) return true;
            if (_ground != null && _ground[ia] && _ground[ib] && Mathf.Abs(la - lb) == 1) return true;
            if (la + 1 == lb) return _stairUp[ia] != 0 && UpAt(ia) == step;
            if (lb + 1 == la) return _stairUp[ib] != 0 && UpAt(ib) == -step;
            return false;
        }

        // Whether `from` stands an open ledge's height over `to`: one level up, no stairs on
        // either, and no guard of either's area between them. Walls are the structure's to check.
        public bool IsOpenDrop(Vector2Int from, Vector2Int to)
        {
            int a = _grid.IndexOf(from), b = _grid.IndexOf(to);
            if (_level[a] != _level[b] + 1 || _stairUp[a] != 0 || _stairUp[b] != 0) return false;
            return GuardBetween(from, to) == LedgeGuard.None;
        }

        // What stands between two neighbouring tiles of different areas (or an area and the floor
        // round it): the stronger of either area's guard on that edge. Whether it is a ledge at all
        // is the caller's to ask.
        public LedgeGuard GuardBetween(Vector2Int a, Vector2Int b)
        {
            ElevatedArea from = AreaOf(a), to = AreaOf(b);
            if (from == to) return LedgeGuard.None;
            LedgeGuard outOfA = from != null ? from.GuardOn(a, b) : LedgeGuard.None;
            LedgeGuard outOfB = to   != null ? to.GuardOn(b, a)   : LedgeGuard.None;
            return (LedgeGuard)Mathf.Max((int)outOfA, (int)outOfB);
        }

        private static bool Along(Vector2Int up, Vector2Int step) => step == up || step == -up;

        private Vector2Int UpAt(int index) => GridNeighbours.Four[(_stairUp[index] - 1) % GridNeighbours.Four.Length];

        // --- Changes (checked by RoomStructure first) -----------------------------------

        // Makes a tile rolling ground at `level` (RoomStructure.TrySetGround).
        public void SetGround(Vector2Int tile, int level)
        {
            int index = _grid.IndexOf(tile);
            (_ground ??= new bool[_level.Length])[index] = true;
            _level[index] = level;
        }

        // Takes rolling ground away again: every tile back on level 0, as it was before (ground is
        // only laid on a floor raised or sunk nowhere).
        public void ClearGround()
        {
            if (_ground == null) return;
            for (int i = 0; i < _ground.Length; i++)
                if (_ground[i]) _level[i] = 0;
            _ground = null;
        }

        // Raises or sinks the areas' tiles, then lays their flights: every tile first, so a long
        // flight's steps climb from its first step's final level, whichever area that is on. An
        // area or flight laid on rolling ground takes those tiles out of it: they are built floor.
        public void Add(IReadOnlyList<ElevatedArea> areas)
        {
            var before = new List<(int index, int level, bool ground)>();
            foreach (ElevatedArea area in areas)
            {
                foreach (Vector2Int tile in area.Tiles) Remember(before, tile);
                foreach (StairFlight stairs in area.Stairs)
                    for (int step = 0; step < stairs.Rise; step++) Remember(before, stairs.StepAt(step));
            }
            _before.Push(before);

            int first = _elevations.Count;
            for (int i = 0; i < areas.Count; i++)
            {
                _elevations.Add(areas[i]);
                SetTiles(areas[i], (short)(first + i + 1), areas[i].Level);
            }
            foreach (ElevatedArea area in areas) SetStairs(area, true);
        }

        // Takes back the areas of the last Add, last first: their flights, then their tiles, which
        // go back to the level (and the ground) they had.
        public void Remove(IReadOnlyList<ElevatedArea> areas)
        {
            for (int i = areas.Count - 1; i >= 0; i--) SetStairs(areas[i], false);
            for (int i = areas.Count - 1; i >= 0; i--) SetTiles(areas[i], 0, 0);
            foreach ((int index, int level, bool ground) in _before.Pop())
            {
                _level[index] = level;
                if (_ground != null) _ground[index] = ground;
            }
            _elevations.RemoveRange(_elevations.Count - areas.Count, areas.Count);
        }

        // An Add that stays: nothing to take back any more.
        public void Keep() => _before.Pop();

        // Notes a tile's level and ground before an Add changes it, and takes it out of the ground.
        private void Remember(List<(int index, int level, bool ground)> before, Vector2Int tile)
        {
            int index = _grid.IndexOf(tile);
            before.Add((index, _level[index], _ground != null && _ground[index]));
            if (_ground != null) _ground[index] = false;
        }

        public void AddOverpass(Overpass overpass) => _overpasses.Add(overpass);
        public void AddGallery(Gallery gallery) => _galleries.Add(gallery);
        public void AddSkybridge(Skybridge bridge) => _skybridges.Add(bridge);
        public void AddLedgeLadder(LedgeLadder ladder) => _ledgeLadders.Add(ladder);
        public void AddLift(LiftShaft lift) => _lifts.Add(lift);

        public Gallery GalleryAbove(Vector2Int tile)
        {
            foreach (Gallery gallery in _galleries)
                foreach (Vector2Int deck in gallery.Deck)
                    if (deck == tile) return gallery;
            return null;
        }

        private void SetTiles(ElevatedArea area, short index, int level)
        {
            foreach (Vector2Int tile in area.Tiles)
            {
                _level[_grid.IndexOf(tile)]  = level;
                _areaOf[_grid.IndexOf(tile)] = index;
            }
        }

        // Lays (or lifts) an area's flights. A long flight's steps past the first stand a level a
        // step over it, and go back to its level when lifted (RoomStructure checks they stood
        // there, flat, before); a one-level flight's tile keeps the level it has.
        private void SetStairs(ElevatedArea area, bool laying)
        {
            foreach (StairFlight stairs in area.Stairs)
            {
                int code = 1 + GridNeighbours.IndexOf(stairs.Up) + (stairs.Slope ? GridNeighbours.Four.Length : 0);
                int bottom = _level[_grid.IndexOf(stairs.Tile)];
                for (int step = 0; step < stairs.Rise; step++)
                {
                    int index = _grid.IndexOf(stairs.StepAt(step));
                    _stairUp[index] = laying ? (sbyte)code : (sbyte)0;
                    if (step > 0) _level[index] = laying ? bottom + step : bottom;
                }
            }
        }
    }
}
