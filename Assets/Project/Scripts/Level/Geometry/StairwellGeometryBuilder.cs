using UnityEngine;

namespace CGD.Level
{
    // A stairwell's flights and the walls closing its shaft between the decks, built with the
    // deck at its foot (from that deck's view of the layout, LevelLayout.ViewOf). Each shaft tile
    // carries the flight LevelStairwell gives it, the deck height shared out over its ClimbTiles; a
    // switchback's landing is a slab across its far end at half the climb, and a wall between its
    // two lanes stands from the lower floor to the upper deck's ceiling, so nobody steps off the
    // upper flight onto the lower one. Under a switchback's upper flight and its half of the landing
    // is a nook on the lower deck's floor, entered through a gap in that wall beside the foot of
    // the lower flight (where the stairwell cache stands, HallwayPlanner); the wall carries on
    // under the landing, so the nook stays apart from the space under the lower flight. An open
    // well has no wall between its lanes: its flights and landing stand on solid blocks (nothing to
    // crawl under), the well between them is floored at the lower deck, and a rail a guard's height
    // runs along each flight's well side (but the lower flight's first tile, so the well is walked
    // into from its foot) and across the landing's edge over the well: low enough to hop, so the
    // well is a way down. The walls round the shaft stand from the corridor's wall height up to the
    // upper deck's floor, so the climb never looks into the space between the decks. Neither deck
    // builds floor over the shaft, nor the lower one a ceiling.
    public sealed class StairwellGeometryBuilder
    {
        private const float LandingThickness = 0.2f;
        // The gap from the lower flight's foot into the nook under the upper flight.
        private const float NookDoorHeight = 2.4f;
        // A well rail: as tall as a ledge's guard, this thick, set this far in from its tile's edge.
        private const float RailHeight = RoomElevation.GuardHeight;
        private const float RailThickness = 0.06f;
        private const float RailInset = 0.05f;

        private readonly LevelBuildSettings _settings;
        private readonly LevelLayout _layout;

        public StairwellGeometryBuilder(LevelBuildSettings settings, LevelLayout layout)
        {
            _settings = settings;
            _layout   = layout;
        }

        public void Build(LevelStairwell stairwell, BoxMeshBuilder stairs, BoxMeshBuilder walls, Transform parent)
        {
            RectInt shaft = stairwell.Shaft;
            float rise = _layout.DeckHeight / stairwell.ClimbTiles;
            float low = _layout.DeckBase(stairwell.LowerDeck);

            foreach (Vector2Int tile in shaft.allPositionsWithin)
                if (stairwell.TryGetFlight(tile, out Vector2Int up, out int step))
                    FlightGeometry.Add(_layout, _settings, tile, up, low + step * rise, rise, stairs, parent);
            if (stairwell.OpenWell)
                BuildOpenWell(stairwell, low, rise, stairs, walls);
            else if (stairwell.Switchback)
            {
                float landing = low + stairwell.LaneLength * rise, top = low + _layout.DeckHeight + _settings.WallHeight;
                AddLanding(stairwell.Landing, landing, stairs);
                AddNookFloor(stairwell, low, stairs);
                AddDivider(stairwell, 0, 1, low + NookDoorHeight, top, walls);
                AddDivider(stairwell, 1, stairwell.LaneLength, low, top, walls);
                AddDivider(stairwell, stairwell.LaneLength, stairwell.LaneLength + 1, low, landing - LandingThickness, walls);
            }
            AddShaftWalls(shaft, low + _settings.WallHeight, low + _layout.DeckHeight, walls);
        }

        // Solid blocks under the flights and the landing, the well's floor, and its rails.
        private void BuildOpenWell(LevelStairwell stairwell, float low, float rise, BoxMeshBuilder stairs, BoxMeshBuilder walls)
        {
            float tile = _layout.TileSize, landing = low + stairwell.LaneLength * rise;
            Vector3 towardWell = new(stairwell.TowardSecondLane.x, 0f, stairwell.TowardSecondLane.y);
            foreach (Vector2Int t in stairwell.Shaft.allPositionsWithin)
            {
                Vector3 centre = _layout.TileToLocal(t);
                if (stairwell.DepthOf(t) >= stairwell.LaneLength) continue;
                if (stairwell.InWell(t))
                {
                    AddBlock(centre, low - _settings.FloorThickness, low, tile, stairs);
                    continue;
                }
                if (!stairwell.TryGetFlight(t, out Vector2Int up, out int step)) continue;
                AddBlock(centre, low, low + step * rise, tile, stairs);
                // The first lane's rail is on its well side, the second's on its own (the well is the other way).
                bool firstLane = stairwell.InFirstLane(t);
                if (firstLane && step == 0) continue;
                AddFlightRail(centre, up, low + step * rise, rise, firstLane ? towardWell : -towardWell, walls);
            }

            RectInt edge = stairwell.Landing;
            AddBlock(new Vector3(edge.center.x * tile, 0f, edge.center.y * tile), low, landing, 0f, stairs, edge.width * tile, edge.height * tile);
            foreach (Vector2Int t in edge.allPositionsWithin)
                if (stairwell.InWell(t))
                {
                    var inward = new Vector3(stairwell.Inward.x, 0f, stairwell.Inward.y);
                    Vector3 foot = _layout.TileToLocal(t) - inward * (tile * 0.5f - RailInset) + Vector3.up * landing;
                    walls.AddBox(foot + Vector3.up * (RailHeight * 0.5f), new Vector3(tile, RailHeight, RailThickness), Quaternion.LookRotation(inward));
                }
        }

        // A box from `bottom` to `top` metres over a tile (`size` across) or an area (`width` by `depth`).
        private static void AddBlock(Vector3 centre, float bottom, float top, float size, BoxMeshBuilder boxes, float width = 0f, float depth = 0f)
        {
            if (top - bottom <= 0.01f) return;
            var extent = new Vector3(width > 0f ? width : size, top - bottom, depth > 0f ? depth : size);
            boxes.AddBox(new Vector3(centre.x, (bottom + top) * 0.5f, centre.z), extent);
        }

        // A rail along a flight's side (`side`, a unit step across), following its slope a guard's height above it.
        private void AddFlightRail(Vector3 centre, Vector2Int up, float foot, float rise, Vector3 side, BoxMeshBuilder boxes)
        {
            float run = _layout.TileSize;
            var forward = new Vector3(up.x, 0f, up.y);
            Quaternion slope = Quaternion.LookRotation(forward) * Quaternion.Euler(-Mathf.Atan2(rise, run) * Mathf.Rad2Deg, 0f, 0f);
            Vector3 middle = centre + side * (run * 0.5f - RailInset) + Vector3.up * (foot + rise * 0.5f + RailHeight * 0.5f);
            boxes.AddBox(middle, new Vector3(RailThickness, RailHeight, Mathf.Sqrt(run * run + rise * rise)), slope);
        }

        // A slab across the landing's tiles, its top at `top` metres.
        private void AddLanding(RectInt landing, float top, BoxMeshBuilder stairs)
        {
            float tile = _layout.TileSize;
            var centre = new Vector3(landing.center.x * tile, top - LandingThickness * 0.5f, landing.center.y * tile);
            stairs.AddBox(centre, new Vector3(landing.width * tile, LandingThickness, landing.height * tile));
        }

        // The floor of the nook under the upper flight and its half of the landing, at the lower deck's floor.
        private void AddNookFloor(LevelStairwell stairwell, float floor, BoxMeshBuilder stairs)
        {
            float tile = _layout.TileSize, thick = _settings.FloorThickness;
            foreach (Vector2Int t in stairwell.Shaft.allPositionsWithin)
                if (!stairwell.InFirstLane(t))
                    stairs.AddBox(_layout.TileToLocal(t) + Vector3.up * (floor - thick * 0.5f), new Vector3(tile, thick, tile));
        }

        // The wall between a switchback's lanes over the tiles `fromDepth` to `toDepth` (exclusive) in
        // from its near end, from `bottom` to `top` metres.
        private void AddDivider(LevelStairwell stairwell, int fromDepth, int toDepth, float bottom, float top, BoxMeshBuilder walls)
        {
            if (top - bottom <= 0.01f || toDepth <= fromDepth) return;

            RectInt shaft = stairwell.Shaft;
            Vector2Int inward = stairwell.Inward;
            float tile = _layout.TileSize, thick = _settings.WallThickness, height = top - bottom, middle = (bottom + top) * 0.5f;
            if (inward.x != 0)
            {
                float from = (inward.x > 0 ? shaft.xMin + fromDepth : shaft.xMax - toDepth) * tile;
                float to   = (inward.x > 0 ? shaft.xMin + toDepth : shaft.xMax - fromDepth) * tile;
                float z = (shaft.yMin + shaft.height / 2) * tile;
                walls.AddBox(new Vector3((from + to) * 0.5f, middle, z), new Vector3(to - from, height, thick));
            }
            else
            {
                float from = (inward.y > 0 ? shaft.yMin + fromDepth : shaft.yMax - toDepth) * tile;
                float to   = (inward.y > 0 ? shaft.yMin + toDepth : shaft.yMax - fromDepth) * tile;
                float x = (shaft.xMin + shaft.width / 2) * tile;
                walls.AddBox(new Vector3(x, middle, (from + to) * 0.5f), new Vector3(thick, height, to - from));
            }
        }

        // A wall just outside each side of the shaft, from `bottom` to `top` metres, its ends
        // overlapping at the corners.
        private void AddShaftWalls(RectInt shaft, float bottom, float top, BoxMeshBuilder walls)
        {
            if (top - bottom <= 0.01f) return;

            float tile = _layout.TileSize, thick = _settings.WallThickness, height = top - bottom, middle = (bottom + top) * 0.5f;
            float xMin = shaft.xMin * tile, xMax = shaft.xMax * tile, yMin = shaft.yMin * tile, yMax = shaft.yMax * tile;
            float midX = (xMin + xMax) * 0.5f, midY = (yMin + yMax) * 0.5f;
            var acrossX = new Vector3(xMax - xMin + thick * 2f, height, thick);
            var acrossY = new Vector3(thick, height, yMax - yMin + thick * 2f);

            walls.AddBox(new Vector3(midX, middle, yMin - thick * 0.5f), acrossX);
            walls.AddBox(new Vector3(midX, middle, yMax + thick * 0.5f), acrossX);
            walls.AddBox(new Vector3(xMin - thick * 0.5f, middle, midY), acrossY);
            walls.AddBox(new Vector3(xMax + thick * 0.5f, middle, midY), acrossY);
        }
    }
}
