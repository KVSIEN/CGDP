using System.Collections.Generic;
using UnityEngine;
using CGD.Algorithms;
using CGD.Core;

namespace CGD.Level
{
    // Where hatch ladders go (LevelLadder): by chance, one between each pair of rooms a stairwell
    // joins that stand one over the other, so a climb is a second, quicker way between them, and
    // never a way round a locked door (the rooms are already linked). Not beside a stair core: its
    // stairs already stand in both rooms. The hatch takes a tile both
    // rooms share, flat and clear in each, and the tile past the ladder's edge in the upper room,
    // where the climber steps off; all three are tagged as a way between floors (Stairs) and kept
    // clear (Access), so no prop or spawn stands on them. Run once every room's structure is planned.
    internal static class LadderPlanner
    {
        // Lower room: the ladder's own floor.
        private const RoomTileTags LowerKept = RoomTileTags.Structure | RoomTileTags.Prop | RoomTileTags.Stairs | RoomTileTags.Landing
                                             | RoomTileTags.Overpass | RoomTileTags.NearDoor | RoomTileTags.Access;
        // Upper room: the hole and the step off it, off every route through the room as well.
        private const RoomTileTags UpperKept = LowerKept | RoomTileTags.Walkway | RoomTileTags.Centre | RoomTileTags.FlankLane;
        private const RoomTileTags Reserved = RoomTileTags.Stairs | RoomTileTags.Access;

        public static void Plan(LevelLayout layout, float chance, Seed seed)
        {
            if (chance <= 0f || layout.Stairwells.Count == 0) return;

            var candidates = new List<(Vector2Int tile, Vector2Int back)>();
            int index = 0;
            foreach (LevelStairwell stairwell in layout.Stairwells)
            {
                RandomStream random = seed.Derive(index++).Stream();
                bool wanted = random.Chance(chance);
                if (!wanted || stairwell.InsideRooms || !TryRooms(layout, stairwell, out LevelRoom lower, out LevelRoom upper)) continue;

                candidates.Clear();
                foreach (Vector2Int tile in upper.Footprint.Tiles)
                {
                    if (!lower.Footprint.Contains(tile) || !IsClear(lower, tile, LowerKept) || !IsClear(upper, tile, UpperKept)) continue;
                    foreach (Vector2Int back in GridNeighbours.Four)
                        if (upper.Footprint.Contains(tile + back) && IsClear(upper, tile + back, UpperKept)) candidates.Add((tile, back));
                }
                if (candidates.Count == 0) continue;

                (Vector2Int hatch, Vector2Int edge) = candidates[random.Range(0, candidates.Count)];
                var ladder = new LevelLadder(stairwell.Connection, lower.Deck, hatch, edge);
                layout.AddLadder(ladder);
                lower.Structure.Tag(hatch, Reserved);
                upper.Structure.Tag(hatch, Reserved);
                upper.Structure.Tag(ladder.Exit, Reserved);
            }
        }

        private static bool TryRooms(LevelLayout layout, LevelStairwell stairwell, out LevelRoom lower, out LevelRoom upper)
        {
            lower = upper = null;
            if (!layout.Rooms.TryGetValue(stairwell.Connection.A, out LevelRoom a) || !layout.Rooms.TryGetValue(stairwell.Connection.B, out LevelRoom b))
                return false;
            lower = a.Deck < b.Deck ? a : b;
            upper = lower == a ? b : a;
            return lower.Structure != null && upper.Structure != null && upper.Deck == lower.Deck + 1;
        }

        private static bool IsClear(LevelRoom room, Vector2Int tile, RoomTileTags kept) =>
            room.Structure.LevelOf(tile) == 0 && !room.Structure.Has(tile, kept);
    }
}
