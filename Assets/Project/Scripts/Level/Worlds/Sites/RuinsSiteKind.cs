using System.Collections.Generic;
using CGD.Core;
using UnityEngine;

namespace CGD.Level
{
    // Ruins: what is left of a building on the site, its outline in broken runs of wall with
    // ragged tops (cover, low or high) and stumps of column at its corners. They never divide the
    // room into zones, and never stand where a route or a doorway needs the floor.
    [CreateAssetMenu(fileName = "RuinsSiteKind", menuName = "CGD/Level/Worlds/Sites/Ruins")]
    public class RuinsSiteKind : HighlandSiteKind
    {
        [Tooltip("Smallest and largest outline of the fallen building, in tiles")]
        [SerializeField] private Vector2Int _minSize = new(4, 4);
        [SerializeField] private Vector2Int _maxSize = new(5, 5);
        [Tooltip("Share of the outline's wall still standing")]
        [SerializeField, Range(0f, 1f)] private float _standing = 0.55f;
        [Tooltip("Metres tall, rolled for every piece of wall so the top is ragged; pulled into low or high cover")]
        [SerializeField] private FloatRange _height = new(0.9f, 2.8f);
        [Tooltip("Chance each corner keeps a stump of column")]
        [SerializeField, Range(0f, 1f)] private float _stumpChance = 0.6f;
        [Tooltip("Metres tall a stump is")]
        [SerializeField] private FloatRange _stumpHeight = new(0.8f, 2.2f);
        [Tooltip("Metres across a stump")]
        [SerializeField, Min(0.2f)] private float _stumpWidth = 0.7f;

        public override bool TryBuild(HighlandSite site, HostedPlace? place, RandomStream random)
        {
            var size = new Vector2Int(random.Range(_minSize.x, _maxSize.x + 1), random.Range(_minSize.y, _maxSize.y + 1));
            for (; size.x >= _minSize.x && size.y >= _minSize.y; size -= Vector2Int.one)
            {
                RectInt outline = site.Middle(size);
                if (!site.IsFlatAndClear(outline)) continue;

                int standing = StandWalls(site.Structure, outline, random) + StandStumps(site.Structure, outline, random);
                site.AddBuilt(outline);
                return standing > 0;
            }
            return false;
        }

        // The outline's edges, side by side; each run of standing pieces goes up as one wall.
        private int StandWalls(RoomStructure structure, RectInt outline, RandomStream random)
        {
            int stood = 0;
            foreach ((Vector2Int start, Vector2Int along, Vector2Int outward, int length) in Sides(outline))
            {
                var run = new List<PartitionEdge>();
                for (int i = 0; i <= length; i++)
                {
                    bool stands = i < length && random.Chance(_standing);
                    Vector2Int inside = start + along * i, outside = inside + outward;
                    if (stands && structure.Contains(outside) && !structure.EdgeMustStayOpen(inside, outside))
                    {
                        run.Add(new PartitionEdge(inside, outside, CoverHeights.Readable(_height.Evaluate(random)), dividesZones: false));
                        continue;
                    }
                    if (run.Count > 0 && structure.TryAddPartition(run)) stood += run.Count;
                    run = new List<PartitionEdge>();
                }
            }
            return stood;
        }

        // Each side of the outline: its first tile inside, the way along it, the way out, its length.
        private static IEnumerable<(Vector2Int, Vector2Int, Vector2Int, int)> Sides(RectInt outline)
        {
            yield return (outline.min, Vector2Int.right, Vector2Int.down, outline.width);
            yield return (new Vector2Int(outline.xMin, outline.yMax - 1), Vector2Int.right, Vector2Int.up, outline.width);
            yield return (outline.min, Vector2Int.up, Vector2Int.left, outline.height);
            yield return (new Vector2Int(outline.xMax - 1, outline.yMin), Vector2Int.up, Vector2Int.right, outline.height);
        }

        private int StandStumps(RoomStructure structure, RectInt outline, RandomStream random)
        {
            int stood = 0;
            foreach (Vector2Int corner in new[] { outline.min, new Vector2Int(outline.xMax - 1, outline.yMin),
                                                  new Vector2Int(outline.xMin, outline.yMax - 1), outline.max - Vector2Int.one })
            {
                if (!random.Chance(_stumpChance)) continue;
                if (structure.TryAddPillar(corner + Vector2.one * 0.5f, _stumpWidth, null, height: _stumpHeight.Evaluate(random))) stood++;
            }
            return stood;
        }
    }
}
