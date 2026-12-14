using System.Collections.Generic;
using UnityEngine;

namespace CGD.Level
{
    // The edges round a rectangle of tiles, side by side, and the walls stood on them (ruins'
    // broken outline, a curtain wall). Each side's edges run in order, as the tile inside and
    // the tile beyond.
    public static class SiteOutline
    {
        // The bottom, top, left and right sides, in that order.
        public static IEnumerable<IReadOnlyList<(Vector2Int inside, Vector2Int outside)>> Sides(RectInt outline)
        {
            yield return Facing(outline, Vector2Int.down);
            yield return Facing(outline, Vector2Int.up);
            yield return Facing(outline, Vector2Int.left);
            yield return Facing(outline, Vector2Int.right);
        }

        // The side facing out toward `outward` (one of GridNeighbours.Four).
        public static IReadOnlyList<(Vector2Int inside, Vector2Int outside)> Facing(RectInt outline, Vector2Int outward)
        {
            if (outward == Vector2Int.down)  return Side(outline.min, Vector2Int.right, outward, outline.width);
            if (outward == Vector2Int.up)    return Side(new Vector2Int(outline.xMin, outline.yMax - 1), Vector2Int.right, outward, outline.width);
            if (outward == Vector2Int.left)  return Side(outline.min, Vector2Int.up, outward, outline.height);
            return Side(new Vector2Int(outline.xMax - 1, outline.yMin), Vector2Int.up, outward, outline.height);
        }

        // The tile inside the outline in the middle of its side toward `side` (one of
        // GridNeighbours.Four), or its middle tile for none (zero).
        public static Vector2Int Middle(RectInt outline, Vector2Int side) => new(
            side.x > 0 ? outline.xMax - 1 : side.x < 0 ? outline.xMin : outline.x + outline.width / 2,
            side.y > 0 ? outline.yMax - 1 : side.y < 0 ? outline.yMin : outline.y + outline.height / 2);

        // The four corner tiles inside the outline.
        public static Vector2Int[] Corners(RectInt outline) =>
            new[] { outline.min, new Vector2Int(outline.xMax - 1, outline.yMin), new Vector2Int(outline.xMin, outline.yMax - 1), outline.max - Vector2Int.one };

        // Stands a run of wall edges as one, or none of it where the room would split, and empties
        // the run for the next. How many edges stood.
        public static int Raise(RoomStructure structure, List<PartitionEdge> run)
        {
            int stood = run.Count > 0 && structure.TryAddPartition(run) ? run.Count : 0;
            run.Clear();
            return stood;
        }

        private static IReadOnlyList<(Vector2Int, Vector2Int)> Side(Vector2Int start, Vector2Int along, Vector2Int outward, int length)
        {
            var edges = new (Vector2Int, Vector2Int)[length];
            for (int i = 0; i < length; i++) edges[i] = (start + along * i, start + along * i + outward);
            return edges;
        }
    }
}
