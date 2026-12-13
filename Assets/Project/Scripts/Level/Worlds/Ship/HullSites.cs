using System.Collections.Generic;
using CGD.Algorithms;
using UnityEngine;

namespace CGD.Level
{
    // The room's own outer wall as sites (SiteSlot.Hull): where a world built inside the ship meets
    // the hull. Each straight run of floor along one side of the room's outline, cut into stretches
    // of a few tiles, is one site; a stretch keeps to free floor off the doorways' fronts and the
    // centre, and out of any pocket of the sibling world, so what stands there is the room's own world
    // giving way to the ship (ShipMoment).
    public static class HullSites
    {
        // The stretches along the room's outer wall, at most `length` tiles each, every side's runs
        // walked in one order (left to right, bottom to top), so the same room gives the same sites.
        // `built` is shared by every site, as a world's builders share theirs.
        public static List<WorldSite> Of(RoomStructure structure, int length, List<RectInt> built)
        {
            var sites = new List<WorldSite>();
            length = Mathf.Max(1, length);
            foreach (Vector2Int side in GridNeighbours.Four)
            {
                var along = new Vector2Int(Mathf.Abs(side.y), Mathf.Abs(side.x));
                foreach (Vector2Int tile in structure.Footprint.Tiles)
                {
                    // Each run is walked from its first tile: the one with no hull tile before it.
                    if (!IsHull(structure, tile, side) || IsHull(structure, tile - along, side)) continue;

                    var stretch = new List<Vector2Int>(length);
                    for (Vector2Int step = tile; IsHull(structure, step, side); step += along)
                    {
                        stretch.Add(step);
                        if (stretch.Count < length) continue;
                        sites.Add(WorldSite.Along(structure, SiteSlot.Hull, stretch, built));
                        stretch = new List<Vector2Int>(length);
                    }
                    if (stretch.Count > 0) sites.Add(WorldSite.Along(structure, SiteSlot.Hull, stretch, built));
                }
            }
            return sites;
        }

        // A floor tile with the room's outer wall on `side`, free and clear of what every site keeps
        // out of, and not in a pocket of the sibling world.
        private static bool IsHull(RoomStructure structure, Vector2Int tile, Vector2Int side) =>
            structure.Contains(tile) && !structure.Contains(tile + side)
            && structure.IsFree(tile) && !structure.Has(tile, WorldSite.KeepOut) && structure.PocketAt(tile) == null;
    }
}
