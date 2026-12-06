using UnityEngine;

namespace CGD.CameraEffects
{
    public readonly struct CameraImpulse
    {
        public readonly Vector3 Position;
        public readonly float Radius; // how far away a camera still feels it
        public readonly float Trauma; // at the centre; fades out to Radius

        public CameraImpulse(Vector3 position, float radius, float trauma)
        {
            Position = position;
            Radius   = radius;
            Trauma   = trauma;
        }
    }
}
