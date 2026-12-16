using System.Collections.Generic;
using UnityEngine;

namespace CGD.CameraCulling
{
    // How far a camera sees, for CameraCuller. Frustum culling itself is always on (the engine
    // skips whatever is outside the view); these limits cut what is inside it but too far or too
    // small to matter. Defaults leave the camera as it is authored.
    [CreateAssetMenu(fileName = "CameraCullingSettings", menuName = "CGD/Camera/Camera Culling Settings")]
    public class CameraCullingSettings : ScriptableObject
    {
        public const int LayerCount = 32;

        [Header("Distance")]
        [Tooltip("Far clip plane, metres: nothing farther is drawn. Keep it past the fog's end or the sky dome")]
        [SerializeField, Min(1f)] private float _viewDistance = 1000f;
        [Tooltip("Own view distances for small or detail layers (grass, clutter, particles): they drop out long before the rest of the view does")]
        [SerializeField] private LayerCullDistance[] _layerDistances = System.Array.Empty<LayerCullDistance>();
        [Tooltip("Measure layer distances from the camera in a sphere (cheaper, and turning the view never pops things in) instead of along the view plane")]
        [SerializeField] private bool _sphericalLayerDistances = true;

        [Header("Occlusion")]
        [Tooltip("The engine's baked occlusion culling (Window › Rendering › Occlusion Culling). Does nothing without baked data, which generated levels never have: they use RoomCuller and the GPU occlusion of the render pipeline asset (GPU Resident Drawer) instead")]
        [SerializeField] private bool _bakedOcclusion = true;

        public float ViewDistance => _viewDistance;
        public IReadOnlyList<LayerCullDistance> LayerDistances => _layerDistances;
        public bool SphericalLayerDistances => _sphericalLayerDistances;
        public bool BakedOcclusion => _bakedOcclusion;

        // Fills `distances` (one per layer, as Camera.layerCullDistances wants it); layers not
        // listed get 0, which means no limit of their own.
        public void WriteLayerDistances(float[] distances)
        {
            System.Array.Clear(distances, 0, distances.Length);
            foreach (LayerCullDistance own in _layerDistances)
                if (own.Layer >= 0 && own.Layer < distances.Length) distances[own.Layer] = Mathf.Max(0f, own.Distance);
        }
    }
}
