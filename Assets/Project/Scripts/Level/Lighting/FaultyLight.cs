using UnityEngine;

namespace CGD.Level
{
    // Plays a LightFault on one of a faction's ceiling lights (RoomLightBuilder adds it to the
    // lights its profile's Faults pick). Only the intensity changes: the light keeps its place.
    [RequireComponent(typeof(Light))]
    public class FaultyLight : MonoBehaviour
    {
        private Light _light;
        private LightFault _fault;
        private float _intensity;

        public void Begin(LightFault fault)
        {
            _light     = GetComponent<Light>();
            _fault     = fault;
            _intensity = _light.intensity;
        }

        private void Update()
        {
            if (_fault == null) return;
            _light.intensity = _intensity * _fault.Advance(Time.deltaTime);
        }
    }
}
