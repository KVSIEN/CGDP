using System;
using UnityEngine;

namespace CGD.Level
{
    // One kind of piece a cluster (ClusterFeature) stands round its centre, picked by weight.
    [Serializable]
    public class ClusterPiece
    {
        public GameObject Prefab;
        [Tooltip("Metres tall, for sight over it and cover behind it (low cover 0.9–1.2 m, high from 2.2 m)")]
        [Min(0f)] public float Height = 1f;
        [Min(0f)] public float Weight = 1f;
        [Tooltip("Walked through rather than stood on (long grass): laid on open floor without taking it, kept clear of furniture, never cover")]
        public bool WalkThrough;
    }
}
