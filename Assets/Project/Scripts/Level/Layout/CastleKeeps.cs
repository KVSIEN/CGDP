using System.Collections.Generic;
using CGD.Algorithms;
using CGD.Map;
using UnityEngine;

namespace CGD.Level
{
    // Stands each room over an outdoor room of a world that builds keeps (WorldForm › Keeps Under
    // Rooms) on a keep (LevelKeep): the outdoor room's tiles under it are cut out of its floor, so
    // the room above rests on stone rather than hanging over the ground. Runs once the rooms are
    // where they stay and before any corridor is routed (LevelLayoutBuilder).
    // A keep is a hole in the outdoor room's floor, never at its edge, so the room's walls (cut at
    // the corners, or curved, RoomOutline) run as they would without it, and the hole is walled on
    // its tile edges by the keep's stone. A tile also stays the outdoor room's floor where cutting it
    // would get in another's way: near another room of its deck (an area's threshold runs along that
    // edge) or a direct link's doorway. A room whose floor would come apart, or keep too little of
    // itself, gets no keep.
    internal static class CastleKeeps
    {
        // Share of its floor an outdoor room keeps at least once its keeps are cut out.
        private const float LeastFloorLeft = 0.5f;
        // Tiles (any way) a keep stays from another room of its deck.
        private const int RoomClearance = 2;

        public static void Plan(LevelLayout layout, Dictionary<MapConnection, DirectLink> directLinks, int curveSmoothing)
        {
            var rooms = new List<LevelRoom>(layout.Rooms.Values);
            rooms.Sort((a, b) => a.Node.Id.CompareTo(b.Node.Id));
            foreach (LevelRoom lower in rooms)
            {
                if (!BuildsKeeps(lower)) continue;
                int original = lower.Footprint.Count;
                HashSet<Vector2Int> kept = KeptFloor(layout, lower, directLinks, curveSmoothing);
                foreach (LevelRoom upper in rooms)
                {
                    if (upper.Deck != lower.Deck + 1) continue;
                    var tiles = new List<Vector2Int>();
                    foreach (Vector2Int tile in upper.Footprint.Tiles)
                        if (lower.Footprint.Contains(tile) && !kept.Contains(tile)) tiles.Add(tile);
                    if (tiles.Count == 0) continue;

                    if (!lower.Footprint.StaysWholeWithout(tiles) || lower.Footprint.Count - tiles.Count < original * LeastFloorLeft)
                    {
                        layout.Warnings.Add($"{CorridorPlan.Describe(upper)} hangs over {CorridorPlan.Describe(lower)}: no room there for a keep under it.");
                        continue;
                    }
                    layout.AddToKeep(new LevelKeep(lower, upper), tiles);
                }
            }
        }

        public static bool BuildsKeeps(LevelRoom room) => room.Outdoors && room.Form.KeepsUnderRooms;

        // A stairwell joining a room on a keep to the rest of the level is the keep's stair tower,
        // and the corridors of its link on either deck the keep's wall-walks: built in the stone of
        // the keep's world, not as a ship's corridor (WallKitChoice, Battlements). Once the corridors are built.
        public static void MarkTowers(LevelLayout layout)
        {
            if (layout.Keeps.Count == 0) return;
            foreach (LevelStairwell stairwell in layout.Stairwells)
                foreach (MapConnection connection in stairwell.Connections)
                {
                    LevelKeep keep = layout.Keeps.Find(k => k.Upper.Node.Id == connection.A || k.Upper.Node.Id == connection.B);
                    if (keep == null) continue;
                    var shaft = new List<Vector2Int>();
                    foreach (Vector2Int tile in stairwell.Shaft.allPositionsWithin) shaft.Add(tile);
                    layout.AddToCastle(keep, stairwell.LowerDeck, shaft);
                    layout.AddToCastle(keep, stairwell.UpperDeck, shaft);
                    foreach (LevelCorridor corridor in layout.CorridorsOf(connection)) layout.AddToCastle(keep, corridor.Deck, corridor.Tiles);
                    break;
                }
        }

        // Tags the outdoor room's floor along its keeps' faces KeepFoot, once its structure is planned.
        public static void MarkFeet(LevelRoom room, LevelLayout layout)
        {
            if (!BuildsKeeps(room) || room.Structure == null) return;
            foreach (Vector2Int tile in room.Footprint.Tiles)
                foreach (Vector2Int side in GridNeighbours.Four)
                    if (layout.KeepAt(room.Deck, tile + side)?.Lower == room)
                    {
                        room.Structure.Tag(tile, RoomTileTags.KeepFoot);
                        break;
                    }
        }

        // The tiles a room's outline cuts into (corners cut at 45°, a curve's steps), whatever its
        // doorways: none for a room walled on its tile edges.
        public static HashSet<Vector2Int> OutlineCuts(LevelRoom room, int curveSmoothing)
        {
            if (!room.Footprint.CurvedWalls && room.Chamfer <= 0) return new HashSet<Vector2Int>();
            int smoothing = RoomOutline.SmoothingFor(room.Footprint.Bounds, curveSmoothing);
            return RoomOutline.Plan(room.Footprint, (_, _) => false, room.Chamfer, smoothing).CutTiles;
        }

        // The room's tiles no keep may take: its edge and the floor its outline cuts into, and any
        // near another room of its deck or at a direct link's doorway.
        private static HashSet<Vector2Int> KeptFloor(LevelLayout layout, LevelRoom room, Dictionary<MapConnection, DirectLink> directLinks,
                                                     int curveSmoothing)
        {
            var kept = new HashSet<Vector2Int>();
            foreach (Vector2Int tile in OutlineCuts(room, curveSmoothing)) KeepRound(kept, tile);
            foreach (Vector2Int tile in room.Footprint.Tiles)
                if (!room.Footprint.IsInterior(tile, 1) || NearOtherRoom(layout, room, tile)) kept.Add(tile);
            foreach (var (connection, link) in directLinks)
            {
                if (connection.A == room.Node.Id) KeepRound(kept, link.InsideA);
                if (connection.B == room.Node.Id) KeepRound(kept, link.InsideB);
            }
            return kept;
        }

        private static bool NearOtherRoom(LevelLayout layout, LevelRoom room, Vector2Int tile)
        {
            for (int dx = -RoomClearance; dx <= RoomClearance; dx++)
                for (int dy = -RoomClearance; dy <= RoomClearance; dy++)
                {
                    LevelRoom there = layout.RoomAt(room.Deck, tile + new Vector2Int(dx, dy));
                    if (there != null && there != room) return true;
                }
            return false;
        }

        private static void KeepRound(HashSet<Vector2Int> kept, Vector2Int tile)
        {
            kept.Add(tile);
            foreach (Vector2Int step in GridNeighbours.Eight) kept.Add(tile + step);
        }
    }
}
