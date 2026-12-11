using UnityEngine;

namespace CGD.Level
{
    // What a faction's light looks like in the rooms it holds: downlights from the ceiling, each
    // throwing a pool on the floor. How much of the floor they light is the design's Light leaning
    // (FactionLeanings: High 60%, Medium 30%, Low 10%), so this only says how the light falls:
    // an even grid of soft, warm pools, dappled patches, or a few hard cold pools in the dark.
    // A share of the lights can be faulty: steady, then stuttering and cutting out now and then
    // (LightFault). Purely a look: nothing in the game reads how lit a tile is. A faction design
    // names its profile (FactionDesign › Lighting).
    [CreateAssetMenu(fileName = "RoomLightingProfile", menuName = "CGD/Level/Room Lighting Profile")]
    public class RoomLightingProfile : ScriptableObject
    {
        [Header("Placement")]
        [Tooltip("Even: spread as evenly as the floor allows, an ordered grid. Scattered: wherever they fall, a pool's width apart")]
        [SerializeField] private RoomLightArrangement _arrangement = RoomLightArrangement.Even;
        [Tooltip("Tiles from a pool's centre to its edge on the floor. With the Light leaning's share this sets how many lights a room gets")]
        [SerializeField, Range(0.5f, 4f)] private float _poolRadius = 1.5f;
        [Tooltip("Metres under the top of the room's walls that the lights hang")]
        [SerializeField, Range(0f, 2f)] private float _hangBelowCeiling = 0.4f;

        [Header("Look")]
        [SerializeField] private Color _color = new(1f, 0.95f, 0.85f);
        [Tooltip("Each light's intensity for a 4 m drop to the floor; higher or lower ones are scaled to throw the same brightness on the floor")]
        [SerializeField, Min(0f)] private float _intensity = 10f;
        [Tooltip("How much each light's intensity varies, either way, as a share of it: 0 keeps every pool alike, 0.5 lets them flicker between half and one and a half")]
        [SerializeField, Range(0f, 0.8f)] private float _intensityVariation;
        [Tooltip("How soft a pool's edge is: 0 is a hard spotlight circle, 1 fades from the centre out")]
        [SerializeField, Range(0f, 1f)] private float _edgeSoftness = 0.6f;
        [Tooltip("Hard shadows from each light: what stands in a pool throws a shadow across it. Costs more; keep it for few lights")]
        [SerializeField] private bool _shadows;

        [Header("Faults")]
        [Tooltip("The chance each light is faulty: steady, then it stutters and now and then cuts out for a moment. 0 = every light steady")]
        [SerializeField, Range(0f, 1f)] private float _faultyShare;
        [Tooltip("Seconds a faulty light stays steady between faults, shortest and longest")]
        [SerializeField] private Vector2 _steadyBetweenFaults = new(4f, 12f);

        public RoomLightArrangement Arrangement => _arrangement;
        public float PoolRadius         => _poolRadius;
        public float HangBelowCeiling   => _hangBelowCeiling;
        public Color Color              => _color;
        public float Intensity          => _intensity;
        public float IntensityVariation => _intensityVariation;
        public float EdgeSoftness       => _edgeSoftness;
        public bool  Shadows            => _shadows;
        public float FaultyShare        => _faultyShare;
        public float MinSteady          => Mathf.Min(_steadyBetweenFaults.x, _steadyBetweenFaults.y);
        public float MaxSteady          => Mathf.Max(_steadyBetweenFaults.x, _steadyBetweenFaults.y);
    }
}
