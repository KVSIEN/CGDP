using System.Collections.Generic;
using CGD.Core;
using UnityEngine;

namespace CGD.Level
{
    // How a world feature sizes what it puts up: a size rolled between a smallest and a largest,
    // then tried from that size down a tile at a time each way until one fits. Shared by every
    // feature and world builder that puts up buildings or outlines, so they all draw alike.
    public static class SiteSize
    {
        // A size between `min` and `max`, each way inclusive: across first, then deep.
        public static Vector2Int Roll(Vector2Int min, Vector2Int max, RandomStream random) =>
            new(random.Range(min.x, max.x + 1), random.Range(min.y, max.y + 1));

        // A range held to what a building of one room can be: at least the smallest room each way,
        // and the largest at least the smallest.
        public static (Vector2Int min, Vector2Int max) ForBuilding(Vector2Int min, Vector2Int max)
        {
            Vector2Int least = Vector2Int.Max(Vector2Int.one * BuildingPlan.MinRoomTiles, min);
            return (least, Vector2Int.Max(least, max));
        }

        // A one-room building's size (ForBuilding), turned either way round at even odds.
        public static Vector2Int RollBuilding(Vector2Int minSize, Vector2Int maxSize, RandomStream random)
        {
            (Vector2Int min, Vector2Int max) = ForBuilding(minSize, maxSize);
            Vector2Int size = Roll(min, max, random);
            return random.Chance(0.5f) ? new Vector2Int(size.y, size.x) : size;
        }

        // `size`, then a tile smaller each way at a time, while both ways stay at least `min`.
        public static IEnumerable<Vector2Int> DownFrom(Vector2Int size, Vector2Int min)
        {
            for (; size.x >= min.x && size.y >= min.y; size -= Vector2Int.one)
                yield return size;
        }
    }
}
