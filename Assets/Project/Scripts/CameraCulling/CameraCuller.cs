using UnityEngine;

namespace CGD.CameraCulling
{
    // The camera's own culling limits (CameraCullingSettings): how far it sees and how far each
    // detail layer does. Enabling the component applies them and disabling it puts the camera
    // back as it was, so culling can be compared on and off while profiling (/cull view in the
    // dev console). Together with RoomCuller (rooms behind walls) and the render pipeline's GPU
    // occlusion culling it is the whole of what keeps unseen things from being drawn.
    [RequireComponent(typeof(Camera))]
    [DisallowMultipleComponent]
    public class CameraCuller : MonoBehaviour
    {
        [SerializeField] private Camera _camera;
        [SerializeField] private CameraCullingSettings _settings;

        private float _farClip;
        private float[] _layerDistances;
        private bool _layerSpherical;
        private bool _bakedOcclusion;

        private void Reset() => _camera = GetComponent<Camera>();

        private void OnEnable()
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

        private void OnDisable()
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
