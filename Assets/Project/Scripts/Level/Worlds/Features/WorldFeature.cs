using CGD.Core;
using UnityEngine;

namespace CGD.Level
{
    // One element a world is made of, built onto one of its sites (WorldSite): a cottage, a keep,
    // a hamlet, ruins, a camp on BIO's highlands. Each builds through the site's parts, so
    // buildings keep apart and the room stays whole whichever world it stands in. A feature that
    // can host (CanHost) can give the room's own place a building of its own on the site.
    //
    // Documentation/Plans/world_features.md: features are being widened to every world's sites
    // (lots, alleys, terraces, chambers), composed (a castle), ruined and run along a route.
    public abstract class WorldFeature : ScriptableObject
    {
        [Tooltip("Shown in the Room Lab's spaces for what it builds")]
        [SerializeField] private string _displayName = "Site";

        public string DisplayName => _displayName;

        // Whether it can build the room's place as one of its own (TryBuild with a place).
        public virtual bool CanHost => false;

        // Builds on the site; with `place` (only when CanHost), the place too. True when the
        // place was built, or, without one, when anything was.
        public abstract bool TryBuild(WorldSite site, HostedPlace? place, RandomStream random);
    }
}
