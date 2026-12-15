using System.Collections.Generic;
using CGD.Algorithms;
using UnityEngine;

namespace CGD.Level
{
    // Answers the one question RoomStructure asks of every pillar, wall, flight and prop it is
    // offered, thousands of times a room: would its free floor still be one piece with these tiles
    // (or these inner walls) taken too? Walking the whole room for each costs a walk of every tile
    // per try, so it answers from round the change instead.
    //
    // Taking tiles or walling edges off a floor known to be one piece keeps it one piece exactly
    // when the free tiles beside the change still reach each other: a way across the room through
    // the change can then go round it. So it floods from each of those tiles at once, a tile from
    // each in turn, joining floods that meet (Meet). They all meet within a few tiles of a change
    // that cuts nothing; one runs dry first when the change seals off a part of the room, after
    // walking about as much floor as that part holds. Only when nothing is known of the room is
    // the whole room walked; the answer is always the one a whole walk gives.
    //
    // A way round can stand in for a way through only because walking goes both ways: the room's
    // steps (no inner wall across, levels joined, a diagonal wall's open half) are the same from
    // either end.
    internal sealed class RoomReachability
    {
        private readonly RoomStructure _room;
        private readonly TileGrid _grid;
        // The structure's own arrays, read as they change. Inner walls are stored on the tile
        // below or left of them (RoomStructure).
        private readonly bool[] _floor;
        private readonly bool[] _solid;
        private readonly bool[] _wallEast;
        private readonly bool[] _wallNorth;

        // Scratch space kept between calls. `_taken` marks the tiles being claimed; `_seen` the
        // tiles a walk reached, by walk number, so it never needs clearing, and `_floodOf` which
        // flood reached them.
        private readonly bool[] _taken;
        private readonly int[] _seen;
        private readonly int[] _floodOf;
        private readonly int[] _open;
        private readonly List<int> _claim = new();
        private readonly List<int> _beside = new();
        private readonly List<List<int>> _floods = new();
        private readonly List<int> _heads = new();
        private readonly List<int> _joinedTo = new();
        private readonly int[] _steps = new int[8];
        private int _walk;
        // Read once per question: they can't change while it is answered.
        private bool _elevated, _diagonals;

        public RoomReachability(RoomStructure room, TileGrid grid, bool[] floor, bool[] solid, bool[] wallEast, bool[] wallNorth)
        {
            _room      = room;
            _grid      = grid;
            _floor     = floor;
            _solid     = solid;
            _wallEast  = wallEast;
            _wallNorth = wallNorth;
            _taken     = new bool[grid.Count];
            _seen      = new int[grid.Count];
            _floodOf   = new int[grid.Count];
            _open      = new int[grid.Count];
        }

        // Whether the free floor is known to be one piece as the room stands. The structure says
        // so after a change this found safe (Know) and forgets it on any other change to what
        // walking reads: floor, solids, inner and diagonal walls, levels (Forget).
        public bool KnownWhole { get; private set; }

        public void Know() => KnownWhole = true;
        public void Forget() => KnownWhole = false;

        // Whether every free tile but `claimed` can be walked to from `start` (a doorway; null = any
        // free tile) with `claimed` taken. `free`: how many free tiles the room has now.
        public bool StaysWhole(IReadOnlyList<Vector2Int> claimed, Vector2Int? start, int free)
        {
            ReadRules();
            TakeClaim(claimed);
            try
            {
                free -= _claim.Count;
                if (free <= 0) return true;
                if (_claim.Count == 0)
                {
                    if (!KnownWhole) KnownWhole = WalksAll(start, free);
                    return KnownWhole;
                }

                _beside.Clear();
                foreach (int index in _claim)
                {
                    int steps = StepsFrom(index);
                    for (int i = 0; i < steps; i++)
                        if (IsOpen(_steps[i])) _beside.Add(_steps[i]);
                }
                return Decide(start, free);
            }
            finally
            {
                foreach (int index in _claim) _taken[index] = false;
            }
        }

        // Whether the free floor is still one piece with inner walls just put up across `walls`
        // (tile pairs), `wasWhole` saying whether it was one piece before they went up.
        public bool StaysWholeAcross(IReadOnlyList<PartitionEdge> walls, bool wasWhole, Vector2Int? start, int free)
        {
            ReadRules();
            _claim.Clear();
            if (free <= 0) return true;

            KnownWhole = wasWhole;
            _beside.Clear();
            foreach (PartitionEdge wall in walls)
            {
                AddBeside(wall.Tile);
                AddBeside(wall.Other);
                if (!_diagonals) continue;
                // A wall beside a diagonal wall's tile also closes the way round the corner through
                // its open half, between tiles round the wall's two.
                foreach (Vector2Int side in GridNeighbours.Four)
                {
                    AddBeside(wall.Tile + side);
                    AddBeside(wall.Other + side);
                }
            }
            return Decide(start, free);
        }

        // Settles whether the floor less the claim is one piece from the tiles beside the change
        // (_beside): their floods decide it when the floor was known whole before; otherwise they
        // can only find it cut, and a whole walk decides the rest.
        private bool Decide(Vector2Int? start, int free)
        {
            bool known = KnownWhole;
            bool meet = _beside.Count > 0 && Meet();
            bool whole = known && _beside.Count > 0 ? meet : (meet || _beside.Count == 0) && WalksAll(start, free);
            if (_claim.Count == 0) KnownWhole = whole;
            return whole;
        }

        // Marks the claimed tiles that are free floor now; the rest (off the floor, already solid,
        // listed twice) change nothing.
        private void TakeClaim(IReadOnlyList<Vector2Int> claimed)
        {
            _claim.Clear();
            foreach (Vector2Int tile in claimed)
            {
                if (!IsFree(tile)) continue;
                int index = _grid.IndexOf(tile);
                if (_taken[index]) continue;
                _taken[index] = true;
                _claim.Add(index);
            }
        }

        private void AddBeside(Vector2Int tile)
        {
            if (IsFree(tile)) _beside.Add(_grid.IndexOf(tile));
        }

        // Floods from every tile of _beside at once, a tile from each flood in turn, joining floods
        // that meet: true once all have met, false once one runs dry before meeting the rest.
        private bool Meet()
        {
            NextWalk();
            int count = 0;
            foreach (int index in _beside)
            {
                if (_seen[index] == _walk) continue;
                _seen[index] = _walk;
                _floodOf[index] = count;
                StartFlood(count++, index);
            }

            int apart = count;
            while (apart > 1)
            {
                for (int flood = 0; flood < count && apart > 1; flood++)
                {
                    if (_joinedTo[flood] != flood) continue;
                    List<int> open = _floods[flood];
                    if (_heads[flood] == open.Count) return false;

                    int steps = StepsFrom(open[_heads[flood]++]);
                    for (int i = 0; i < steps; i++)
                    {
                        int next = _steps[i];
                        if (_taken[next] || _solid[next]) continue;
                        if (_seen[next] != _walk)
                        {
                            _seen[next] = _walk;
                            _floodOf[next] = flood;
                            open.Add(next);
                            continue;
                        }
                        int other = FloodOf(next);
                        if (other == flood) continue;
                        Join(other, flood);
                        apart--;
                    }
                }
            }
            return true;
        }

        private void StartFlood(int flood, int index)
        {
            if (_floods.Count == flood) _floods.Add(new List<int>());
            if (_heads.Count == flood)
            {
                _heads.Add(0);
                _joinedTo.Add(flood);
            }
            _floods[flood].Clear();
            _floods[flood].Add(index);
            _heads[flood] = 0;
            _joinedTo[flood] = flood;
        }

        // The flood a reached tile belongs to now, after the joins.
        private int FloodOf(int index)
        {
            int flood = _floodOf[index];
            while (_joinedTo[flood] != flood) flood = _joinedTo[flood];
            return flood;
        }

        // `from` carries on as part of `into`: what it hadn't walked yet joins into's queue.
        private void Join(int from, int into)
        {
            List<int> open = _floods[from];
            for (int i = _heads[from]; i < open.Count; i++) _floods[into].Add(open[i]);
            _heads[from] = open.Count;
            _joinedTo[from] = into;
        }

        // Whether a walk of the free, unclaimed floor from `start` reaches all `free` tiles.
        private bool WalksAll(Vector2Int? start, int free)
        {
            NextWalk();
            int first = start.HasValue ? _grid.IndexOf(start.Value) : FirstFree();
            _seen[first] = _walk;
            _open[0] = first;
            int open = 1, reached = 1;
            while (open > 0)
            {
                int steps = StepsFrom(_open[--open]);
                for (int i = 0; i < steps; i++)
                {
                    int next = _steps[i];
                    if (_seen[next] == _walk || _taken[next] || _solid[next]) continue;
                    _seen[next] = _walk;
                    _open[open++] = next;
                    reached++;
                }
            }
            return reached == free;
        }

        private void NextWalk()
        {
            if (++_walk != int.MaxValue) return;
            System.Array.Clear(_seen, 0, _seen.Length);
            _walk = 1;
        }

        private void ReadRules()
        {
            _elevated  = _room.HasElevation;
            _diagonals = _room.HasDiagonals;
        }

        // The floor tiles one step from tile `index` can be walked to as far as walls and levels
        // go, solids aside, into _steps: side steps, then corners through a diagonal wall's open half.
        private int StepsFrom(int index)
        {
            Vector2Int tile = _grid.TileAt(index);
            int count = 0;
            TrySide(index, tile, Vector2Int.up, ref count);
            TrySide(index, tile, Vector2Int.right, ref count);
            TrySide(index, tile, Vector2Int.down, ref count);
            TrySide(index, tile, Vector2Int.left, ref count);
            if (!_diagonals) return count;
            foreach (Vector2Int corner in Corners)
            {
                Vector2Int next = tile + corner;
                if (IsFloor(next) && _room.CanPassHalf(tile, next)) _steps[count++] = _grid.IndexOf(next);
            }
            return count;
        }

        private void TrySide(int index, Vector2Int tile, Vector2Int side, ref int count)
        {
            Vector2Int next = tile + side;
            if (!IsFloor(next)) return;
            int nextIndex = _grid.IndexOf(next);
            bool walled = side.x > 0 ? _wallEast[index] : side.x < 0 ? _wallEast[nextIndex]
                        : side.y > 0 ? _wallNorth[index] : _wallNorth[nextIndex];
            if (walled || (_elevated && !_room.JoinsLevels(tile, next))) return;
            _steps[count++] = nextIndex;
        }

        private static readonly Vector2Int[] Corners =
        {
            new(1, 1), new(1, -1), new(-1, -1), new(-1, 1),
        };

        private int FirstFree()
        {
            for (int index = 0; index < _floor.Length; index++)
                if (_floor[index] && !_solid[index] && !_taken[index]) return index;
            throw new System.InvalidOperationException("The room has no free floor.");
        }

        private bool IsFloor(Vector2Int tile) => _grid.Contains(tile) && _floor[_grid.IndexOf(tile)];

        private bool IsFree(Vector2Int tile) => IsFloor(tile) && !_solid[_grid.IndexOf(tile)];

        // Free floor a walk may cross: not solid and not being claimed.
        private bool IsOpen(int index) => !_solid[index] && !_taken[index];
    }
}
