using System;
using UnityEngine;

namespace CGD.Level
{
    // A feature a world's sites may be built as, and how often (HighlandStructureRule › Features).
    [Serializable]
    public class FeatureChoice
    {
        public WorldFeature Feature;
        [Min(0f)] public float Weight = 1f;
    }
}
