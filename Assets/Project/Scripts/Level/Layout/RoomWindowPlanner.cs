using System.Collections.Generic;
using CGD.Algorithms;
using CGD.Core;
using UnityEngine;

namespace CGD.Level
{
    // Picks the windows between rooms (RoomWindow): a glimpse into the next room before going in
    // (The Last of Us). Wherever two rooms stand a single solid tile apart — the rooms a direct
    // door joins, and neighbours packed that close — each pair may get one, through a tile with
    // solid ground either side of it (so it never opens beside a doorway or a corridor), between
    // two floor tiles at the doorways' level that nothing stands on, under ceilings with room for
    // its lintel, through a straight stretch of both rooms' walls. Hand-built landmarks get none.
    // The floor in front of each side is reserved (RoomTileTags.Access), so no prop blocks the view.
    public static class RoomWindowPlanner
    {
        private const RoomTileTags Blocked = RoomTileTags.Structure | RoomTileTags.Stairs | RoomTileTags.Landing | RoomTileTags.NearDoor
                                           | RoomTileTags.Prop | RoomTileTags.Overpass;

        // `chance`: of a window for each pair of rooms that could have one.
        public static List<RoomWindow> Plan(LevelLayout layout, float chance, RandomStream random)
        {
            var windows = new List<RoomWindow>();
            if (chance <= 0f) return windows;

            // Candidates by pair, in a fixed order so the same layout always draws the same.
            var byPair = new SortedDictionary<(int, int), List<RoomWindow>>();
            var rooms = new List<LevelRoom>(layout.Rooms.Values);
            rooms.Sort((x, y) => x.Node.Id.CompareTo(y.Node.Id));
            foreach (LevelRoom room in rooms)
            {
                if (!Opens(room)) continue;
                foreach (Vector2Int tile in room.Footprint.Tiles)
                foreach (Vector2Int across in GridNeighbours.Four)
                {
                    if (!TryWindow(layout, room, tile, across, out RoomWindow window)) continue;
                    var key = (window.A.Node.Id, window.B.Node.Id);
                    if (!byPair.TryGetValue(key, out List<RoomWindow> list)) byPair[key] = list = new List<RoomWindow>();
                    list.Add(window);
                }
            }

            foreach (List<RoomWindow> candidates in byPair.Values)
            {
                if (!random.Chance(chance)) continue;
                RoomWindow window = random.Pick(candidates);
                window.A.Structure.Tag(window.TileA, RoomTileTags.Access);
                window.B.Structure.Tag(window.TileB, RoomTileTags.Access);
                windows.Add(window);
            }
            return windows;
        }

        // A window from `tile` of `room` across the solid tile beside it into another room; each
        // pair is found from its lower-numbered room only.
        private static bool TryWindow(LevelLayout layout, LevelRoom room, Vector2Int tile, Vector2Int across, out RoomWindow window)
        {
            window = default;
            Vector2Int slot = tile + across, beyond = slot + across;
            // Only between rooms on one deck.
            int deck = room.Deck;
            LevelRoom other = layout.RoomAt(deck, beyond);
            if (other == null || other == room || other.Node.Id < room.Node.Id || !Opens(other)) return false;
            if (layout.IsWalkable(deck, slot) || layout.RoomAt(deck, slot) != null) return false;

            Vector2Int side = new(across.y, across.x);
            if (layout.IsWalkable(deck, slot + side) || layout.IsWalkable(deck, slot - side)) return false;
            if (!OpenFloor(room, tile) || !OpenFloor(other, beyond)) return false;
            if (!StraightWall(room, tile, slot) || !StraightWall(other, beyond, slot)) return false;

            window = new RoomWindow(room, other, slot, across);
            return true;
        }

        private static bool Opens(LevelRoom room) =>
            room.Structure != null && room.Landmark == null && WallGaps.Fits(WallGap.Window, 0f, room.WallHeight);

        // A room walled along its tile edges has a straight wall there; one with an outline (curved
        // or chamfered walls) only where one of its segments runs along the whole edge.
        private static bool StraightWall(LevelRoom room, Vector2Int floor, Vector2Int slot)
        {
            if (room.Outline == null) return true;
            var edge = LevelWallPlan.WindowEdge(floor, slot);
            foreach ((Vector2 from, Vector2 to) in room.Outline.Segments)
                if (LevelWallPlan.Covers(from, to, edge)) return true;
            return false;
        }

        private static bool OpenFloor(LevelRoom room, Vector2Int tile) =>
            room.Structure.Contains(tile) && !room.Structure.Has(tile, Blocked) && room.Structure.LevelOf(tile) == 0;
    }
}
