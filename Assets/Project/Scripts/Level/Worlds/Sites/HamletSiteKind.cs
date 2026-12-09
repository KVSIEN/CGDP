using System;
using CGD.Core;
using UnityEngine;

namespace CGD.Level
{
    // A hamlet: a few small buildings round an open green in the middle of the site, their doors
    // onto it. As a host, the room's place is one of them, a little larger, put up first.
    [CreateAssetMenu(fileName = "HamletSiteKind", menuName = "CGD/Level/Worlds/Sites/Hamlet")]
    public class HamletSiteKind : HighlandSiteKind
    {
        [Tooltip("What the hamlet's buildings are, each picked by weight")]
        [SerializeField] private PavilionKind[] _buildings = Array.Empty<PavilionKind>();
        [Tooltip("Buildings besides the place's")]
        [SerializeField] private IntRange _count = new(2, 3);
        [Tooltip("Smallest and largest inside, in tiles, of the building that holds the room's own place")]
        [SerializeField] private Vector2Int _hostMinSize = new(3, 3);
        [SerializeField] private Vector2Int _hostMaxSize = new(4, 4);

        public override bool CanHost => true;

        public override bool TryBuild(HighlandSite site, HostedPlace? place, RandomStream random)
        {
            bool hosting = place.HasValue && place.Value.Function != null;
            if (hosting && !TryPut(site, place.Value.Function, place.Value.Layout, null, _hostMinSize, _hostMaxSize, random)) return false;

            int built = 0, wanted = _count.Evaluate(random);
            for (int i = 0; i < wanted && _buildings.Length > 0; i++)
            {
                PavilionKind kind = random.PickWeighted(_buildings, k => k != null && k.Function != null ? k.Weight : 0f);
                if (kind != null && kind.Function != null && TryPut(site, kind.Function, null, kind.Name, kind.MinSize, kind.MaxSize, random)) built++;
            }
            return hosting || built > 0;
        }

        // One building as large as it rolls or smaller, on the free spot nearest the green that
        // leaves the green itself (the site's centre) open, its door toward the green.
        private static bool TryPut(HighlandSite site, RoomFunction function, RoomLayout layout, string name, Vector2Int minSize, Vector2Int maxSize,
                                   RandomStream random)
        {
            var min = Vector2Int.Max(Vector2Int.one * BuildingPlan.MinRoomTiles, minSize);
            var max = Vector2Int.Max(min, maxSize);
            var size = new Vector2Int(random.Range(min.x, max.x + 1), random.Range(min.y, max.y + 1));
            Vector2 green = site.Centre + Vector2.one * 0.5f;
            for (; size.x >= min.x && size.y >= min.y; size -= Vector2Int.one)
                foreach (RectInt spot in site.SpotsFor(size))
                    if (!spot.Contains(site.Centre) && site.TryBuilding(spot, function, layout, name, green)) return true;
            return false;
        }
    }
}
