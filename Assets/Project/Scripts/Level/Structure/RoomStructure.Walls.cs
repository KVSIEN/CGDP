using System.Collections.Generic;
using UnityEngine;

namespace CGD.Level
{
    // Inner walls: diagonals, half-height props, partitions, gaps and openings, spaces and roofs.
    public partial class RoomStructure
    {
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
    }
}
