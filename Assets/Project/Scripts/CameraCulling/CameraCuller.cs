using System;
using UnityEngine;

namespace CGD.CameraCulling
{
    // The one switch for the camera's culling. Enabled, it applies the camera's own limits
    // (CameraCullingSettings: how far it sees, how far each detail layer does) and announces it
    // through ActiveChanged, which is how the level's RoomCuller (rooms behind walls) follows it;
    // disabled, the camera goes back as it was and everything is drawn, so culling can be
    // compared on and off while profiling (/cull in the dev console, or this checkbox). The
    // render pipeline's GPU occlusion culling is a project setting and stays on either way.
    [RequireComponent(typeof(Camera))]
    [DisallowMultipleComponent]
    public class CameraCuller : MonoBehaviour
    {
        [SerializeField] private Camera _camera;
        [SerializeField] private CameraCullingSettings _settings;

        // True when culling turned on, false when it turned off.
        public event Action<bool> ActiveChanged;

        private float _farClip;
        private float[] _layerDistances;
        private bool _layerSpherical;
        private bool _bakedOcclusion;

        private void Reset() => _camera = GetComponent<Camera>();

        private void OnEnable()
        {
            Apply();
            ActiveChanged?.Invoke(true);
        }

        private void OnDisable()
        {
            Restore();
            ActiveChanged?.Invoke(false);
        }

        private void Apply()
        {
            if (_camera == null || _settings == null) return;

            _farClip        = _camera.farClipPlane;
            _layerDistances = _camera.layerCullDistances;
            _layerSpherical = _camera.layerCullSpherical;
            _bakedOcclusion = _camera.useOcclusionCulling;

            var distances = new float[CameraCullingSettings.LayerCount];
            _settings.WriteLayerDistances(distances);

            _camera.farClipPlane        = Mathf.Max(_settings.ViewDistance, _camera.nearClipPlane + 1f);
            _camera.layerCullDistances  = distances;
            _camera.layerCullSpherical  = _settings.SphericalLayerDistances;
            _camera.useOcclusionCulling = _settings.BakedOcclusion;
        }

        private void Restore()
        {
            if (_camera == null || _layerDistances == null) return;

            _camera.farClipPlane        = _farClip;
            _camera.layerCullDistances  = _layerDistances;
            _camera.layerCullSpherical  = _layerSpherical;
            _camera.useOcclusionCulling = _bakedOcclusion;
            _layerDistances = null;
        }
    }
}
