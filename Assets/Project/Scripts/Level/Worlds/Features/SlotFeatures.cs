using System;
using UnityEngine;

namespace CGD.Level
{
    // What a world builds on one kind of site (FeatureSet › Slots): its features by weight, how
    // often a site is left as it is, and how many of these sites a room builds on at most.
    [Serializable]
    public class SlotFeatures
    {
        public SiteSlot Slot;
        [Tooltip("What these sites are built as, one picked by weight for each")]
        public FeatureChoice[] Features = Array.Empty<FeatureChoice>();
        [Tooltip("Weight of leaving a site as it is (an open clearing, a bare lot), against the features' weights")]
        [Min(0f)] public float OpenWeight;
        [Tooltip("Most of these sites a room builds on; the rest are left as they are. 0 = every one")]
        [Min(0)] public int MostPerRoom;
    }
}
