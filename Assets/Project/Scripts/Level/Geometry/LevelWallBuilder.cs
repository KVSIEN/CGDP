using System.Collections.Generic;
using CGD.Algorithms;
using UnityEngine;

namespace CGD.Level
{
    // All the level's walls as boxes, one per LevelWallPlan segment (tile-edge runs, room
    // outlines, chamfered corridor bends), standing just outside the floor. A doorway whose room's
    // ceiling and corridor's ceiling stand at different heights gets a lintel closing the gap
    // between them, and so does each step of a corridor climbing to a raised doorway, where its
    // ceiling steps up with its floor (CorridorSteps). A window between rooms
    // fills its solid tile but for the slot at eye height (WallGaps) and its two sides.
    public class LevelWallBuilder
    {
        private readonly LevelBuildSettings _settings;
        private readonly LevelLayout _layout;
        private readonly BoxMeshBuilder _walls;

        public LevelWallBuilder(LevelBuildSettings settings, LevelLayout layout, BoxMeshBuilder walls)
        {
            _settings = settings;
            _layout   = layout;
            _walls    = walls;
        }

        private float Tile      => _layout.TileSize;
        private float Thickness => _settings.WallThickness;

        private readonly Dictionary<LevelRoom, float> _footings = new();

        // How far below the doorways' floor a room's walls reach: down to its own lowest floor, so
        // a sunken floor that meets the wall shows no gap under it, and no deeper, so they stay out
        // of whatever is under the room (the deck below). A corridor's walls (no room) stand on its floor.
        private float FootingOf(LevelRoom room)
        {
            if (room?.Structure == null || !room.Structure.HasElevation) return 0f;
            if (_footings.TryGetValue(room, out float footing)) return footing;

            int lowest = 0;
            foreach (Vector2Int tile in room.Footprint.Tiles) lowest = Mathf.Min(lowest, room.Structure.LevelOf(tile));
            return _footings[room] = -RoomElevation.HeightOf(lowest);
        }

        public void Build(LevelWallPlan plan)
        {
            foreach (LevelWallPlan.Segment segment in plan.Segments)
                AddSegment(segment);
            AddLintels();
            AddSills();
            AddCeilingSteps();
            foreach (RoomWindow window in _layout.Windows) AddWindow(window);
        }

        // The slot's tile is solid from the footing to the sill and from the head up to the taller
        // room's ceiling; between the two, a wall down each side closes the slot off from the
        // solid ground beside it. Its faces stand on the rooms' wall lines, where their walls would.
        private void AddWindow(RoomWindow window)
        {
            float floor = _layout.WindowFloor(window);
            float sill = floor + WallGaps.WindowSill, head = floor + WallGaps.WindowHead;
            float top = Mathf.Max(window.A.WallHeight, window.B.WallHeight);
            Vector3 centre = _layout.TileToLocal(window.Slot);

            AddBlock(centre, -Mathf.Max(FootingOf(window.A), FootingOf(window.B)), sill, new Vector2(Tile, Tile));
            AddBlock(centre, head, top, new Vector2(Tile, Tile));

            // The two sides, inside the tile along its edges, across from one room to the other.
            var side = new Vector3(window.Across.y, 0f, window.Across.x);
            Vector2 sideSize = window.Across.x != 0 ? new Vector2(Tile, Thickness) : new Vector2(Thickness, Tile);
            foreach (int sign in new[] { -1, 1 })
                AddBlock(centre + side * (sign * (Tile - Thickness) * 0.5f), sill, head, sideSize);
        }

        // A box over `size` (x, z) of floor round `centre`, from `bottom` to `top` metres.
        private void AddBlock(Vector3 centre, float bottom, float top, Vector2 size)
        {
            if (top - bottom <= 0.01f) return;
            _walls.AddBox(new Vector3(centre.x, (bottom + top) * 0.5f, centre.z), new Vector3(size.x, top - bottom, size.y));
        }

        // The floor is on the segment's left; the wall sits just outside the line.
        private void AddSegment(LevelWallPlan.Segment segment)
        {
            Vector3 a = new Vector3(segment.From.x, 0f, segment.From.y) * Tile;
            Vector3 b = new Vector3(segment.To.x, 0f, segment.To.y) * Tile;
            Vector3 along = b - a;
            float length = along.magnitude;
            if (length < 0.001f) return;

            Vector3 dir = along / length;
            Vector3 outward = new(dir.z, 0f, -dir.x);
            float footing = FootingOf(segment.Room);
            Vector3 position = (a + b) * 0.5f + outward * (Thickness * 0.5f) + Vector3.up * ((segment.Height - footing) * 0.5f);
            float overlap = segment.SquareEnds ? Thickness * 2f : Thickness;
            // Only its own room sees a room's wall (a corridor's side is the corridor's wall), so
            // it is part of that room's shell; corridor walls, lintels, sills and windows are shared.
            using (_walls.OwnedBy(segment.Room))
                _walls.AddBox(position, new Vector3(Thickness, segment.Height + footing, length + overlap), Quaternion.LookRotation(dir));
        }

        // Under each doorway a deck up a hall's wall (LevelDoorway.OpensOnDeckAbove): the hall's wall
        // from its footing up to the doorway's floor, where the wall plan leaves the edge open.
        private void AddSills()
        {
            foreach (LevelDoorway doorway in _layout.Doorways)
            {
                if (!doorway.OpensOnDeckAbove) continue;
                float footing = FootingOf(doorway.Room), top = RoomElevation.HeightOf(doorway.Level);
                Vector3 outward = LevelLayout.DoorwayOutward(doorway);
                Vector3 middle = _layout.DoorwayMiddle(doorway);
                Vector3 position = new Vector3(middle.x, (top - footing) * 0.5f, middle.z) + outward * (Thickness * 0.5f);
                _walls.AddBox(position, new Vector3(Tile * doorway.Width + Thickness * 2f, top + footing, Thickness), Quaternion.LookRotation(outward));
            }
        }

        // Above each doorway, from the lower of the room's ceiling and the corridor's to the higher
        // (both counted from the doorway's floor): the room's wall carrying on over a corridor
        // lower than the room, or the corridor's over a raised doorway in a room lower than it.
        private void AddLintels()
        {
            foreach (LevelDoorway doorway in _layout.Doorways)
            {
                // An area's threshold is as high as the taller of its rooms: over the lower one only.
                float corridorHeight = _layout.TryGetThreshold(doorway.OutsideTile, out LevelThreshold threshold) ? threshold.Height : _settings.WallHeight;
                float room = doorway.Room.WallHeight - RoomElevation.HeightOf(doorway.Level);
                float bottom = Mathf.Min(room, corridorHeight), top = Mathf.Max(room, corridorHeight);
                if (top - bottom <= 0.01f) continue;

                // Across the opening (a slanted one too), standing outside it as the wall does.
                Vector3 outward = LevelLayout.DoorwayOutward(doorway);
                Vector3 position = _layout.DoorwayMiddle(doorway) + outward * (Thickness * 0.5f)
                                 + Vector3.up * ((bottom + top) * 0.5f);
                _walls.AddBox(position, new Vector3(Tile * doorway.Width, top - bottom, Thickness), Quaternion.LookRotation(outward));
            }
        }

        // Where a climbing corridor's ceiling steps up from one tile to the next: a wall across the
        // corridor on their shared edge, from the lower ceiling to the higher.
        private void AddCeilingSteps()
        {
            float corridorHeight = _settings.WallHeight;
            foreach (Vector2Int tile in _layout.WalkableTiles)
            {
                if (!_layout.IsCorridor(tile)) continue;
                float low = _layout.CorridorRise(tile);
                foreach (Vector2Int side in GridNeighbours.Four)
                {
                    Vector2Int next = tile + side;
                    if (!_layout.IsCorridor(next)) continue;
                    float high = _layout.CorridorRise(next);
                    if (high - low <= 0.01f) continue;

                    Vector3 edge = (_layout.TileToLocal(tile) + _layout.TileToLocal(next)) * 0.5f;
                    float bottom = low + corridorHeight, top = high + corridorHeight;
                    Vector2 size = side.x != 0 ? new Vector2(Thickness, Tile + Thickness) : new Vector2(Tile + Thickness, Thickness);
                    AddBlock(edge, bottom, top, size);
                }
            }
        }
    }
}
