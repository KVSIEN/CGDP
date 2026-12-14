using System;
using CGD.Core;
using UnityEngine;

namespace CGD.Level
{
    // A hamlet: a few small buildings round an open green in the middle of the site, their doors
    // onto it. As a host, the room's place is one of them, a little larger, put up first.
    [CreateAssetMenu(fileName = "HamletFeature", menuName = "CGD/Level/Worlds/Features/Hamlet")]
    public class HamletFeature : WorldFeature
    {
        [Tooltip("What the hamlet's buildings are, each picked by weight")]
        [SerializeField] private PavilionKind[] _buildings = Array.Empty<PavilionKind>();
        [Tooltip("Buildings besides the place's")]
        [SerializeField] private IntRange _count = new(2, 3);
        [Tooltip("Smallest and largest inside, in tiles, of the building that holds the room's own place")]
        [SerializeField] private Vector2Int _hostMinSize = new(3, 3);
        [SerializeField] private Vector2Int _hostMaxSize = new(4, 4);

        public override bool CanHost => true;

        public override bool TryBuild(WorldSite site, HostedPlace? place, RandomStream random)
        {
            bool hosting = place.HasValue && place.Value.Function != null;
            if (hosting && !site.TryBuildingRound(place.Value.Function, place.Value.Layout, null, _hostMinSize, _hostMaxSize, random)) return false;

            int built = 0, wanted = _count.Evaluate(random);
            for (int i = 0; i < wanted && _buildings.Length > 0; i++)
            {
                PavilionKind kind = random.PickWeighted(_buildings, k => k != null && k.Function != null ? k.Weight : 0f);
                if (kind != null && kind.Function != null && site.TryBuildingRound(kind.Function, null, kind.Name, kind.MinSize, kind.MaxSize, random)) built++;
            }
            return hosting || built > 0;
        }
    }
}
