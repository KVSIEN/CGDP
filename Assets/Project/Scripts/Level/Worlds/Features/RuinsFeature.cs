using System.Collections.Generic;
using CGD.Core;
using UnityEngine;

namespace CGD.Level
{
    // Ruins: what is left of a building on the site, its outline in broken runs of wall with
    // ragged tops (cover, low or high) and stumps of column at its corners, fallen as its decay
    // says. The ruins of a particular feature (a cottage, a keep) are a RuinedFeature instead.
    [CreateAssetMenu(fileName = "RuinsFeature", menuName = "CGD/Level/Worlds/Features/Ruins")]
    public class RuinsFeature : WorldFeature
    {
        [Tooltip("Smallest and largest outline of the fallen building, in tiles")]
        [SerializeField] private Vector2Int _minSize = new(4, 4);
        [SerializeField] private Vector2Int _maxSize = new(5, 5);
        [SerializeField] private RuinDecay _decay = new();

        public override bool TryBuild(WorldSite site, HostedPlace? place, RandomStream random)
        {
            foreach (Vector2Int size in SiteSize.DownFrom(SiteSize.Roll(_minSize, _maxSize, random), _minSize))
            {
                RectInt outline = site.Middle(size);
                if (!site.IsFlatAndClear(outline)) continue;

                int standing = _decay.StandWalls(site.Structure, Sides(outline), random) + _decay.StandStumps(site.Structure, outline, random);
                site.AddBuilt(outline);
                return standing > 0;
            }
            return false;
        }

        // Each side of the outline, its edges in order: the tile inside and the one beyond.
        private static IEnumerable<IReadOnlyList<(Vector2Int, Vector2Int)>> Sides(RectInt outline)
        {
            yield return Side(outline.min, Vector2Int.right, Vector2Int.down, outline.width);
            yield return Side(new Vector2Int(outline.xMin, outline.yMax - 1), Vector2Int.right, Vector2Int.up, outline.width);
            yield return Side(outline.min, Vector2Int.up, Vector2Int.left, outline.height);
            yield return Side(new Vector2Int(outline.xMax - 1, outline.yMin), Vector2Int.up, Vector2Int.right, outline.height);
        }

        private static IReadOnlyList<(Vector2Int, Vector2Int)> Side(Vector2Int start, Vector2Int along, Vector2Int outward, int length)
        {
            var edges = new (Vector2Int, Vector2Int)[length];
            for (int i = 0; i < length; i++) edges[i] = (start + along * i, start + along * i + outward);
            return edges;
        }
    }
}
