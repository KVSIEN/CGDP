using System.Collections.Generic;
using UnityEngine;
using CGD.Algorithms;
using CGD.Core;

namespace CGD.Level
{
    // The paths between a highland's sites, once its sites are built: kept clear of furniture, then
    // their stretches outside the buildings handed out as Lanes and the gullies they dip through as
    // Crossings, so what lines them (waymarkers, a fence, a bridge) is the world's to say.
    internal static class HighlandPaths
    {
        // Fewest tiles a stretch of path needs to be handed out as a Lane: a route needs a tile
        // clear at each end and one between.
        private const int ShortestLane = 3;
        // Most tiles of gully a Crossing spans (a footbridge's deck): a wider dip is no crossing.
        private const int WidestCrossing = 5;

        // Each path's tiles outside the buildings, kept as walkway so no furniture stands on them.
        public static void KeepClear(RoomStructure structure, HighlandSkeleton skeleton, List<RectInt> built)
        {
            foreach ((int a, int b) in skeleton.Paths)
                foreach (Vector2Int tile in GridLine.Between(skeleton.Nodes[a], skeleton.Nodes[b]))
                    if (structure.IsFree(tile) && !built.Exists(spot => spot.Contains(tile))) structure.Tag(tile, RoomTileTags.Walkway);
        }

        // Each path's stretches outside the buildings, handed out as Lanes, from the site at its
        // start, then the gullies they dip through as Crossings; built from a stream of their own.
        public static void Line(FeatureSet features, RoomStructure structure, HighlandSkeleton skeleton, List<RectInt> built, RandomStream random)
        {
            if (features == null || !(features.Builds(SiteSlot.Lane) || features.Builds(SiteSlot.Crossing))) return;

            var lanes = new List<WorldSite>();
            foreach ((int a, int b) in skeleton.Paths)
            {
                var stretch = new List<Vector2Int>();
                foreach (Vector2Int tile in GridLine.Between(skeleton.Nodes[a], skeleton.Nodes[b]))
                {
                    if (structure.Has(tile, RoomTileTags.Walkway) && !built.Exists(spot => spot.Contains(tile))) stretch.Add(tile);
                    else if (stretch.Count > 0)
                    {
                        AddLane(structure, lanes, stretch, built);
                        stretch = new List<Vector2Int>();
                    }
                }
                AddLane(structure, lanes, stretch, built);
            }
            var crossings = new List<WorldSite>();
            foreach (WorldSite lane in lanes) AddCrossings(structure, lane.Path, crossings, built);
            lanes.AddRange(crossings);
            features.BuildOn(lanes, random.Fork("paths"));
        }

        // The stretch as a Lane, if it is long enough to stand anything along.
        private static void AddLane(RoomStructure structure, List<WorldSite> lanes, List<Vector2Int> stretch, List<RectInt> built)
        {
            if (stretch.Count >= ShortestLane) lanes.Add(WorldSite.Along(structure, SiteSlot.Lane, stretch, built));
        }

        // Where a stretch dips through a gully: from a bank tile on it, straight along a row or
        // column (Overpass.TryAcross: the banks a level below a deck, the dip between at least its
        // clearance below it) over a dip the stretch itself goes down into, the run from the tile
        // behind the near bank to the tile past the far one (both on the banks' level too), as a
        // Crossing. Each gully once.
        private static void AddCrossings(RoomStructure structure, IReadOnlyList<Vector2Int> stretch, List<WorldSite> crossings, List<RectInt> built)
        {
            var onPath = new HashSet<Vector2Int>(stretch);
            var spans = new HashSet<(Vector2Int, Vector2Int)>();
            foreach (Vector2Int bank in stretch)
                foreach (Vector2Int along in GridNeighbours.Four)
                {
                    int deck = structure.LevelOf(bank) + 1;
                    if (!Overpass.TryAcross(structure, bank, along, deck, 1, WidestCrossing, out Vector2Int end)) continue;
                    if (!OnBank(structure, bank - along, deck) || !OnBank(structure, end + along, deck) || !DipsUnder(onPath, bank, end, along)) continue;
                    if (!spans.Add(along.x + along.y > 0 ? (bank, end) : (end, bank))) continue;

                    var run = new List<Vector2Int>();
                    for (Vector2Int tile = bank - along; tile != end + along * 2; tile += along) run.Add(tile);
                    crossings.Add(WorldSite.Along(structure, SiteSlot.Crossing, run, built));
                }
        }

        // Whether `tile` is ground on the banks' level, a level under the deck: where a flight's foot stands.
        private static bool OnBank(RoomStructure structure, Vector2Int tile, int deck) => structure.Contains(tile) && structure.LevelOf(tile) == deck - 1;

        // Whether the path goes down into the dip between `bank` and `end`: one of its tiles lies in it.
        private static bool DipsUnder(HashSet<Vector2Int> path, Vector2Int bank, Vector2Int end, Vector2Int along)
        {
            for (Vector2Int tile = bank + along; tile != end; tile += along)
                if (path.Contains(tile)) return true;
            return false;
        }
    }
}
