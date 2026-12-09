using System.Collections.Generic;
using UnityEngine;
using CGD.Map;

namespace CGD.Level
{
    // Opens the link between two of an area's rooms (LevelArea) into a threshold: the aligner put
    // them side by side, a single tile of gap and a doorway each (DirectRoomAligner); the gap
    // beside that tile becomes floor too, along their shared wall, alternately each way, while both
    // rooms' walls run on beside it (a chamfered corner's worth and a tile short of either end), up
    // to AreaSettings › Threshold Tiles. Every tile of it is a doorway pair of its own, without a
    // gate (LevelDoorway.IsThreshold), its walls and ceiling as high as the taller room and open to
    // the sky where both are (LevelThreshold), so the two read as one space.
    internal static class AreaThresholds
    {
        public static void Open(CorridorPlan plan, MapConnection connection, DirectLink link, LevelRoom a, LevelRoom b, int most)
        {
            LevelLayout layout = plan.Layout;
            var threshold = new LevelThreshold(connection, Mathf.Max(a.WallHeight, b.WallHeight),
                                               layout.IsOpenToTheSky(a) && layout.IsOpenToTheSky(b));
            foreach (Vector2Int tile in link.Tiles) layout.AddThreshold(a.Deck, tile, threshold);
            // Only rooms touching across one tile open wider: a longer run is a passage, not a threshold.
            if (link.Tiles.Count != 1) return;

            Vector2Int normal = link.OutsideA - link.InsideA;
            var along = new Vector2Int(normal.y, normal.x);
            int margin = Mathf.Max(a.Chamfer, b.Chamfer) + 1;
            var reach = new[] { 0, 0 };
            var open = new[] { true, true };
            for (int width = 1; width < most && (open[0] || open[1]);)
                for (int side = 0; side < 2 && width < most; side++)
                {
                    if (!open[side]) continue;
                    Vector2Int step = side == 0 ? along : -along;
                    int k = reach[side] + 1;
                    Vector2Int gap = link.OutsideA + step * k, insideA = link.InsideA + step * k, insideB = link.InsideB + step * k;
                    if (!Opens(layout, a, b, gap, insideA, insideB, step, margin))
                    {
                        open[side] = false;
                        continue;
                    }

                    reach[side] = k;
                    width++;
                    var tiles = new[] { gap };
                    plan.UseDoor(a, gap);
                    plan.UseDoor(b, gap);
                    plan.Reserve(tiles, a.Deck);
                    layout.AddCorridor(connection, a.Deck, tiles);
                    layout.AddThreshold(a.Deck, gap, threshold);
                    plan.AddDoorways(connection, a, insideA, gap, b, insideB, gap, threshold: true);
                }
        }

        // The gap tile is no floor yet, and each room's wall runs on `margin` tiles past it.
        private static bool Opens(LevelLayout layout, LevelRoom a, LevelRoom b, Vector2Int gap, Vector2Int insideA, Vector2Int insideB,
                                  Vector2Int step, int margin)
        {
            if (layout.IsWalkable(a.Deck, gap)) return false;
            for (int k = 0; k <= margin; k++)
                if (!a.Footprint.Contains(insideA + step * k) || !b.Footprint.Contains(insideB + step * k)) return false;
            return true;
        }
    }
}
