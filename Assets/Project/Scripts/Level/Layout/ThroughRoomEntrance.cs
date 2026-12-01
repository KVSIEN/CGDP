using System.Collections.Generic;
using UnityEngine;

namespace CGD.Level
{
    // Where a tall hall's doorway onto the deck above (LevelDoorway.OpensOnDeckAbove) can stand: a
    // straight stretch of the hall's wall with room for the gallery it opens onto, a deck's height
    // up (Gallery: a stair climbing a level a tile along the wall from the floor, then the deck,
    // the doorway's tile on it), or, where the wall is too short for that, a turning gallery
    // (Gallery.Turning) in about half the wall. Pure, from the floor plan alone, so the layout can
    // choose the doorway before the hall's structure is planned, and that plan lay the gallery on
    // it first.
    public static class ThroughRoomEntrance
    {
        // The gallery a doorway into `inside` facing `outward` opens onto, `levels` up: the straight
        // one where it fits (RunFor), else the turning one (TurningRunFor); null when neither does.
        // Either leaves the rest of the floor in one piece, so it is never the only way anywhere.
        public static Gallery GalleryFor(RoomFootprint footprint, Vector2Int inside, Vector2Int outward, int levels, Vector2 prefer = default)
        {
            List<Vector2Int> run = RunFor(footprint, inside, outward, levels, prefer);
            if (run != null && LeavesFloorWhole(footprint, new Gallery(levels, outward, run, stairsBothEnds: false), out Gallery straight))
                return straight;
            run = TurningRunFor(footprint, inside, outward, levels, prefer);
            return run != null && LeavesFloorWhole(footprint, Gallery.Turning(levels, outward, run), out Gallery turning) ? turning : null;
        }

        private static bool LeavesFloorWhole(RoomFootprint footprint, Gallery gallery, out Gallery whole)
        {
            whole = gallery;
            if (gallery == null) return false;
            var solid = new List<Vector2Int>(gallery.Landings);
            foreach (GalleryFlight flight in gallery.Stairs) solid.Add(flight.Tile);
            return footprint.StaysWholeWithout(solid);
        }

        // Every tile a gallery stands on or keeps clear: its run, flights, landing and the floor at
        // its stairs' feet.
        public static IEnumerable<Vector2Int> TilesOf(Gallery gallery)
        {
            foreach (Vector2Int tile in gallery.Run) yield return tile;
            foreach (GalleryFlight flight in gallery.Stairs) yield return flight.Tile;
            foreach (Vector2Int tile in gallery.Landings) yield return tile;
            foreach (Vector2Int tile in gallery.Feet) yield return tile;
        }

        // A turning gallery's run (Gallery.Turning) for a doorway into `inside` facing `outward`,
        // `levels` up: along the wall from the doorway, its tile and the upper flight's, half the
        // climb, then the landing, with the floor beside them free for the lower flight, the
        // landing's second tile and the lower flight's foot; and the next tile on past the doorway
        // too where it is also against the wall (a landing beside the doorway). In the run's order:
        // the landing first, the doorway's tile last but one or last. Of the two ways along the
        // wall, the one with the landing beside the doorway, then toward `prefer`'s side.
        public static List<Vector2Int> TurningRunFor(RoomFootprint footprint, Vector2Int inside, Vector2Int outward, int levels, Vector2 prefer = default)
        {
            int lower = levels / 2, upper = levels - lower;
            if (lower < 1 || !AgainstWall(footprint, inside, outward)) return null;

            var along = new Vector2Int(-outward.y, outward.x);
            List<Vector2Int> best = null;
            foreach (Vector2Int way in PreferredFirst(along, inside, prefer))
            {
                List<Vector2Int> run = TurningRunAlong(footprint, inside, outward, way, lower, upper);
                if (run != null && (best == null || run.Count > best.Count)) best = run;
            }
            return best;
        }

        private static List<Vector2Int> TurningRunAlong(RoomFootprint footprint, Vector2Int inside, Vector2Int outward, Vector2Int way,
                                                        int lower, int upper)
        {
            // The wall: the doorway's tile, the upper flight's `upper` tiles on from it, the landing past them.
            for (int i = 0; i <= upper + 1; i++)
                if (!AgainstWall(footprint, inside + way * i, outward)) return null;
            // Beside them: the landing's second tile, the lower flight's `lower` tiles back from it, its foot.
            for (int i = upper + 1; i >= upper - lower; i--)
                if (!footprint.Contains(inside + way * i - outward)) return null;

            var run = new List<Vector2Int>(upper + 3);
            for (int i = upper + 1; i >= 0; i--) run.Add(inside + way * i);
            if (AgainstWall(footprint, inside - way, outward)) run.Add(inside - way);
            return run;
        }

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
