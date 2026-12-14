using UnityEngine;

namespace CGD.Level
{
    // The wind in one of a reality's worlds (Atmosphere Profile › Wind), from a soft breeze to a
    // storm: Intensity slides between the two ends, so one profile covers its calm and its worst
    // weather, and Weather Swing lets it wander up and down from there over a run (a breeze
    // building to a blow and dying away again, minutes apart). Sways everything drawn with the
    // CGD/Level/Scatter shader (WindDriver sets it); nothing else reads it, so the weather is
    // live rather than seeded.
    // Read every frame, so changes in play mode show at once.
    [CreateAssetMenu(fileName = "WindProfile", menuName = "CGD/Level/Worlds/Wind")]
    public class WindProfile : ScriptableObject
    {
        [Tooltip("Degrees round from +Z (north) the wind blows toward, clockwise seen from above")]
        [SerializeField, Range(0f, 360f)] private float _direction = 45f;
        [Tooltip("0 = its breeze, 1 = its storm")]
        [SerializeField, Range(0f, 1f)] private float _intensity = 0.2f;
        [Tooltip("How far the intensity wanders up and down from its own over time (0 = steady)")]
        [SerializeField, Range(0f, 1f)] private float _weatherSwing;
        [Tooltip("Minutes the weather takes to rise and fall again, roughly")]
        [SerializeField, Min(0.1f)] private float _weatherMinutes = 4f;
        [Tooltip("Metres across a gust: small for a choppy, restless field, large for slow rolling waves")]
        [SerializeField, Min(0.5f)] private float _gustSize = 8f;
        [SerializeField] private WindStrength _breeze = new(0.04f, 0.12f, 2f, 0.2f);
        [SerializeField] private WindStrength _storm  = new(0.35f, 0.45f, 9f, 1f);

        public float Intensity => _intensity;

        public WindState State => StateAt(_intensity);

        // The wind `seconds` into the scene, its intensity moved by the weather.
        public WindState StateAtTime(float seconds) => StateAt(IntensityAt(seconds));

        public float IntensityAt(float seconds)
        {
            if (_weatherSwing <= 0f) return _intensity;
            // Smooth noise along one line, at a row of its own per profile so worlds' weather differ.
            float swing = Mathf.PerlinNoise(seconds / (_weatherMinutes * 60f), (GetInstanceID() & 0xff) * 0.37f) * 2f - 1f;
            return Mathf.Clamp01(_intensity + _weatherSwing * swing);
        }

        public WindState StateAt(float intensity)
        {
            float radians = _direction * Mathf.Deg2Rad;
            return new WindState(new Vector2(Mathf.Sin(radians), Mathf.Cos(radians)),
                WindStrength.Lerp(_breeze, _storm, Mathf.Clamp01(intensity)), _gustSize);
        }
    }
}
