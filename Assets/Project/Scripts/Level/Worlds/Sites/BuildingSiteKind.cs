using System;
using CGD.Core;
using UnityEngine;

namespace CGD.Level
{
    // A site with one building on it (a cottage, a barn, a hunting lodge, a ruined chapel), picked
    // by weight from its kinds; as a host, one building of the host size furnished as the place.
    [CreateAssetMenu(fileName = "BuildingSiteKind", menuName = "CGD/Level/Worlds/Sites/Building")]
    public class BuildingSiteKind : HighlandSiteKind
    {
        [Tooltip("What may stand on the site, one picked by weight")]
        [SerializeField] private PavilionKind[] _buildings = Array.Empty<PavilionKind>();
        [Tooltip("Smallest and largest inside, in tiles, of the building that holds the room's own place")]
        [SerializeField] private Vector2Int _hostMinSize = new(4, 4);
        [SerializeField] private Vector2Int _hostMaxSize = new(5, 5);

        public override bool CanHost => true;

        public override bool TryBuild(HighlandSite site, HostedPlace? place, RandomStream random)
        {
            if (place.HasValue && place.Value.Function != null)
                return site.TryMiddleBuilding(place.Value.Function, place.Value.Layout, null, _hostMinSize, _hostMaxSize, random);

            PavilionKind kind = _buildings.Length > 0 ? random.PickWeighted(_buildings, k => k != null && k.Function != null ? k.Weight : 0f) : null;
            return kind != null && kind.Function != null && site.TryMiddleBuilding(kind.Function, null, kind.Name, kind.MinSize, kind.MaxSize, random);
        }
    }
}
