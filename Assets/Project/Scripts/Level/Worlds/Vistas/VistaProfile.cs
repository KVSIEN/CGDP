using System.Collections.Generic;
using UnityEngine;

namespace CGD.Level
{
    // What lies beyond the open-air rooms of one of a reality's worlds (Atmosphere Profile › Vista):
    // a sea reaching to the horizon, up to MaxLayers rings of silhouettes (far coasts, islands, sea
    // stacks: VistaLayer), and the haze that thickens over them with distance. None of it is
    // geometry: the sky dome's shader (CGD/Level/Sky Vista) traces each view ray out to the sea and
    // the layers, so the room looks far bigger than it is and every layer moves as something that
    // far away would (see GDD › Rooms Bigger Than the Ship).
    //
    // Seamless by construction: the layers are centred on the level and the sea lies at one height
    // per deck, so every dome of a world shows one continuous view, across rooms and areas alike;
    // the haze defaults to the sky's horizon colour, so sea and sky meet without a line.
    [CreateAssetMenu(fileName = "VistaProfile", menuName = "CGD/Level/Vista Profile")]
    public class VistaProfile : ScriptableObject
    {
        // The layer slots the sky vista shader has.
        public const int MaxLayers = 3;

        [Header("Haze")]
        [Tooltip("Metres over which the haze hides half of what is behind it; the farther, the clearer the view")]
        [SerializeField, Min(10f)] private float _hazeDistance = 900f;
        [Tooltip("Haze in the sky's own horizon colour, so the sea and the far layers fade into the sky without a line. Off = the colour below")]
        [SerializeField] private bool _hazeFromSky = true;
        [SerializeField] private Color _hazeColor = new(0.78f, 0.86f, 0.92f);

        [Header("Sea")]
        [Tooltip("A sea out to the horizon. Off = below the layers there is only sky")]
        [SerializeField] private bool _sea = true;
        [Tooltip("Metres from the deck's floor to the sea: below 0 lies beneath the rooms, as seen from a cliff")]
        [SerializeField] private float _seaLevel = -12f;
        [Tooltip("The water looked down into")]
        [SerializeField] private Color _seaColor = new(0.11f, 0.24f, 0.3f);
        [Tooltip("The sky the water reflects at a glancing angle, toward the horizon")]
        [SerializeField] private Color _seaShine = new(0.62f, 0.74f, 0.82f);
        [Tooltip("Optional — a grey tileable texture rippling the water. Empty = generated ripples")]
        [SerializeField] private Texture2D _waves;
        [Tooltip("Metres across one tile of the ripples")]
        [SerializeField, Min(0.5f)] private float _waveScale = 24f;
        [Tooltip("Metres a second the ripples drift")]
        [SerializeField, Min(0f)] private float _waveSpeed = 1.2f;
        [Tooltip("How much the ripples lighten and darken the water")]
        [SerializeField, Range(0f, 1f)] private float _waveStrength = 0.25f;

        [Header("Layers")]
        [Tooltip("Rings of silhouettes beyond the rooms, in any order (drawn far to near). At most three are drawn: the nearest")]
        [SerializeField] private VistaLayer[] _layers = { new() };

        public float     HazeDistance => Mathf.Max(10f, _hazeDistance);
        public bool      HazeFromSky  => _hazeFromSky;
        public Color     HazeColor    => _hazeColor;
        public bool      Sea          => _sea;
        public float     SeaLevel     => _seaLevel;
        public Color     SeaColor     => _seaColor;
        public Color     SeaShine     => _seaShine;
        public Texture2D Waves        => _waves;
        public float     WaveScale    => Mathf.Max(0.5f, _waveScale);
        public float     WaveSpeed    => _waveSpeed;
        public float     WaveStrength => _waveStrength;

        // The layers drawn, nearest first.
        public List<VistaLayer> DrawnLayers() => VistaLayer.Drawn(_layers, MaxLayers);

        // The haze over a sky whose horizon is `skyHorizon`.
        public Color HazeOver(Color skyHorizon) => _hazeFromSky ? skyHorizon : _hazeColor;
    }
}
