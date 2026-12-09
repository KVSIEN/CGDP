using System;
using CGD.Algorithms;
using UnityEngine;

namespace CGD.Level
{
    // How a highland's ground is shaped (HighlandHeights), in floor levels (1 m each) and tiles.
    // What matters most is the balance between the large and the small bumps, so it is all here.
    [Serializable]
    public class HighlandShape
    {
        [Header("Hills")]
        [Tooltip("Levels the rolling hills rise at most")]
        [Min(0f)] public float HillHeight = 2.5f;
        [Tooltip("Tiles across a hill: larger is broader, gentler land")]
        [Min(1f)] public float HillSize = 9f;
        [Tooltip("Layers of smaller bumps on the hills")]
        [Range(1, 6)] public int Octaves = 4;

        [Header("Mountains")]
        [Tooltip("Levels the ring of mountains along the room's edge rises at most, ridges included")]
        [Min(0f)] public float MountainHeight = 7f;
        [Tooltip("Tiles in from the edge the mountains reach; past it the land is hills alone")]
        [Min(1f)] public float MountainReach = 5f;
        [Tooltip("Tiles across a ridge")]
        [Min(1f)] public float RidgeSize = 6f;

        [Header("Weathering")]
        [Tooltip("Tiles the noise is pushed about by another noise, so nothing looks like plain noise")]
        [Min(0f)] public float Warp = 2.5f;
        [Tooltip("Passes of thermal erosion: soft slopes under the ridges")]
        [Range(0, 20)] public int ErosionPasses = 6;
        [Tooltip("Levels a tile may stand over its neighbour before its ground slides down")]
        [Min(0.1f)] public float Talus = 0.8f;

        [Header("Detail")]
        [Tooltip("Levels the fine bumps between tile middles rise and fall, before rain carves them")]
        [Min(0f)] public float DetailHeight = 0.35f;
        [Tooltip("Tiles across a fine bump")]
        [Min(0.25f)] public float DetailSize = 1.5f;
        [Tooltip("Metres the detail may lift or sink the ground off its smooth surface; under half a level, so no tile reads as another level")]
        [Range(0f, 0.49f)] public float MaxRelief = 0.45f;
        [Tooltip("Rain over the detail: droplets cutting gullies and leaving silt at their feet")]
        public HydraulicErosion.Settings Rain = HydraulicErosion.Settings.Default;
    }
}
