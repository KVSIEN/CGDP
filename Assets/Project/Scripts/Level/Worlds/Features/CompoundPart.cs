using System;
using UnityEngine;

namespace CGD.Level
{
    // One part of a compound (CompoundFeature): a feature built at an anchor on its outline.
    [Serializable]
    public class CompoundPart
    {
        public WorldFeature Feature;
        public SiteAnchor Anchor;
        [Tooltip("How many of the anchor's spots get one (Corners has four); 0 = every one")]
        [Min(0)] public int Most;
    }
}
