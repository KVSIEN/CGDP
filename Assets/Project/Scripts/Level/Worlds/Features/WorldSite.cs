using System;
using System.Collections.Generic;
using CGD.Core;
using UnityEngine;

namespace CGD.Level
{
    // One site of a world being built: a piece of its ground handed to a feature (WorldFeature) to
    // build on. Every world's builder hands them out, each of a kind (Slot): a highland's plateaus,
    // paths and the gullies they dip through (HighlandStructureRule), a town's empty lots, alleys,
    // streets and building fronts (TownStructureRule), a shopfront pavilion's front
    // (FrontagesStructureRule), a shrine's gate path (TerracedGroundsStructureRule), open ground left in any world
    // (OpenGroundStructureRule), a building's bare rooms (BuildingStructureRule: a crypt's vaults),
    // each doorway's way in (WaysInStructureRule: a cave's passages). It knows where it stands, the
    // way in and what is already standing on the room's ground, and it offers the parts every
    // feature builds through (buildings, props stood at a tile or against a wall), so no two
    // buildings crowd each other and the room stays whole.
    //
    // A site is round (Round: as far as a radius from its centre, a plateau) or a rectangle (Area:
    // a lot, a stretch of street), and a lane also has its Path, the tiles along it in order.
    public sealed class WorldSite
    {
        // What a site keeps clear of: the doorways' fronts, the room's centre spot and anything built.
        public const RoomTileTags KeepOut = RoomTileTags.NearDoor | RoomTileTags.Centre | RoomTileTags.Structure;
        // How far a prop against a wall sits from its tile's middle toward the wall, in tiles, at
        // most, as a room's wall props do.
        public const float WallSetBack = 0.25f;

        private readonly List<RectInt> _built;
        private readonly int _radius;

        private WorldSite(RoomStructure structure, SiteSlot slot, RectInt bounds, Vector2Int centre, int radius, Vector2 wayIn,
                          List<RectInt> built, IReadOnlyList<Vector2Int> path)
        {
            Structure = structure;
            Slot      = slot;
            Bounds    = bounds;
            Centre    = centre;
            _radius   = radius;
            WayIn     = wayIn;
            _built    = built;
            Path      = path ?? Array.Empty<Vector2Int>();
        }

        // The square of tiles within `half` of `centre`, each way.
        public static RectInt SquareAround(Vector2Int centre, int half) => new(centre.x - half, centre.y - half, half * 2 + 1, half * 2 + 1);

        // A round site: the tiles within `radius` of `centre` (a plateau, a clearing). `built` is
        // shared by every site of the room, so each sees what the others put up.
        public static WorldSite Round(RoomStructure structure, SiteSlot slot, Vector2Int centre, int radius, Vector2 wayIn, List<RectInt> built) =>
            new(structure, slot, SquareAround(centre, radius), centre, radius, wayIn, built, null);

        // A rectangular site (a lot, a stretch of street or alley), its centre the middle tile; a
        // lane's `path` runs along it, tile by tile.
        public static WorldSite Area(RoomStructure structure, SiteSlot slot, RectInt bounds, Vector2 wayIn, List<RectInt> built,
                                     IReadOnlyList<Vector2Int> path = null) =>
            new(structure, slot, bounds, new Vector2Int(bounds.x + bounds.width / 2, bounds.y + bounds.height / 2), -1, wayIn, built, path);

        // A way as a site: the rectangle `path` runs through, entered at its first tile (a shrine's
        // gate path from the way in, a doorway's walk to the centre, a highland path's stretch).
        public static WorldSite Along(RoomStructure structure, SiteSlot slot, IReadOnlyList<Vector2Int> path, List<RectInt> built)
        {
            Vector2Int min = path[0], max = path[0];
            foreach (Vector2Int tile in path)
            {
                min = Vector2Int.Min(min, tile);
                max = Vector2Int.Max(max, tile);
            }
            return Area(structure, slot, new RectInt(min, max - min + Vector2Int.one), path[0], built, path);
        }

        // A building's front as a site (Frontage): the strip of way a tile out from the `front` side
        // of `building`, from one end of that wall to the other, its wall beside it. Null where part
        // of the strip is outside the room. A town house's front, a shopfront pavilion's.
        // `sign`: what the building hangs out front (BuildingPlan › Front Sign), for a feature that takes it.
        public static WorldSite Front(RoomStructure structure, RectInt building, Vector2Int front, List<RectInt> built, GameObject sign = null)
        {
            var along = new Vector2Int(Mathf.Abs(front.y), Mathf.Abs(front.x));
            Vector2Int start = new(front.x > 0 ? building.xMax : front.x < 0 ? building.xMin - 1 : building.xMin,
                                   front.y > 0 ? building.yMax : front.y < 0 ? building.yMin - 1 : building.yMin);
            int length = along.x != 0 ? building.width : building.height;
            var line = new List<Vector2Int>(length);
            for (int i = 0; i < length; i++)
            {
                Vector2Int tile = start + along * i;
                if (!structure.Contains(tile)) return null;
                line.Add(tile);
            }
            WorldSite site = Along(structure, SiteSlot.Frontage, line, built);
            site.Sign = sign;
            return site;
        }

        // A part of this site: the rectangle `bounds` (inside it), its centre at `centre` (a corner
        // of a castle, its front), sharing what is built, so parts of one feature (CompoundFeature)
        // see each other and the rest of the room.
        public WorldSite Part(RectInt bounds, Vector2Int centre) => new(Structure, Slot, bounds, centre, -1, WayIn, _built, Path);

        // Where a room is entered: the doorway a player arrives by, else its first, else its anchor.
        public static Vector2 WayInto(RoomStructure structure) =>
            structure.Arrival ?? (structure.Entrances.Count > 0 ? structure.Entrances[0] : structure.Footprint.Anchor);

        public RoomStructure Structure { get; }
        public SiteSlot      Slot      { get; }
        // The rectangle the site lies in (a round site's, the square round its circle).
        public RectInt       Bounds    { get; }
        public Vector2Int    Centre    { get; }
        // Where the room is entered: buildings turn their doors toward it.
        public Vector2       WayIn     { get; }
        // Along a lane, its tiles from one end to the other; empty for other sites.
        public IReadOnlyList<Vector2Int> Path { get; }
        // The sign of the building a Frontage site is the front of, when its plan has one.
        public GameObject Sign { get; private set; }
        // Every building standing on the room's ground so far.
        public IReadOnlyList<RectInt> Built => _built;

        // The rectangle of `size` with its middle on the centre.
        public RectInt Middle(Vector2Int size) => new(Centre.x - size.x / 2, Centre.y - size.y / 2, size.x, size.y);

        // Floor all of one level, free, out of the doorways' fronts and the centre spot, and a tile
        // clear of every building already standing.
        public bool IsFlatAndClear(RectInt spot)
        {
            if (!Structure.Contains(spot.min)) return false;
            int level = Structure.LevelOf(spot.min);
            foreach (Vector2Int tile in spot.allPositionsWithin)
                if (!Structure.IsFree(tile) || Structure.Has(tile, KeepOut) || Structure.LevelOf(tile) != level) return false;
            var apart = new RectInt(spot.x - 1, spot.y - 1, spot.width + 2, spot.height + 2);
            foreach (RectInt other in _built)
                if (apart.Overlaps(other)) return false;
            return true;
        }

        // A walled, roofed one-room building (SiteBuilding) on `spot`, its door toward `facing`.
        public bool TryBuilding(RectInt spot, RoomFunction function, RoomLayout layout, string name, Vector2 facing)
        {
            if (function == null || !IsFlatAndClear(spot) || !SiteBuilding.TryBuild(Structure, spot, function, layout, name, facing, out _)) return false;
            _built.Add(spot);
            return true;
        }

        // A one-room building on the middle of the site, as large as it rolls or smaller down to
        // the least, its door toward the way in.
        public bool TryMiddleBuilding(RoomFunction function, RoomLayout layout, string name, Vector2Int minSize, Vector2Int maxSize, RandomStream random)
        {
            (Vector2Int min, Vector2Int max) = SiteSize.ForBuilding(minSize, maxSize);
            foreach (Vector2Int size in SiteSize.DownFrom(SiteSize.Roll(min, max, random), min))
                if (TryBuilding(Middle(size), function, layout, name, WayIn)) return true;
            return false;
        }

        // A one-room building as large as it rolls or smaller, on the free spot nearest the centre
        // that leaves the centre itself open (a green, a yard), its door toward the centre.
        public bool TryBuildingRound(RoomFunction function, RoomLayout layout, string name, Vector2Int minSize, Vector2Int maxSize, RandomStream random)
        {
            (Vector2Int min, Vector2Int max) = SiteSize.ForBuilding(minSize, maxSize);
            Vector2 middle = Centre + Vector2.one * 0.5f;
            foreach (Vector2Int size in SiteSize.DownFrom(SiteSize.Roll(min, max, random), min))
                foreach (RectInt spot in SpotsFor(size))
                    if (!spot.Contains(Centre) && TryBuilding(spot, function, layout, name, middle)) return true;
            return false;
        }

        // A prop of `height` metres stood at `tile` (StructureFixture), its +Z toward `facing`, on
        // flat free ground of the centre's level. It takes the tile as a prop of its height would,
        // so it is seen over or is cover as its height says.
        public bool TryStandProp(Vector2Int tile, Vector2Int facing, GameObject prefab, float height)
        {
            if (!IsFlatAndClear(new RectInt(tile, Vector2Int.one)) || Structure.LevelOf(tile) != Structure.LevelOf(Centre)) return false;
            if (!Structure.TryClaim(new[] { tile }, RoomTileTags.Prop)) return false;
            Structure.StandFixture(tile, facing, prefab, height);
            return true;
        }

        // Something walked through (long grass) laid on the open floor of `tile`, of the centre's
        // level, its +Z toward `facing`. It takes no floor, so the room stays whole and the way
        // through it open, but the tile is kept clear of furniture (Access) so it stays somewhere
        // to hide; only on free floor off what every site keeps clear (doorways' fronts, the centre).
        public bool TryLay(Vector2Int tile, Vector2Int facing, GameObject prefab)
        {
            if (!Structure.IsFree(tile) || Structure.Has(tile, KeepOut) || Structure.LevelOf(tile) != Structure.LevelOf(Centre)) return false;
            Structure.Tag(tile, RoomTileTags.Access);
            Structure.AddFixture(new StructureFixture(tile + Vector2.one * 0.5f, facing, prefab));
            return true;
        }

        // A prop of `height` metres stood at `tile` against its wall on side `wall` (HasTallWall),
        // pushed back to it as a room's wall props are and facing away from it: a niche, a shelf.
        // It takes the tile as TryStandProp does.
        public bool TryStandPropAgainstWall(Vector2Int tile, Vector2Int wall, GameObject prefab, float height)
        {
            if (!HasTallWall(tile, wall) || !IsFlatAndClear(new RectInt(tile, Vector2Int.one)) || Structure.LevelOf(tile) != Structure.LevelOf(Centre)) return false;
            if (!Structure.TryClaim(new[] { tile }, RoomTileTags.Prop)) return false;
            Structure.SetPropHeight(tile, height);
            Structure.AddFixture(new StructureFixture(PropWallClearance.WallSpot(tile, wall, prefab, WallSetBack), -wall, prefab));
            return true;
        }

        // A cache (a prop holding loot: LootContainer) of `height` metres stood where a player
        // learns to look for it: out in the open air of this site, tucked against something the site
        // built (a fence, a wall stump, a prop, the side of raised floor), on the tile of those
        // farthest from the way in, so it is found by going through what stands here rather than
        // round it. It faces the way in. False where nothing on the site has such a tile.
        public bool TryStandCache(GameObject prefab, float height)
        {
            if (prefab == null) return false;

            var spots = new List<Vector2Int>();
            foreach (Vector2Int tile in Bounds.allPositionsWithin)
                if (Within(new RectInt(tile, Vector2Int.one)) && CanHoldCache(tile) && IsTucked(tile)) spots.Add(tile);
            Vector2 middle = Centre;
            spots.Sort((a, b) =>
            {
                int byFar = ((Vector2)b - WayIn).sqrMagnitude.CompareTo(((Vector2)a - WayIn).sqrMagnitude);
                return byFar != 0 ? byFar : ((Vector2)a - middle).sqrMagnitude.CompareTo(((Vector2)b - middle).sqrMagnitude);
            });

            foreach (Vector2Int tile in spots)
            {
                if (!Structure.TryClaim(new[] { tile }, RoomTileTags.Prop)) continue;
                Vector2Int facing = SiteBuilding.FrontsToward(new RectInt(tile, Vector2Int.one), WayIn)[0];
                Structure.StandFixture(tile, facing, prefab, height);
                return true;
            }
            return false;
        }

        // Free open-air floor nothing else needs: off what every site keeps clear, a way through
        // (walkway, a gate's tiles), a flight's landing, a walled-in place and anywhere roofed.
        private bool CanHoldCache(Vector2Int tile)
        {
            const RoomTileTags Busy = KeepOut | RoomTileTags.Walkway | RoomTileTags.Access | RoomTileTags.Landing | RoomTileTags.Enclosed;
            return Structure.IsFree(tile) && !Structure.Has(tile, Busy) && !Structure.IsRoofed(tile) && !Structure.HasFixtureIn(tile);
        }

        // Beside something built: an inner wall or fence on one of its sides, a prop, block or
        // fixture next to it, or floor raised over it.
        private bool IsTucked(Vector2Int tile)
        {
            foreach (Vector2Int side in CGD.Algorithms.GridNeighbours.Four)
            {
                Vector2Int next = tile + side;
                if (!Structure.Contains(next)) continue;
                if (Structure.IsPartitioned(tile, next) || Structure.Has(next, RoomTileTags.Structure | RoomTileTags.Prop)
                    || Structure.HasFixtureIn(next) || Structure.LevelOf(next) > Structure.LevelOf(tile)) return true;
            }
            return false;
        }

        // The room's own wall on side `side` of `tile`, or an inner wall there that hides someone
        // standing; never a doorway. What a prop can be stood against (a route's pipes, a niche).
        public bool HasTallWall(Vector2Int tile, Vector2Int side)
        {
            Vector2Int beyond = tile + side;
            if (!Structure.Contains(beyond)) return true;
            if (!Structure.IsPartitioned(tile, beyond)) return false;
            foreach (PartitionEdge edge in Structure.Partitions)
                if ((edge.Tile == tile && edge.Other == beyond) || (edge.Tile == beyond && edge.Other == tile))
                    return !edge.HasDoor && !CoverHeights.IsLow(edge.Height);
            return true;
        }

        // Builds `feature` here (with the room's place when one is given), noting on the room
        // whether it stood (RoomStructure.Features). The way a world's builders try a feature on a
        // site they hand out; a compound's parts and a ruin's copy build straight through TryBuild.
        public bool TryBuild(WorldFeature feature, HostedPlace? place, RandomStream random)
        {
            bool stood = feature.TryBuild(this, place, random);
            Structure.NoteFeature(feature, Slot, stood);
            return stood;
        }

        // Notes a building put up some other way (one from a building plan).
        public void AddBuilt(RectInt spot) => _built.Add(spot);

        // Builds `feature` (with no place of its own) on a copy of the room, leaving this one as it
        // was, and says what it put up (SitePieces); null when it built nothing. It draws from
        // `random` as it would building here, so a wrapper (RuinedFeature) sees the same build.
        public SitePieces TryOnCopy(WorldFeature feature, RandomStream random)
        {
            var copy = new WorldSite(Structure.Copy(), Slot, Bounds, Centre, _radius, WayIn, new List<RectInt>(_built), Path);
            if (!feature.TryBuild(copy, null, random)) return null;
            var pieces = new SitePieces(Structure, copy.Structure, _built, copy._built);
            return pieces.IsEmpty ? null : pieces;
        }

        // The rectangles of `size` (either way round) on the site, nearest its centre first.
        public List<RectInt> SpotsFor(Vector2Int size)
        {
            var spots = new List<RectInt>();
            foreach (Vector2Int turned in new[] { size, new Vector2Int(size.y, size.x) })
                for (int y = Bounds.yMin; y <= Bounds.yMax - turned.y; y++)
                    for (int x = Bounds.xMin; x <= Bounds.xMax - turned.x; x++)
                    {
                        var spot = new RectInt(x, y, turned.x, turned.y);
                        if (!spots.Contains(spot) && Within(spot)) spots.Add(spot);
                    }
            spots.Sort((a, b) => (a.center - (Vector2)Centre).sqrMagnitude.CompareTo((b.center - (Vector2)Centre).sqrMagnitude));
            return spots;
        }

        // Every tile of `rect` inside the site's bounds (for a round site, the square round its circle).
        public bool InBounds(RectInt rect) =>
            rect.xMin >= Bounds.xMin && rect.yMin >= Bounds.yMin && rect.xMax <= Bounds.xMax && rect.yMax <= Bounds.yMax;

        // Inside the site: a rectangle's every tile in its bounds, and for a round site every corner
        // within its reach of the centre.
        private bool Within(RectInt spot)
        {
            if (!InBounds(spot)) return false;
            if (_radius < 0) return true;
            float reach = (_radius + 0.5f) * (_radius + 0.5f);
            foreach (Vector2 corner in new[] { new Vector2(spot.xMin, spot.yMin), new Vector2(spot.xMax, spot.yMin), new Vector2(spot.xMin, spot.yMax), new Vector2(spot.xMax, spot.yMax) })
                if ((corner - (Vector2)Centre - Vector2.one * 0.5f).sqrMagnitude > reach) return false;
            return true;
        }
    }
}
