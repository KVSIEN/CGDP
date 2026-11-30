using System.Collections.Generic;
using UnityEngine;

namespace CGD.Level
{
    // Where a tall hall's doorway onto the deck above (LevelDoorway.OpensOnDeckAbove) can stand: a
    // straight stretch of the hall's wall with room for the gallery it opens onto, a deck's height
    // up (Gallery: a stair climbing a level a tile along the wall from the floor, then the deck,
    // the doorway's tile on it). Pure, from the floor plan alone, so the layout can choose the
    // doorway before the hall's structure is planned, and that plan lay the gallery on it first.
    public static class ThroughRoomEntrance
    {
        // The gallery's run for a doorway into `inside` facing `outward`, `levels` up: the stair's
        // `levels` tiles along the wall toward the doorway, the doorway's tile, and the next tile on
        // too where it is also against the wall (a landing beside the doorway). The floor tile before
        // the stair, the stair's foot, is in the hall too. Of the two ways along the wall, the one
        // with the longer landing, then toward `prefer`'s side; null when neither fits.
        public static List<Vector2Int> RunFor(RoomFootprint footprint, Vector2Int inside, Vector2Int outward, int levels, Vector2 prefer = default)
        {
            if (levels <= 0 || !AgainstWall(footprint, inside, outward)) return null;

            var along = new Vector2Int(-outward.y, outward.x);
            List<Vector2Int> best = null;
            foreach (Vector2Int way in PreferredFirst(along, inside, prefer))
            {
                List<Vector2Int> run = RunAlong(footprint, inside, outward, way, levels);
                if (run != null && (best == null || run.Count > best.Count)) best = run;
            }
            return best;
        }

        private static List<Vector2Int> RunAlong(RoomFootprint footprint, Vector2Int inside, Vector2Int outward, Vector2Int way, int levels)
        {
            // The stair runs toward the doorway: its first tile `levels` back from it, its foot one more.
            Vector2Int first = inside - way * levels;
            if (!footprint.Contains(first - way)) return null;

            var run = new List<Vector2Int>(levels + 2);
            for (int i = levels; i >= 1; i--)
            {
                Vector2Int tile = inside - way * i;
                if (!AgainstWall(footprint, tile, outward)) return null;
                run.Add(tile);
            }
            run.Add(inside);
            if (AgainstWall(footprint, inside + way, outward)) run.Add(inside + way);
            return run;
        }

        private static bool AgainstWall(RoomFootprint footprint, Vector2Int tile, Vector2Int outward) =>
            footprint.Contains(tile) && !footprint.Contains(tile + outward);

        private static Vector2Int[] PreferredFirst(Vector2Int along, Vector2Int inside, Vector2 prefer)
        {
            float toward = Vector2.Dot(prefer - (Vector2)inside, along);
            return toward < 0f ? new[] { along, -along } : new[] { -along, along };
        }
    }
}
