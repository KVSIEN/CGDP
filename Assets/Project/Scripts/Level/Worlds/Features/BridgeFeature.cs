using CGD.Core;
using UnityEngine;

namespace CGD.Level
{
    // A footbridge over a Crossing (a way's dip through a gully: a tile before the near bank, the
    // banks, the gully between, a tile past the far bank): a deck (Overpass) a level above the
    // banks, and so at least OverpassClearance over the gully, with a flight up onto it from each
    // bank. The way stays as it was underneath, still walked through the gully; the bridge is a
    // second way across, and high ground over it. A highland path's wooden bridge.
    [CreateAssetMenu(fileName = "BridgeFeature", menuName = "CGD/Level/Worlds/Features/Bridge")]
    public class BridgeFeature : WorldFeature
    {
        public override bool TryBuild(WorldSite site, HostedPlace? place, RandomStream random)
        {
            var path = site.Path;
            if (path.Count < 5) return false;
            int level = site.Structure.LevelOf(path[1]) + 1;
            return site.Structure.TryAddOverpass(new Overpass(level, path[1], path[path.Count - 2]));
        }
    }
}
