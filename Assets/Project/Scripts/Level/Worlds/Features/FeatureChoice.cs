using System;
using UnityEngine;

namespace CGD.Level
{
    // A feature a world's sites of one kind may be built as, and how often (FeatureSet › Slots).
    [Serializable]
    public class FeatureChoice
    {
        public WorldFeature Feature;
        [Min(0f)] public float Weight = 1f;
    }
}
