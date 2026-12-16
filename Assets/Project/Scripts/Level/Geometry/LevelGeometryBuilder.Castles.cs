using UnityEngine;
using CGD.Map;

namespace CGD.Level
{
    // Castles (keeps, towers, battlements) and the corridors' tiles, flights and fills.
    public partial class LevelGeometryBuilder
    {
        // The castles: each keep standing in this deck's rooms, and battlements on the walls standing
        // on keeps of the deck below, all in the stone of the world the keep stands in (StoneOf).
        private void AddCastles(LevelLayout layout, LevelWallPlan wallPlan, WallKitChoice kits, MeshesByMaterial<BoxMeshBuilder> stone)
        {
            AddKeeps(layout, stone);
            Battlements.Add(layout, wallPlan, kits, keep => stone.For(StoneOf(keep)), _settings.WallThickness,
                            _settings.FloorThickness, layout.DeckHeight - _settings.FloorThickness);
        }

        // A stairwell's walls: in its keep's stone when it is that keep's stair tower
        // (LevelLayout.CastleAt), else with the rest of the structure.
        private BoxMeshBuilder TowerWalls(LevelLayout layout, LevelStairwell stairwell, DeckSolids solids) =>
            layout.CastleAt(stairwell.LowerDeck, stairwell.Shaft.min) is { } keep ? solids.Stone.For(StoneOf(keep)) : solids.Structure;

        // The kit's stone of the outdoor room a keep stands in, else the walls' material.
        private Material StoneOf(LevelKeep keep)
        {
            Material stone = _settings.WallKitFor(keep.Lower)?.Stone;
            return stone != null ? stone : _settings.WallMaterial;
        }

        // Each keep (LevelLayout.Keeps) as solid stone, part of the outdoor room it stands in: from
        // under the ground up to the bottom of the floor on top of it, the upper room's or its porch's.
        private void AddKeeps(LevelLayout layout, MeshesByMaterial<BoxMeshBuilder> stones)
        {
            if (layout.Keeps.Count == 0) return;
            var slabs = new TileSlabs(layout);
            foreach (LevelKeep keep in layout.Keeps)
            {
                int deck = keep.Upper.Deck;
                float under = layout.DeckBase(deck);
                BoxMeshBuilder stone = stones.For(StoneOf(keep));
                using (stone.OwnedBy(keep.Lower))
                    foreach (Vector2Int tile in keep.Tiles)
                    {
                        LevelRoom above = layout.RoomAt(deck, tile);
                        slabs.Add(stone, tile, -KeepFooting, under + FloorSpan(above?.Structure, tile).bottom);
                    }
            }
            slabs.Build();
        }

        // The lowest level of the tile and the eight round it in the room: the surface never dips below it there.
        private static int LowestAround(RoomStructure structure, Vector2Int tile)
        {
            int lowest = structure.LevelOf(tile);
            for (int dy = -1; dy <= 1; dy++)
                for (int dx = -1; dx <= 1; dx++)
                {
                    var near = new Vector2Int(tile.x + dx, tile.y + dy);
                    if (structure.Contains(near)) lowest = Mathf.Min(lowest, structure.LevelOf(near));
                }
            return lowest;
        }

        // A corridor tile's slab: solid from under its deck's floor up to its own (a corridor climbing
        // to a raised doorway stands on what it climbs over), a flight's up to its foot.
        private void AddCorridorTile(LevelLayout layout, TileSlabs slabs, BoxMeshBuilder floors, Vector2Int t) =>
            slabs.Add(floors, t, -_settings.FloorThickness, layout.FloorHeight(t));

        // A flight on each corridor tile that climbs toward a raised doorway (CorridorSteps).
        private void AddCorridorFlights(LevelLayout layout, BoxMeshBuilder stairs, Transform parent)
        {
            foreach (LevelCorridor corridor in layout.Corridors)
            {
                if (corridor.Steps == null || corridor.Deck != layout.PlanDeck) continue;
                for (int i = 0; i < corridor.Tiles.Count; i++)
                    if (corridor.Steps.HasFlight(i))
                        FlightGeometry.Add(layout, _settings, corridor.Tiles[i], corridor.Steps.UpAt(i), layout.FloorHeight(corridor.Tiles[i]),
                                           RoomElevation.StepHeight, stairs, parent);
            }
        }

        // How high a diagonal corridor's notch stands (LevelWallPlan.Fills): the corridor's floor round its corner.
        private static float FillRise(LevelLayout layout, (Vector2 a, Vector2 corner, Vector2 b) fill) =>
            layout.CorridorRiseNear((fill.a + fill.corner + fill.b) / 3f);

        // A triangle of floor (or ceiling) a diagonal wall takes in (LevelWallPlan.Fills), from `bottom` to `top` metres.
        private static void AddFill(LevelLayout layout, BoxMeshBuilder boxes, (Vector2 a, Vector2 corner, Vector2 b) fill, float bottom, float top) =>
            boxes.AddPrism(fill.a * layout.TileSize, fill.corner * layout.TileSize, fill.b * layout.TileSize, bottom, top);
    }
}
