using UnityEngine;
using CGD.Algorithms;

namespace CGD.Level
{
    // Where the rules that stand short runs of inner wall against a room's own walls or across its
    // floor may build: entrance barriers, dead ends, loops.
    public static class WallSites
    {
        // The way into the room from a floor tile against exactly one of its walls: away from its one
        // side with no floor. A tile in a corner (walled on two sides) or out in the room has none.
        public static bool TryInward(RoomStructure structure, Vector2Int tile, out Vector2Int inward)
        {
            inward = default;
            int open = 0;
            foreach (Vector2Int side in GridNeighbours.Four)
            {
                if (structure.Contains(tile + side)) continue;
                inward = -side;
                open++;
            }
            return open == 1;
        }

        // Whether an inner wall may go up between two neighbouring tiles: both on the ground floor
        // (level 0), neither taken by a pillar or stairs, no wall there yet, and no route crossing it
        // or doorway beside it (RoomStructure.EdgeMustStayOpen).
        public static bool CanWall(RoomStructure structure, Vector2Int a, Vector2Int b) =>
            structure.Contains(a) && structure.Contains(b)
            && structure.LevelOf(a) == 0 && structure.LevelOf(b) == 0
            && !structure.Has(a, RoomTileTags.Structure) && !structure.Has(b, RoomTileTags.Structure)
            && !structure.IsPartitioned(a, b) && !structure.EdgeMustStayOpen(a, b);
    }
}
