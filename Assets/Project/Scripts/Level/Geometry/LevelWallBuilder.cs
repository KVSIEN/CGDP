using UnityEngine;

namespace CGD.Level
{
    // All the level's walls as boxes, one per LevelWallPlan segment (tile-edge runs, room
    // outlines, chamfered corridor bends), standing just outside the floor. Doorways into
    // rooms taller than the corridor get a lintel to close the gap above. A window between rooms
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
            Footing   = -RoomElevation.HeightOf(layout.HasSeveralDecks ? LowestFloor(layout) : settings.LowestLevel);
        }

        private float Tile      => _layout.TileSize;
        private float Thickness => _settings.WallThickness;
        // How far below the doorways' floor the walls reach: down to the lowest floor a room may
        // be sunk to, so a sunken floor that meets the wall shows no gap under it. On a level of
        // several decks, only as deep as this deck's own floor goes, so its walls stay out of the
        // rooms of the deck below.
        private float Footing { get; }

        private static int LowestFloor(LevelLayout layout)
        {
            int lowest = 0;
            foreach (LevelRoom room in layout.Rooms.Values)
                if (room.Structure != null && room.Structure.HasElevation)
                    foreach (Vector2Int tile in room.Footprint.Tiles)
                        lowest = Mathf.Min(lowest, room.Structure.LevelOf(tile));
            return lowest;
        }

        public void Build(LevelWallPlan plan)
        {
            foreach (LevelWallPlan.Segment segment in plan.Segments)
                AddSegment(segment);
            AddLintels();
            foreach (RoomWindow window in _layout.Windows) AddWindow(window);
        }

        // The slot's tile is solid from the footing to the sill and from the head up to the taller
        // room's ceiling; between the two, a wall down each side closes the slot off from the
        // solid ground beside it. Its faces stand on the rooms' wall lines, where their walls would.
        private void AddWindow(RoomWindow window)
        {
            float floor = Mathf.Max(_layout.FloorHeight(window.A.Deck, window.TileA), _layout.FloorHeight(window.B.Deck, window.TileB));
            float sill = floor + WallGaps.WindowSill, head = floor + WallGaps.WindowHead;
            float top = Mathf.Max(window.A.WallHeight, window.B.WallHeight);
            Vector3 centre = _layout.TileToLocal(window.Slot);

            AddBlock(centre, -Footing, sill, new Vector2(Tile, Tile));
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
            Vector3 position = (a + b) * 0.5f + outward * (Thickness * 0.5f) + Vector3.up * ((segment.Height - Footing) * 0.5f);
            float overlap = segment.SquareEnds ? Thickness * 2f : Thickness;
            _walls.AddBox(position, new Vector3(Thickness, segment.Height + Footing, length + overlap), Quaternion.LookRotation(dir));
        }

        // Room walls stand taller than the corridor's; above each doorway the wall carries on.
        private void AddLintels()
        {
            float corridorHeight = _settings.WallHeight;
            foreach (LevelDoorway doorway in _layout.Doorways)
            {
                float extra = doorway.Room.WallHeight - corridorHeight;
                if (extra <= 0.01f) continue;

                // Across the opening (a slanted one too), standing outside it as the wall does.
                Vector3 outward = LevelLayout.DoorwayOutward(doorway);
                Vector3 position = _layout.DoorwayMiddle(doorway) + outward * (Thickness * 0.5f)
                                 + Vector3.up * (corridorHeight + extra * 0.5f);
                _walls.AddBox(position, new Vector3(Tile * doorway.Width, extra, Thickness), Quaternion.LookRotation(outward));
            }
        }
    }
}
