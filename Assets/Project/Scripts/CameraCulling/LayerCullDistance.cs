using System;
using UnityEngine;

namespace CGD.CameraCulling
{
    // One layer's own view distance: what is on it stops being drawn beyond `Distance` metres,
    // however far the camera sees otherwise (Camera.layerCullDistances).
    [Serializable]
    public struct LayerCullDistance
    {
        [Tooltip("Layer index (Project Settings › Tags and Layers)")]
        [Range(0, 31)] public int Layer;
        [Tooltip("Metres from the camera; 0 = no limit of its own")]
        [Min(0f)] public float Distance;
    }
}
