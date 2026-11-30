using System.Collections.Generic;
using CGD.Algorithms;
using UnityEngine;

namespace CGD.Level
{
    // Where enemies may drop off an open ledge to the floor a level below (RoomStructure.CanDropDown):
    // each straight run of open ledge becomes a one-way link down across its middle, a few tiles
    // wide at most. Railed ledges, stairs and walls are never crossed, but for an open-well
    // stairwell's rail, which is meant to be hopped: one link from the middle of its upper flight
    // down into the well beside it, so enemies follow a player who takes the drop. Plain data from
    // the layout; VaultLinkBuilder adds them to the NavMesh where they save a walk round to the stairs.
    public static class DropLinkPlanner
    {
        // Nobody stands on, or lands on, a pillar, a prop or a mound's corner.
        private const RoomTileTags Solid = RoomTileTags.Structure | RoomTileTags.Prop;

        public static List<VaultLink> Plan(LevelLayout layout)
        {
            var links = new List<VaultLink>();
            foreach (LevelRoom room in layout.Rooms.Values)
                if (room.Structure != null && room.Structure.HasElevation) PlanRoom(room.Structure, layout.TileSize, layout.DeckBase(room.Deck), links);
            foreach (LevelStairwell stairwell in layout.Stairwells)
                if (stairwell.OpenWell) PlanWell(layout, stairwell, links);
            return links;
        }

        // How far in from the flight's edge a well drop starts, in metres: past the rail, on the stairs.
        private const float WellEdgeInset = 0.6f;
        // Its width runs along the sloping flight, so it is kept to about a stride.
        private const float WellDropWidth = 1f;

        private static void PlanWell(LevelLayout layout, LevelStairwell stairwell, List<VaultLink> links)
        {
            int depth = stairwell.LaneLength / 2;
            float tile = layout.TileSize, low = layout.DeckBase(stairwell.LowerDeck), rise = layout.DeckHeight / stairwell.ClimbTiles;
            Vector2Int towardWell = -stairwell.TowardSecondLane;
            foreach (Vector2Int t in stairwell.Shaft.allPositionsWithin)
            {
                if (stairwell.InFirstLane(t) || stairwell.InWell(t) || stairwell.DepthOf(t) != depth) continue;
                if (!stairwell.TryGetFlight(t, out _, out int step) || !stairwell.InWell(t + towardWell)) continue;

                var across = new Vector3(towardWell.x, 0f, towardWell.y);
                Vector3 from = layout.TileToLocal(t) + across * (tile * 0.5f - WellEdgeInset) + Vector3.up * (low + (step + 0.5f) * rise);
                Vector3 to = layout.TileToLocal(t + towardWell) + Vector3.up * low;
                links.Add(new VaultLink(from, to, WellDropWidth, oneWay: true));
                return;
            }
        }

        private static void PlanRoom(RoomStructure structure, float tileSize, float deckFloor, List<VaultLink> links)
        {
            // Grouped by the level dropped from, so one run never mixes two heights.
            var edges = new List<(Vector2Int, Vector2Int, int)>();
            foreach (Vector2Int tile in structure.Footprint.Tiles)
                foreach (Vector2Int side in GridNeighbours.Four)
                    if (structure.CanDropDown(tile, tile + side) && !structure.Has(tile, Solid) && !structure.Has(tile + side, Solid))
                        edges.Add((tile, side, structure.LevelOf(tile)));

            foreach (EdgeRuns.Run run in EdgeRuns.Of(edges, VaultLinkPlanner.MaxRunTiles))
            {
                (Vector2 from, Vector2 to) = EdgeRuns.Middles(run);
                links.Add(new VaultLink(VaultLinkPlanner.OnFloor(structure, from, tileSize, deckFloor), VaultLinkPlanner.OnFloor(structure, to, tileSize, deckFloor),
                                        EdgeRuns.Length(run) * tileSize * VaultLinkPlanner.WidthShare, oneWay: true));
            }
        }
    }
}
