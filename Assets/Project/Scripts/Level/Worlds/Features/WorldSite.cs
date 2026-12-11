using System.Collections.Generic;
using CGD.Core;
using UnityEngine;

namespace CGD.Level
{
    // One site of a world being built: a piece of its ground handed to a feature (WorldFeature) to
    // build on, such as a plateau of BIO's highlands (HighlandStructureRule). It knows where it
    // stands, how far its flat ground reaches, the way in, and what is already standing on the
    // room's ground, and it offers the parts every feature builds through (buildings, props stood
    // at a tile), so no two buildings crowd each other and the room stays whole.
    public sealed class WorldSite
    {
        // What a site keeps clear of: the doorways' fronts, the room's centre spot and anything built.
        private const RoomTileTags KeepOut = RoomTileTags.NearDoor | RoomTileTags.Centre | RoomTileTags.Structure;

        private readonly List<RectInt> _built;

        // `built` is shared by every site of the room, so each sees what the others put up.
        public WorldSite(RoomStructure structure, Vector2Int centre, int radius, Vector2 wayIn, List<RectInt> built)
        {
            Structure = structure;
            Centre    = centre;
            Radius    = radius;
            WayIn     = wayIn;
            _built    = built;
        }

        public RoomStructure Structure { get; }
        public Vector2Int    Centre    { get; }
        // Tiles from the centre its flat ground may reach (a plateau's, or a crag's top).
        public int           Radius    { get; }
        // Where the room is entered: buildings turn their doors toward it.
        public Vector2       WayIn     { get; }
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
            Structure.SetPropHeight(tile, height);
            Structure.AddFixture(new StructureFixture(tile + Vector2.one * 0.5f, facing, prefab));
            return true;
        }

        // Notes a building put up some other way (one from a building plan).
        public void AddBuilt(RectInt spot) => _built.Add(spot);

        // The rectangles of `size` (either way round) on the site's flat ground, nearest its centre first.
        public List<RectInt> SpotsFor(Vector2Int size)
        {
            var spots = new List<RectInt>();
            foreach (Vector2Int turned in new[] { size, new Vector2Int(size.y, size.x) })
                for (int y = Centre.y - Radius; y <= Centre.y + Radius - turned.y + 1; y++)
                    for (int x = Centre.x - Radius; x <= Centre.x + Radius - turned.x + 1; x++)
                    {
                        var spot = new RectInt(x, y, turned.x, turned.y);
                        if (!spots.Contains(spot) && Within(spot)) spots.Add(spot);
                    }
            spots.Sort((a, b) => (a.center - (Vector2)Centre).sqrMagnitude.CompareTo((b.center - (Vector2)Centre).sqrMagnitude));
            return spots;
        }

        // Every corner of the rectangle within the site's reach of its centre.
        private bool Within(RectInt spot)
        {
            float reach = (Radius + 0.5f) * (Radius + 0.5f);
            foreach (Vector2 corner in new[] { new Vector2(spot.xMin, spot.yMin), new Vector2(spot.xMax, spot.yMin), new Vector2(spot.xMin, spot.yMax), new Vector2(spot.xMax, spot.yMax) })
                if ((corner - (Vector2)Centre - Vector2.one * 0.5f).sqrMagnitude > reach) return false;
            return true;
        }
    }
}
