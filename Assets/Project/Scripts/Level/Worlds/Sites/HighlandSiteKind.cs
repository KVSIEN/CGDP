using CGD.Core;
using UnityEngine;

namespace CGD.Level
{
    // What stands on one of a highland's sites (HighlandStructureRule): a cottage, a keep, a
    // hamlet, ruins, a camp. Each kind builds onto the site's flat ground through HighlandSite, so
    // buildings keep apart and the room stays whole. A kind that can host (CanHost) can give the
    // room's own place a building of its own on the site.
    public abstract class HighlandSiteKind : ScriptableObject
    {
        [Tooltip("Shown in the Room Lab's spaces for what it builds")]
        [SerializeField] private string _displayName = "Site";

        public string DisplayName => _displayName;

        // Whether it can build the room's place as one of its own (TryBuild with a place).
        public virtual bool CanHost => false;

        // Builds on the site; with `place` (only when CanHost), the place too. True when the
        // place was built, or, without one, when anything was.
        public abstract bool TryBuild(HighlandSite site, HostedPlace? place, RandomStream random);
    }
}
