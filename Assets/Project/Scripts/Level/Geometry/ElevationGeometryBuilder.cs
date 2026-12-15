using System.Collections.Generic;
using CGD.Algorithms;
using UnityEngine;

namespace CGD.Level
{
    // Builds what a room's floor levels add to its geometry (RoomStructure.Elevations): the floor
    // under each tile reaching down to its lowest neighbour, so a raised floor shows its face and
    // a sunken one its sides; a ramp of stairs on each flight; a ramp of ground the full width of
    // the tile on each slope, so slopes side by side read as one bank, and a diagonal one on each
    // corner of a mound or crater; a long flight a step a tile, railed where it stands over the
    // floor beside it; a gap in a ledge's guard where a ladder climbs it; each skybridge's deck
    // between two galleries, railed along both sides; a sheer half-tile of ground on a platform's cut corner, its
    // guard across the diagonal; a railing along each railed ledge; and each overpass's deck,
    // with a flight onto each end and a railing along both sides. Stairs and railings are the
    // settings' prefabs when it has them, plain boxes otherwise (railings the world's own where it
    // has one: WorldForm › Railing); ground and decks are always boxes.
    public sealed class ElevationGeometryBuilder
    {
        // A flight's ramp, without a prefab: this share of the tile wide, this many metres thick.
        private const float StairWidthShare = 0.9f;
        private const float StairThickness  = 0.2f;
        // A mound's or crater's corner ramp: this share of the tile's diagonal wide, tucked between the slopes beside it.
        private const float CornerWidthShare = 0.5f;
        // A railing, without a prefab: metres thick, and how far in from the ledge it stands
        // (RoomElevation.GuardHeight tall, as the half wall).
        private const float RailHeight    = RoomElevation.GuardHeight;
        private const float RailThickness = 0.08f;
        // A half wall: metres thick, its outer face flush with the ledge.
        private const float HalfWallThickness = 0.2f;
        private const float RailInset     = 0.15f;
        // The gap left in a deck's railing, or a ledge's guard, over a ladder up its side (LedgeLadder).
        private const float LadderGap     = 1.1f;
        // The kit's stairs and railing prefabs are made for this tile size (PlaceholderPropBuilder.TileMetres).
        private const float KitTileMetres = 3f;

        private readonly LevelBuildSettings _settings;
        private readonly LevelLayout _layout;

        public ElevationGeometryBuilder(LevelBuildSettings settings, LevelLayout layout)
        {
            _settings = settings;
            _layout   = layout;
        }

        // Where a tile's floor slab runs, in metres: from under the lowest floor beside it (so the
        // slab's side closes the gap down to it) to its own floor. Flat floor gives the plain slab.
        public static (float bottom, float top) FloorSpan(RoomStructure structure, Vector2Int tile, float thickness)
        {
            int level = structure.LevelOf(tile), lowest = level;
            if (structure.HasElevation)
                foreach (Vector2Int side in GridNeighbours.Four)
                    if (structure.Contains(tile + side)) lowest = Mathf.Min(lowest, structure.LevelOf(tile + side));
            return (RoomElevation.HeightOf(lowest) - thickness, RoomElevation.HeightOf(level));
        }

        // The room's stairs, slopes, railings, half walls and decks: boxes into `stairs`, `ground`,
        // `railings`, `halfWalls` (low cover) and `decks`, prefabs under `parent`.
        public void Build(LevelRoom room, BoxMeshBuilder stairs, BoxMeshBuilder ground, BoxMeshBuilder railings, BoxMeshBuilder halfWalls,
                          BoxMeshBuilder decks, Transform parent)
        {
            RoomStructure structure = room.Structure;
            if (structure == null) return;

            GameObject roomRailing = RailingOf(room.Form);
            foreach (Overpass overpass in structure.Overpasses) AddOverpass(structure, overpass, stairs, decks, railings, roomRailing, parent);
            foreach (Gallery gallery in structure.Galleries) AddGallery(structure, gallery, stairs, decks, railings, roomRailing, parent);
            foreach (Skybridge bridge in structure.Skybridges) AddSkybridge(structure, bridge, decks, railings, roomRailing, parent);
            if (!structure.HasElevation) return;

            foreach (ElevatedArea area in structure.Elevations)
            {
                // A pocket of another world (a shrine terrace in the city) is railed as that world.
                GameObject railing = area.Tiles.Count > 0 ? RailingOf(room.FormAt(area.Tiles[0])) : roomRailing;
                foreach (StairFlight flight in area.Stairs)
                    for (int step = 0; step < flight.Rise; step++)
                    {
                        StairFlight one = flight.Step(step);
                        if (flight.Slope) AddRamp(structure, one.Tile, one.Up, 1f, ground);
                        else AddStairs(structure, one, stairs, parent);
                        if (step > 0) AddRailsOverDrops(structure, one, railings);
                    }
                foreach (GroundCorner corner in area.Corners)
                {
                    if (corner.Sheer) AddCutCorner(structure, area, corner, ground, railings, halfWalls, railing, parent);
                    else AddRamp(structure, corner.Tile, corner.Up, CornerWidthShare, ground);
                }
                if (area.Guards.Any) AddGuards(structure, area, railings, halfWalls, railing, parent);
            }
        }

        // The railing prefab a world's railings are (WorldForm › Railing), else the settings'; null = plain bars.
        private GameObject RailingOf(WorldForm form) => form != null && form.Railing != null ? form.Railing : _settings.RailingPrefab;

        // A deck slab over each of its tiles, its top at the deck's level; a flight up onto each
        // end, with a sloped rail along both its sides (it climbs a metre above the floor round
        // it); a railing along both sides of the deck, so nobody falls off it.
        private void AddOverpass(RoomStructure structure, Overpass overpass, BoxMeshBuilder stairs, BoxMeshBuilder decks,
                                 BoxMeshBuilder railings, GameObject railing, Transform parent)
        {
            float tile = _layout.TileSize, top = RoomElevation.HeightOf(overpass.Level);
            Vector3 along = new(overpass.Along.x, 0f, overpass.Along.y);
            Vector3 across = new(-along.z, 0f, along.x);
            foreach (Vector2Int deck in overpass.Deck)
            {
                Vector3 middle = _layout.TileToLocal(deck);
                decks.AddBox(middle + Vector3.up * (top - RoomElevation.DeckThickness * 0.5f), new Vector3(tile, RoomElevation.DeckThickness, tile));
                foreach (float side in new[] { 1f, -1f })
                {
                    Vector3 inward = -across * side;
                    Vector3 foot = middle - inward * (tile * 0.5f - RailInset) + Vector3.up * top;
                    AddDeckRailing(structure, deck, foot, inward, railings, railing, parent);
                }
            }
            foreach (StairFlight flight in overpass.Stairs)
            {
                AddStairs(structure, flight, stairs, parent);
                AddFlightRails(structure, flight, railings);
            }
        }

        // A deck slab over each tile between the galleries it joins, its top at their level,
        // railed along both sides; its ends are the galleries' own decks, left open toward it.
        private void AddSkybridge(RoomStructure structure, Skybridge bridge, BoxMeshBuilder decks, BoxMeshBuilder railings,
                                  GameObject railing, Transform parent)
        {
            float tile = _layout.TileSize, top = RoomElevation.HeightOf(bridge.Level);
            Vector3 along = new(bridge.Along.x, 0f, bridge.Along.y);
            Vector3 across = new(-along.z, 0f, along.x);
            foreach (Vector2Int deck in bridge.Deck)
            {
                Vector3 middle = _layout.TileToLocal(deck);
                decks.AddBox(middle + Vector3.up * (top - RoomElevation.DeckThickness * 0.5f), new Vector3(tile, RoomElevation.DeckThickness, tile));
                foreach (float side in new[] { 1f, -1f })
                {
                    Vector3 inward = -across * side;
                    AddDeckRailing(structure, deck, middle - inward * (tile * 0.5f - RailInset) + Vector3.up * top, inward, railings, railing, parent);
                }
            }
        }

        // A rail along each side of a flight, following its slope a railing's height above it.
        private void AddFlightRails(RoomStructure structure, StairFlight flight, BoxMeshBuilder boxes)
        {
            foreach (int sign in new[] { 1, -1 }) AddFlightRail(structure, flight, sign, boxes);
        }

        // A long flight's step standing over the floor beside it (StairFlight.Rise): a rail on each
        // side it drops from, so nobody steps off the side of the climb. Not toward a wall, the
        // floor or flight it is level with (a wide flight), or higher floor.
        private void AddRailsOverDrops(RoomStructure structure, StairFlight step, BoxMeshBuilder boxes)
        {
            var across = new Vector2Int(-step.Up.y, step.Up.x);
            foreach (int sign in new[] { 1, -1 })
            {
                Vector2Int beside = step.Tile + across * sign;
                if (structure.Contains(beside) && !structure.IsPartitioned(step.Tile, beside)
                    && structure.LevelOf(beside) < structure.LevelOf(step.Tile))
                    AddFlightRail(structure, step, sign, boxes);
            }
        }

        // A rail along one side of a one-tile flight (`sign` +1: to the left of the climb), following its slope.
        private void AddFlightRail(RoomStructure structure, StairFlight flight, int sign, BoxMeshBuilder boxes)
        {
            float run = _layout.TileSize, rise = RoomElevation.StepHeight;
            float low = RoomElevation.HeightOf(structure.LevelOf(flight.Tile));
            Vector3 up = new(flight.Up.x, 0f, flight.Up.y), side = new(-up.z, 0f, up.x);
            Quaternion slope = Quaternion.LookRotation(up) * Quaternion.Euler(-Mathf.Atan2(rise, run) * Mathf.Rad2Deg, 0f, 0f);
            Vector3 middle = _layout.TileToLocal(flight.Tile) + Vector3.up * (low + rise * 0.5f + RailHeight * 0.5f);
            var size = new Vector3(RailThickness, RailHeight, Mathf.Sqrt(run * run + rise * rise));
            boxes.AddBox(middle + side * (sign * (run * 0.5f - RailInset)), size, slope);
        }

        // A deck slab over each of its tiles, its top at the gallery's level, railed along its open
        // side (and its wall side too where the room's wall stops short of a railing over it,
        // OpenOverWall) and across an end with no stair; under each stair tile a solid block up to its foot,
        // the flight on it (FlightGeometry, as a corridor's), with a sloped rail along its open side
        // (on the upper flight of a turning gallery, the side over the lower one); and a turning
        // gallery's landing, solid up to its level, railed where it isn't met by a flight or the wall.
        private void AddGallery(RoomStructure structure, Gallery gallery, BoxMeshBuilder stairs, BoxMeshBuilder decks, BoxMeshBuilder railings,
                                GameObject railing, Transform parent)
        {
            if (gallery.Approaches)
            {
                AddApproach(gallery, stairs, parent);
                return;
            }
            float tile = _layout.TileSize, top = RoomElevation.HeightOf(gallery.Level), rise = RoomElevation.StepHeight;
            var wall = new Vector3(gallery.Wall.x, 0f, gallery.Wall.y);
            var along = new Vector3(gallery.Along.x, 0f, gallery.Along.y);
            foreach (Vector2Int deck in gallery.Deck)
            {
                Vector3 middle = _layout.TileToLocal(deck);
                decks.AddBox(middle + Vector3.up * (top - RoomElevation.DeckThickness * 0.5f), new Vector3(tile, RoomElevation.DeckThickness, tile));
                AddDeckRailing(structure, deck, middle - wall * (tile * 0.5f - RailInset) + Vector3.up * top, wall, railings, railing, parent);
                if (OpenOverWall(structure, deck, gallery.Wall, top))
                    AddDeckRailing(structure, deck, middle + wall * (tile * 0.5f - RailInset) + Vector3.up * top, -wall, railings, railing, parent);
            }
            // A lift's end is shut by its gate instead (LiftGeometryBuilder).
            if (gallery.Deck.Count > 0 && !gallery.StairsBothEnds && !gallery.HasLift)
            {
                Vector3 end = _layout.TileToLocal(gallery.Deck[gallery.Deck.Count - 1]);
                AddRailing(end + along * (tile * 0.5f - RailInset) + Vector3.up * top, Quaternion.LookRotation(-along), railings, railing, parent);
            }

            foreach (GalleryFlight flight in gallery.Stairs)
            {
                Vector3 middle = _layout.TileToLocal(flight.Tile);
                float foot = RoomElevation.HeightOf(flight.Step);
                if (foot > 0.01f) stairs.AddBox(middle + Vector3.up * (foot * 0.5f), new Vector3(tile, foot, tile));
                FlightGeometry.Add(_layout, _settings, flight.Tile, flight.Up, foot, rise, stairs, parent);

                var up = new Vector3(flight.Up.x, 0f, flight.Up.y);
                Quaternion slope = Quaternion.LookRotation(up) * Quaternion.Euler(-Mathf.Atan2(rise, tile) * Mathf.Rad2Deg, 0f, 0f);
                Vector3 rail = middle - wall * (tile * 0.5f - RailInset) + Vector3.up * (foot + rise * 0.5f + RailHeight * 0.5f);
                railings.AddBox(rail, new Vector3(RailThickness, RailHeight, Mathf.Sqrt(tile * tile + rise * rise)), slope);
            }
            AddLanding(gallery, stairs, railings, railing, parent);
        }

        // A grand stair (Gallery.Approach), all of it stone: its top row and landings solid to their
        // levels, each flight on a block up to its foot (FlightGeometry, as a gallery's), and a
        // balustrade along each outer side, sloping with the flights, so the climb reads as one
        // broad stair rather than a column of steps.
        private void AddApproach(Gallery gallery, BoxMeshBuilder stone, Transform parent)
        {
            float tile = _layout.TileSize, rise = RoomElevation.StepHeight;
            var tiles = new HashSet<Vector2Int>(gallery.Solid);
            foreach (Vector2Int deck in gallery.Deck) AddBlock(stone, deck, RoomElevation.HeightOf(gallery.Level), gallery, tiles);
            foreach (Vector2Int landing in gallery.Landings) AddBlock(stone, landing, RoomElevation.HeightOf(gallery.LandingLevel), gallery, tiles);
            foreach (GalleryFlight flight in gallery.Stairs)
            {
                float foot = RoomElevation.HeightOf(flight.Step);
                if (foot > 0.01f) stone.AddBox(_layout.TileToLocal(flight.Tile) + Vector3.up * (foot * 0.5f), new Vector3(tile, foot, tile));
                FlightGeometry.Add(_layout, _settings, flight.Tile, flight.Up, foot, rise, stone, parent);
                foreach (Vector2Int side in OuterSides(gallery, flight.Tile, tiles)) AddBalustrade(stone, flight.Tile, side, foot, flight.Up);
            }
        }

        // A tile of an approach solid to `top`, with its balustrade along each outer side.
        private void AddBlock(BoxMeshBuilder stone, Vector2Int tile, float top, Gallery gallery, HashSet<Vector2Int> tiles)
        {
            stone.AddBox(_layout.TileToLocal(tile) + Vector3.up * (top * 0.5f), new Vector3(_layout.TileSize, top, _layout.TileSize));
            foreach (Vector2Int side in OuterSides(gallery, tile, tiles)) AddBalustrade(stone, tile, side, top, Vector2Int.zero);
        }

        // The sides of an approach's tile, across its climb, with no more of the approach beyond.
        private static IEnumerable<Vector2Int> OuterSides(Gallery gallery, Vector2Int tile, HashSet<Vector2Int> tiles)
        {
            foreach (Vector2Int side in new[] { gallery.Along, -gallery.Along })
                if (!tiles.Contains(tile + side)) yield return side;
        }

        // A stone balustrade on the `side` edge of a tile, standing on its floor at `low` and
        // climbing a level across it toward `up` (zero: level).
        private void AddBalustrade(BoxMeshBuilder stone, Vector2Int tile, Vector2Int side, float low, Vector2Int up)
        {
            float run = _layout.TileSize, rise = up == Vector2Int.zero ? 0f : RoomElevation.StepHeight;
            Vector3 toward = up == Vector2Int.zero ? new Vector3(side.y, 0f, -side.x) : new Vector3(up.x, 0f, up.y);
            Quaternion slope = Quaternion.LookRotation(toward) * Quaternion.Euler(-Mathf.Atan2(rise, run) * Mathf.Rad2Deg, 0f, 0f);
            Vector3 outward = new(side.x, 0f, side.y);
            Vector3 middle = _layout.TileToLocal(tile) + outward * (run * 0.5f - HalfWallThickness * 0.5f)
                           + Vector3.up * (low + rise * 0.5f + RailHeight * 0.5f);
            stone.AddBox(middle, new Vector3(HalfWallThickness, RailHeight, Mathf.Sqrt(run * run + rise * rise)), slope);
        }

        // A turning gallery's landing: both tiles solid up to its level, railed across the end past
        // them and along the side of the one off the wall; the flights meet it on the other sides.
        private void AddLanding(Gallery gallery, BoxMeshBuilder stairs, BoxMeshBuilder railings, GameObject railing, Transform parent)
        {
            if (!gallery.Turns) return;
            float tile = _layout.TileSize, top = RoomElevation.HeightOf(gallery.LandingLevel);
            var wall = new Vector3(gallery.Wall.x, 0f, gallery.Wall.y);
            var along = new Vector3(gallery.Along.x, 0f, gallery.Along.y);
            foreach (Vector2Int landing in gallery.Landings)
            {
                Vector3 middle = _layout.TileToLocal(landing);
                stairs.AddBox(middle + Vector3.up * (top * 0.5f), new Vector3(tile, top, tile));
                AddRailing(middle - along * (tile * 0.5f - RailInset) + Vector3.up * top, Quaternion.LookRotation(along), railings, railing, parent);
            }
            Vector3 open = _layout.TileToLocal(gallery.Landings[1]) - wall * (tile * 0.5f - RailInset) + Vector3.up * top;
            AddRailing(open, Quaternion.LookRotation(wall), railings, railing, parent);
        }

        // A slab climbing one level across a tile from its own floor toward `up` (a side, or a
        // diagonal for a corner, which is then that much longer and `widthShare` of its diagonal wide).
        private void AddRamp(RoomStructure structure, Vector2Int tile, Vector2Int up, float widthShare, BoxMeshBuilder boxes)
        {
            float run = _layout.TileSize * new Vector2(up.x, up.y).magnitude, rise = RoomElevation.StepHeight;
            float low = RoomElevation.HeightOf(structure.LevelOf(tile));
            Quaternion slope = Quaternion.LookRotation(new Vector3(up.x, 0f, up.y)) * Quaternion.Euler(-Mathf.Atan2(rise, run) * Mathf.Rad2Deg, 0f, 0f);
            Vector3 middle = _layout.TileToLocal(tile) + Vector3.up * (low + rise * 0.5f) - slope * Vector3.up * (StairThickness * 0.5f);
            boxes.AddBox(middle, new Vector3(run * widthShare, StairThickness, Mathf.Sqrt(run * run + rise * rise)), slope);
        }

        // A flight of steps climbing one level across its tile, foot to head.
        private void AddStairs(RoomStructure structure, StairFlight flight, BoxMeshBuilder boxes, Transform parent)
        {
            float tile = _layout.TileSize, rise = RoomElevation.StepHeight;
            float low = RoomElevation.HeightOf(structure.LevelOf(flight.Tile));
            var up = new Vector3(flight.Up.x, 0f, flight.Up.y);
            Quaternion facing = Quaternion.LookRotation(up);
            Vector3 foot = _layout.TileToLocal(flight.Tile) + Vector3.up * low;

            if (_settings.StairsPrefab != null)
            {
                GameObject placed = Object.Instantiate(_settings.StairsPrefab, parent.TransformPoint(foot), parent.rotation * facing, parent);
                placed.transform.localScale = Vector3.Scale(placed.transform.localScale, new Vector3(tile / KitTileMetres, rise, tile / KitTileMetres));
                return;
            }

            AddRamp(structure, flight.Tile, flight.Up, StairWidthShare, boxes);
        }

        // A platform's corner cut at 45°: the half of the tile toward the platform raised to it,
        // its face along the diagonal, which carries the guard of the ledges either side (the
        // stronger, where they differ).
        private void AddCutCorner(RoomStructure structure, ElevatedArea area, GroundCorner corner, BoxMeshBuilder ground,
                                  BoxMeshBuilder railings, BoxMeshBuilder halfWalls, GameObject railing, Transform parent)
        {
            float tile = _layout.TileSize;
            float low = RoomElevation.HeightOf(structure.LevelOf(corner.Tile));
            float high = RoomElevation.HeightOf(structure.LevelOf(corner.Tile + corner.Up));
            var (inner, a, b) = corner.RaisedHalf;
            ground.AddPrism(inner * tile, a * tile, b * tile, low, high);
            Vector2 middle = (a + b) * 0.5f, up = corner.Up;

            LedgeGuard guard = area.GuardAcross(corner);
            if (guard == LedgeGuard.None) return;
            Vector3 towardHigh = new Vector3(up.x, 0f, up.y).normalized;
            Vector3 foot = new Vector3(middle.x, 0f, middle.y) * tile + towardHigh * RailInset + Vector3.up * high;
            Quaternion facing = Quaternion.LookRotation(towardHigh);
            float length = tile * Mathf.Sqrt(2f);
            if (guard == LedgeGuard.Railing) AddRailing(foot, facing, railings, railing, parent, length);
            else AddHalfWall(foot - towardHigh * (RailInset - HalfWallThickness * 0.5f), facing, halfWalls, length);
        }

        // A railing or a half wall on the higher side of every ledge round the area its guards
        // cover, stairs left open, and cut corners (their guard runs across the diagonal). A
        // ledge two guarded areas share is built once, by the higher.
        private void AddGuards(RoomStructure structure, ElevatedArea area, BoxMeshBuilder railings, BoxMeshBuilder halfWalls, GameObject railing,
                               Transform parent)
        {
            var cut = new HashSet<Vector2Int>();
            foreach (GroundCorner corner in area.Corners)
                if (corner.Sheer) cut.Add(corner.Tile);

            foreach (Vector2Int inside in area.Tiles)
                foreach (Vector2Int side in GridNeighbours.Four)
                {
                    Vector2Int outside = inside + side;
                    if (cut.Contains(outside)) continue;
                    LedgeGuard guard = structure.GuardOn(inside, outside);
                    if (guard == LedgeGuard.None || area.GuardOn(inside, outside) != guard || structure.IsPartitioned(inside, outside)) continue;
                    if (LeadsOntoADeck(structure, inside, outside) || IsLiftDoor(structure, inside, outside)) continue;
                    ElevatedArea other = structure.AreaOf(outside);
                    if (other != null && other.GuardOn(outside, inside) == guard && structure.LevelOf(outside) > structure.LevelOf(inside)) continue;

                    Vector2Int high = structure.LevelOf(inside) > structure.LevelOf(outside) ? inside : outside;
                    Vector2Int low  = high == inside ? outside : inside;
                    Vector3 towardHigh = new(high.x - low.x, 0f, high.y - low.y);
                    Vector3 foot = (_layout.TileToLocal(inside) + _layout.TileToLocal(outside)) * 0.5f
                                 + towardHigh * RailInset + Vector3.up * RoomElevation.HeightOf(structure.LevelOf(high));
                    // Facing the higher floor, the guard's length (its x) runs along the edge.
                    Quaternion facing = Quaternion.LookRotation(towardHigh);
                    if (guard == LedgeGuard.HalfWall) foot -= towardHigh * (RailInset - HalfWallThickness * 0.5f);
                    if (structure.LedgeLadderOnto(high, low - high) == null)
                    {
                        AddGuard(guard, foot, facing, railings, halfWalls, railing, parent, 0f);
                        continue;
                    }

                    // A gap in its middle where a ladder climbs over it (LedgeLadder).
                    float piece = (_layout.TileSize - LadderGap) * 0.5f;
                    var along = new Vector3(-towardHigh.z, 0f, towardHigh.x);
                    foreach (float sign in new[] { -1f, 1f })
                        AddGuard(guard, foot + along * (sign * (LadderGap + piece) * 0.5f), facing, railings, halfWalls, railing, parent, piece);
                }
        }

        // Whether a lift is boarded across this edge at its top stop (its gate shuts it instead: LiftGeometryBuilder).
        private static bool IsLiftDoor(RoomStructure structure, Vector2Int a, Vector2Int b)
        {
            foreach (LiftShaft lift in structure.Lifts)
                if ((lift.Tile == a && lift.TopFloor == b) || (lift.Tile == b && lift.TopFloor == a)) return true;
            return false;
        }

        // A ledge's railing or half wall standing at `foot`, `length` metres long (a tile's when 0).
        private void AddGuard(LedgeGuard guard, Vector3 foot, Quaternion facing, BoxMeshBuilder railings, BoxMeshBuilder halfWalls,
                              GameObject railing, Transform parent, float length)
        {
            if (guard == LedgeGuard.Railing) AddRailing(foot, facing, railings, railing, parent, length);
            else AddHalfWall(foot, facing, halfWalls, length);
        }

        // A half wall `length` metres long (a tile's when 0), solid, centred on `middle` at its foot.
        private void AddHalfWall(Vector3 middle, Quaternion facing, BoxMeshBuilder boxes, float length = 0f) =>
            boxes.AddBox(middle + Vector3.up * (RoomElevation.GuardHeight * 0.5f),
                         new Vector3(length > 0f ? length : _layout.TileSize, RoomElevation.GuardHeight, HalfWallThickness), facing);

        // A deck tile's railing along one side (`inward`: from that side into the deck), with a gap
        // in its middle where a ladder climbs onto the deck from that side (LedgeLadder), and none
        // where a skybridge meets a gallery's deck from that side.
        private void AddDeckRailing(RoomStructure structure, Vector2Int deck, Vector3 foot, Vector3 inward, BoxMeshBuilder railings,
                                    GameObject railing, Transform parent)
        {
            Quaternion facing = Quaternion.LookRotation(inward);
            var from = new Vector2Int(-Mathf.RoundToInt(inward.x), -Mathf.RoundToInt(inward.z));
            if (structure.SkybridgeOnto(deck, from) != null) return;
            if (structure.LedgeLadderOnto(deck, from) == null)
            {
                AddRailing(foot, facing, railings, railing, parent);
                return;
            }

            float piece = (_layout.TileSize - LadderGap) * 0.5f;
            var along = new Vector3(-inward.z, 0f, inward.x);
            foreach (float side in new[] { -1f, 1f })
                AddRailing(foot + along * (side * (LadderGap + piece) * 0.5f), facing, railings, railing, parent, piece);
        }

        // Whether a gallery deck tile's wall side is a drop: the room's outer wall there doesn't
        // stand a railing's height over the deck, and no doorway opens onto the tile through it.
        private bool OpenOverWall(RoomStructure structure, Vector2Int deck, Vector2Int wall, float top)
        {
            if (structure.Contains(deck + wall) || structure.WallHeight >= top + RailHeight) return false;
            foreach (LevelDoorway doorway in _layout.Doorways)
                if (doorway.RoomTile == deck && doorway.Room.Structure == structure) return false;
            return true;
        }

        // A railing `length` metres long (a tile's when 0) standing at `foot`, facing `facing` (its length
        // runs across that): `railing` (a prefab) scaled to the run, or a plain bar when it is null.
        private void AddRailing(Vector3 foot, Quaternion facing, BoxMeshBuilder boxes, GameObject railing, Transform parent, float length = 0f)
        {
            float run = length > 0f ? length : _layout.TileSize;
            if (railing != null)
            {
                GameObject placed = Object.Instantiate(railing, parent.TransformPoint(foot), parent.rotation * facing, parent);
                placed.transform.localScale = Vector3.Scale(placed.transform.localScale, new Vector3(run / KitTileMetres, 1f, 1f));
                return;
            }
            boxes.AddBox(foot + Vector3.up * (RailHeight * 0.5f), new Vector3(run, RailHeight, RailThickness), facing);
        }

        // The edge an overpass's flight climbs over onto its deck: left open.
        private static bool LeadsOntoADeck(RoomStructure structure, Vector2Int a, Vector2Int b)
        {
            foreach (Overpass overpass in structure.Overpasses)
                foreach (StairFlight flight in overpass.Stairs)
                    if ((flight.Tile == a && flight.Head == b) || (flight.Tile == b && flight.Head == a)) return true;
            return false;
        }
    }
}
