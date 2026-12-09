using CGD.Core;
using UnityEngine;

namespace CGD.Level
{
    // A keep: a walled, roofed building of several rooms off a hall (a BuildingPlan, as BIO's castle
    // halls), standing on the middle of the site with its door toward the way in. As a host, the
    // room's place takes the room across the far end of its hall (BuildingHosting).
    [CreateAssetMenu(fileName = "KeepSiteKind", menuName = "CGD/Level/Worlds/Sites/Keep")]
    public class KeepSiteKind : HighlandSiteKind
    {
        [SerializeField] private BuildingPlan _plan;
        [Tooltip("Smallest and largest outside, in tiles; tried from as large as it rolls down to the least")]
        [SerializeField] private Vector2Int _minSize = new(6, 6);
        [SerializeField] private Vector2Int _maxSize = new(7, 7);

        public override bool CanHost => _plan != null;

        public override bool TryBuild(HighlandSite site, HostedPlace? place, RandomStream random)
        {
            if (_plan == null) return false;

            var planner = new BuildingLayoutPlanner(_plan);
            var size = new Vector2Int(random.Range(_minSize.x, _maxSize.x + 1), random.Range(_minSize.y, _maxSize.y + 1));
            for (; size.x >= _minSize.x && size.y >= _minSize.y; size -= Vector2Int.one)
            {
                RectInt spot = site.Middle(size);
                if (!site.IsFlatAndClear(spot)) continue;
                foreach (Vector2Int front in SiteBuilding.FrontsToward(spot, site.WayIn))
                {
                    BuildingBlueprint blueprint = planner.Plan(spot, front, random);
                    if (blueprint == null || !SiteBuilding.OpensOntoItsLevel(site.Structure, spot, blueprint)) continue;
                    if (place.HasValue && place.Value.Function != null && !BuildingHosting.TryHostInBackRoom(blueprint, place.Value)) continue;
                    if (!BuildingBlueprintWriter.Write(site.Structure, blueprint, shell: true, keepRoutesOpen: false)) continue;
                    site.AddBuilt(spot);
                    return true;
                }
            }
            return false;
        }
    }
}
