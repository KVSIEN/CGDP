using System.Collections.Generic;
using UnityEngine;

namespace CGD.Level
{
    // Parts of the room built on their own and put back (WorldPocketBuilder), and pockets.
    public partial class RoomStructure
    {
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
    }
}
