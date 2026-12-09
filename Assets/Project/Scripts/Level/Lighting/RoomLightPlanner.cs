using System.Collections.Generic;
using UnityEngine;
using CGD.Core;

namespace CGD.Level
{
    // Where a room's lights hang (RoomLightingProfile): enough pools of light to cover the lit
    // share of its floor, spread evenly or scattered a pool's width apart. Plain planning: the
    // same tiles, numbers and random draws give the same spots.
    public static class RoomLightPlanner
    {
        // However big the room, so a vast hall doesn't fill the frame with lights.
        public const int MaxLights = 24;

        // How many pools of `poolRadius` tiles it takes to light `litShare` of `floorTiles`: none
        // for no share, at least one for any.
        public static int CountFor(int floorTiles, float litShare, float poolRadius)
        {
            if (floorTiles <= 0 || litShare <= 0f || poolRadius <= 0f) return 0;
            float poolArea = Mathf.PI * poolRadius * poolRadius;
            return Mathf.Clamp(Mathf.RoundToInt(litShare * floorTiles / poolArea), 1, Mathf.Min(MaxLights, floorTiles));
        }

        // Up to `count` of `tiles` to hang a light over. Even ones draw nothing from `random`.
        public static List<Vector2Int> Pick(IReadOnlyList<Vector2Int> tiles, int count, RoomLightArrangement arrangement,
                                            float spacing, RandomStream random)
        {
            var picked = new List<Vector2Int>(Mathf.Max(0, count));
            if (tiles == null || tiles.Count == 0 || count <= 0) return picked;
            if (arrangement == RoomLightArrangement.Even) PickEvenly(tiles, count, picked);
            else PickScattered(tiles, count, spacing, random, picked);
            return picked;
        }

        // Farthest-point sampling from the tile nearest the room's middle: each next light goes
        // where the floor is furthest from every light so far, which spreads them like a grid
        // over any shape of floor. Ties go to the earlier tile, so it never depends on chance.
        private static void PickEvenly(IReadOnlyList<Vector2Int> tiles, int count, List<Vector2Int> picked)
        {
            picked.Add(tiles[NearestTo(tiles, Middle(tiles))]);
            var nearest = new float[tiles.Count];
            for (int index = 0; index < tiles.Count; index++) nearest[index] = (tiles[index] - picked[0]).sqrMagnitude;

            while (picked.Count < count)
            {
                int farthest = 0;
                for (int index = 1; index < tiles.Count; index++)
                    if (nearest[index] > nearest[farthest]) farthest = index;
                if (nearest[farthest] <= 0f) return;

                Vector2Int next = tiles[farthest];
                picked.Add(next);
                for (int index = 0; index < tiles.Count; index++)
                    nearest[index] = Mathf.Min(nearest[index], (tiles[index] - next).sqrMagnitude);
            }
        }

        // The tiles in a random order, each kept if it is `spacing` tiles from every light so far.
        // A floor too small for `count` that far apart gets fewer.
        private static void PickScattered(IReadOnlyList<Vector2Int> tiles, int count, float spacing, RandomStream random,
                                          List<Vector2Int> picked)
        {
            var order = new List<Vector2Int>(tiles);
            random.Shuffle(order);
            float apart = spacing * spacing;
            foreach (Vector2Int tile in order)
            {
                if (picked.Count >= count) return;
                if (FarFromAll(tile, picked, apart)) picked.Add(tile);
            }
        }

        private static bool FarFromAll(Vector2Int tile, List<Vector2Int> picked, float apart)
        {
            foreach (Vector2Int other in picked)
                if ((tile - other).sqrMagnitude < apart) return false;
            return true;
        }

        private static Vector2 Middle(IReadOnlyList<Vector2Int> tiles)
        {
            Vector2 sum = Vector2.zero;
            foreach (Vector2Int tile in tiles) sum += tile;
            return sum / tiles.Count;
        }

        private static int NearestTo(IReadOnlyList<Vector2Int> tiles, Vector2 point)
        {
            int nearest = 0;
            for (int index = 1; index < tiles.Count; index++)
                if ((tiles[index] - point).sqrMagnitude < (tiles[nearest] - point).sqrMagnitude) nearest = index;
            return nearest;
        }
    }
}
