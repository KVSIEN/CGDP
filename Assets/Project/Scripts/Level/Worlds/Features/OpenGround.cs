using System.Collections.Generic;
using UnityEngine;

namespace CGD.Level
{
    // The open ground a world's builders leave: squares of free floor all of one level, off the
    // routes, the doorways' fronts, the centre spot and anything walled in, handed out as round
    // sites (WorldSite) for features to stand on: a shrine's courtyards, a cave's chambers, a
    // plaza's open corners. The widest square first; each taken square and a tile round it are
    // then out of the running. Draws nothing, so the same room always gives the same ground.
    public static class OpenGround
    {
        // What open ground keeps off, besides a site's own keep-out: routes and the floor kept free
        // in front of things, and places walled off as their own.
        private const RoomTileTags Unusable = WorldSite.KeepOut | RoomTileTags.Walkway | RoomTileTags.Access | RoomTileTags.Enclosed;

        // Sites of `slot` on the room's open ground, widest first, each `minRadius` to `maxRadius`
        // tiles round its centre, until no more ground that wide is left.
        public static List<WorldSite> Sites(RoomStructure structure, SiteSlot slot, int minRadius, int maxRadius)
        {
            var sites = new List<WorldSite>();
            var taken = new HashSet<Vector2Int>();
            var built = new List<RectInt>();
            Vector2 wayIn = WorldSite.WayInto(structure);
            while (TryWidest(structure, taken, maxRadius, out Vector2Int centre, out int radius) && radius >= minRadius)
            {
                sites.Add(WorldSite.Round(structure, slot, centre, radius, wayIn, built));
                for (int y = centre.y - radius - 1; y <= centre.y + radius + 1; y++)
                    for (int x = centre.x - radius - 1; x <= centre.x + radius + 1; x++)
                        taken.Add(new Vector2Int(x, y));
            }
            return sites;
        }

        // The tile with the widest square of open ground round it (the first in the footprint's
        // order among equals), and how many tiles that square reaches from it.
        private static bool TryWidest(RoomStructure structure, HashSet<Vector2Int> taken, int maxRadius, out Vector2Int centre, out int radius)
        {
            centre = default;
            radius = -1;
            foreach (Vector2Int tile in structure.Footprint.Tiles)
            {
                if (!IsOpen(structure, taken, tile, structure.LevelOf(tile))) continue;
                int reach = Reach(structure, taken, tile, maxRadius);
                if (reach <= radius) continue;
                centre = tile;
                radius = reach;
                if (radius == maxRadius) break;
            }
            return radius >= 0;
        }

        // How far round `tile` the square of open ground on its level reaches, up to `maxRadius`.
        private static int Reach(RoomStructure structure, HashSet<Vector2Int> taken, Vector2Int tile, int maxRadius)
        {
            int level = structure.LevelOf(tile);
            for (int r = 1; r <= maxRadius; r++)
                for (int y = tile.y - r; y <= tile.y + r; y++)
                    for (int x = tile.x - r; x <= tile.x + r; x++)
                    {
                        // Only the ring this step adds: the inside was checked on the step before.
                        if (Mathf.Abs(x - tile.x) != r && Mathf.Abs(y - tile.y) != r) continue;
                        if (!IsOpen(structure, taken, new Vector2Int(x, y), level)) return r - 1;
                    }
            return maxRadius;
        }

        private static bool IsOpen(RoomStructure structure, HashSet<Vector2Int> taken, Vector2Int tile, int level) =>
            structure.IsFree(tile) && !structure.Has(tile, Unusable) && structure.LevelOf(tile) == level && !taken.Contains(tile);
    }
}
