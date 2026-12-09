using UnityEngine;

namespace CGD.Level
{
    // The light a prop gives off when its world is lit by its props (AtmosphereProfile › Lit By
    // Props): a street lamp's glow, a candle's flame, a fire in a barrel. Unlit as placed;
    // PracticalLights switches it on in the rooms of such a world, so the same lamp stands dark
    // in a TECH promenade and lights a VOID street. A point light without shadows, kept small so
    // a room can hold many; with Flicker it wavers like a flame. With a Spot Angle it is a spot
    // shining straight down from its offset instead (a shaft of light falling from above).
    public class PracticalLight : MonoBehaviour
    {
        [Tooltip("Where the light hangs, in the prop's own space (a lamp's head, a candle's flame)")]
        [SerializeField] private Vector3 _offset = new(0f, 1f, 0f);
        [SerializeField] private Color _color = new(1f, 0.78f, 0.5f);
        [SerializeField, Min(0f)] private float _intensity = 2f;
        [Tooltip("Metres the light reaches")]
        [SerializeField, Min(0.1f)] private float _range = 6f;
        [Tooltip("How much it wavers, as a share of its intensity: 0 steady (a lamp), 0.3 a flame")]
        [SerializeField, Range(0f, 1f)] private float _flicker;
        [Tooltip("Degrees across the cone of a spot shining straight down; 0 = a point light shining all round")]
        [SerializeField, Range(0f, 179f)] private float _spotAngle;

        private Light _light;
        private float _phase;

        public bool IsOn => _light != null;

        private void Awake() => enabled = false;

        public void SwitchOn()
        {
            if (_light != null) return;

            var go = new GameObject("Practical Light");
            go.transform.SetParent(transform, false);
            go.transform.localPosition = _offset;
            _light = go.AddComponent<Light>();
            _light.type      = _spotAngle > 0f ? LightType.Spot : LightType.Point;
            if (_spotAngle > 0f)
            {
                go.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                _light.spotAngle = _spotAngle;
            }
            _light.color     = _color;
            _light.intensity = _intensity;
            _light.range     = _range;
            _light.shadows   = LightShadows.None;
            // Each flame wavers on its own.
            _phase  = Mathf.Abs(transform.position.x * 3.1f + transform.position.z * 1.7f) % 100f;
            enabled = _flicker > 0f;
        }

        // Off while its room is out of sight (RoomCuller), back on when it can be seen again.
        public void SetShown(bool shown)
        {
            if (_light == null) return;
            _light.enabled = shown;
            enabled = shown && _flicker > 0f;
        }

        private void Update()
        {
            float wave = Mathf.PerlinNoise(_phase, Time.time * 6f) * 2f - 1f;
            _light.intensity = _intensity * (1f + wave * _flicker);
        }
    }
}
