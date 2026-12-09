using System.Collections.Generic;
using CGD.Algorithms;
using UnityEngine;

namespace CGD.Level
{
    // A chamber of a cave set apart for a place: a storeroom or a shrine hewn into the rock. It is
    // grown from a seed of open floor one tile at a time, each time taking the neighbouring tile
    // that leaves its mouth (the edges where it meets the rest of the walkable floor) narrowest,
    // so it fills the nooks against the rock first; of every size it passes through, the one with
    // the narrowest mouth is kept. The rock then closes most of it, and a short wall with a
    // doorway closes the rest.
    //
    // A tile beside the chamber holding a 45° wall counts as mouth too: walking can turn a corner
    // through such a tile's open half (RoomStructure.CanPassHalf), and a wall on that edge closes it.
    // Plain C#, no random draws: the same room and seeds give the same chamber.
    public sealed class CaveChamber
    {
        private CaveChamber(List<Vector2Int> tiles, List<(Vector2Int inside, Vector2Int outside)> mouth)
        {
            Tiles = tiles;
            Mouth = mouth;
        }

        // In the order they were grown, the seed first.
        public IReadOnlyList<Vector2Int> Tiles { get; }
        // The edges to close, each from a chamber tile to the tile outside it.
        public IReadOnlyList<(Vector2Int inside, Vector2Int outside)> Mouth { get; }

        // Whether the edge can hold a doorway: it opens onto floor someone can stand on.
        public static bool OpensOntoFloor(RoomStructure structure, (Vector2Int inside, Vector2Int outside) edge) =>
            IsWalkable(structure, edge.outside);

        // The chamber with the narrowest mouth grown from any of `seeds`, between `minTiles` and
        // `maxTiles` tiles, with a mouth of at most `widestMouth` edges and at least one edge to
        // put a doorway on. Ties go to the larger chamber, then to the earlier seed. Null when none fits.
        public static CaveChamber Find(RoomStructure structure, IEnumerable<Vector2Int> seeds, int minTiles, int maxTiles, int widestMouth)
        {
            CaveChamber best = null;
            foreach (Vector2Int seed in seeds)
            {
                if (!CanHold(structure, seed)) continue;
                var region = new HashSet<Vector2Int> { seed };
                var order = new List<Vector2Int> { seed };
                int mouthSize = MouthEdges(structure, seed, region);
                while (true)
                {
                    if (order.Count >= minTiles && mouthSize > 0 && mouthSize <= widestMouth
                        && (best == null || mouthSize < best.Mouth.Count || (mouthSize == best.Mouth.Count && order.Count > best.Tiles.Count)))
                    {
                        List<(Vector2Int, Vector2Int)> mouth = MouthOf(structure, order, region);
                        if (mouth.Exists(edge => OpensOntoFloor(structure, edge))) best = new CaveChamber(new List<Vector2Int>(order), mouth);
                    }
                    if (order.Count >= maxTiles || !TryGrow(structure, seed, order, region, ref mouthSize)) break;
                }
            }
            return best;
        }

        // Adds the neighbouring tile that leaves the mouth narrowest (the nearest the seed among equals).
        private static bool TryGrow(RoomStructure structure, Vector2Int seed, List<Vector2Int> order, HashSet<Vector2Int> region, ref int mouthSize)
        {
            Vector2Int chosen = default;
            int chosenMouth = int.MaxValue, chosenDistance = int.MaxValue;
            var tried = new HashSet<Vector2Int>();
            foreach (Vector2Int tile in order)
                foreach (Vector2Int side in GridNeighbours.Four)
                {
                    Vector2Int next = tile + side;
                    if (region.Contains(next) || !tried.Add(next) || !CanHold(structure, next) || !Joined(structure, region, next)) continue;
                    int after = mouthSize - EdgesInto(structure, region, next) + MouthEdges(structure, next, region);
                    int distance = (next - seed).sqrMagnitude;
                    if (after > chosenMouth || (after == chosenMouth && distance >= chosenDistance)) continue;
                    chosen = next;
                    chosenMouth = after;
                    chosenDistance = distance;
                }
            if (chosenMouth == int.MaxValue) return false;
            region.Add(chosen);
            order.Add(chosen);
            mouthSize = chosenMouth;
            return true;
        }

        // Whether `tile` is walked onto from a tile of the region beside it.
        private static bool Joined(RoomStructure structure, HashSet<Vector2Int> region, Vector2Int tile)
        {
            foreach (Vector2Int side in GridNeighbours.Four)
            {
                Vector2Int from = tile + side;
                if (region.Contains(from) && !structure.IsPartitioned(from, tile) && structure.CanStep(from, tile)) return true;
            }
            return false;
        }

        // The mouth edges from the region into `tile`, which stop being mouth once it is taken.
        private static int EdgesInto(RoomStructure structure, HashSet<Vector2Int> region, Vector2Int tile)
        {
            int edges = 0;
            foreach (Vector2Int side in GridNeighbours.Four)
                if (region.Contains(tile + side) && !structure.IsPartitioned(tile + side, tile)) edges++;
            return edges;
        }

        // The mouth edges `tile` would add: to walkable floor, or a 45° wall's tile, outside the region.
        private static int MouthEdges(RoomStructure structure, Vector2Int tile, HashSet<Vector2Int> region)
        {
            int edges = 0;
            foreach (Vector2Int side in GridNeighbours.Four)
                if (IsMouth(structure, tile, tile + side, region)) edges++;
            return edges;
        }

        private static bool IsMouth(RoomStructure structure, Vector2Int inside, Vector2Int outside, HashSet<Vector2Int> region) =>
            !region.Contains(outside) && structure.Contains(outside) && !structure.IsPartitioned(inside, outside)
            && (IsWalkable(structure, outside) || structure.TryGetDiagonal(outside, out _));

        // Open floor nothing else needs: no rock, route, doorway front or centre spot, on the doorways' level.
        private static bool CanHold(RoomStructure structure, Vector2Int tile) =>
            structure.IsOpen(tile) && structure.IsFree(tile) && structure.LevelOf(tile) == 0;

        private static bool IsWalkable(RoomStructure structure, Vector2Int tile) =>
            structure.Contains(tile) && !structure.Has(tile, RoomTileTags.Structure | RoomTileTags.Prop);

        private static List<(Vector2Int, Vector2Int)> MouthOf(RoomStructure structure, List<Vector2Int> order, HashSet<Vector2Int> region)
        {
            var mouth = new List<(Vector2Int, Vector2Int)>();
            foreach (Vector2Int tile in order)
                foreach (Vector2Int side in GridNeighbours.Four)
                    if (IsMouth(structure, tile, tile + side, region)) mouth.Add((tile, tile + side));
            return mouth;
        }
    }
}
