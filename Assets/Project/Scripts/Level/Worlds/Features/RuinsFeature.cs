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

                int standing = _decay.StandWalls(site.Structure, SiteOutline.Sides(outline), random) + _decay.StandStumps(site.Structure, outline, random);
                site.AddBuilt(outline);
                return standing > 0;
            }
            return false;
        }
    }
}
