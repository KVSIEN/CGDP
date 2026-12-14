using UnityEngine;

namespace CGD.Level
{
    // How the air and light of one of a reality's worlds feel (WorldForm › Atmosphere): fog that
    // closes the view, how strong the sun and the ambient light are, the colours of its sky, and
    // whether the things standing in its rooms (street lamps, candles, fires) are the light. The
    // AtmosphereDirector blends to it as the player walks into a room of the form, and back to the
    // scene's own on leaving for a room without one. Strengths are shares of the scene's own, so
    // a profile reads the same whatever the scene is lit with. Its Vista is what the sky domes over
    // its open-air rooms show beyond them (VistaProfile); its Wind sways the grass in it.
    [CreateAssetMenu(fileName = "AtmosphereProfile", menuName = "CGD/Level/Atmosphere Profile")]
    public class AtmosphereProfile : ScriptableObject
    {
        [Header("Fog")]
        [Tooltip("Fog that thickens with distance. Off = the scene's own fog")]
        [SerializeField] private bool _fog;
        [SerializeField] private Color _fogColor = new(0.55f, 0.6f, 0.68f);
        [Tooltip("Metres from the camera where the fog starts")]
        [SerializeField, Min(0f)] private float _fogStart = 5f;
        [Tooltip("Metres from the camera where nothing shows through it")]
        [SerializeField, Min(0.1f)] private float _fogEnd = 60f;

        [Header("Light")]
        [Tooltip("The scene's ambient light times this: low for a dark world")]
        [SerializeField, Range(0f, 2f)] private float _ambient = 1f;
        [Tooltip("The scene's sun times this. 0 = no sun at all")]
        [SerializeField, Range(0f, 2f)] private float _sun = 1f;
        [Tooltip("Multiplies the sun's colour (white = unchanged)")]
        [SerializeField] private Color _sunTint = Color.white;
        [Tooltip("Lamps, candles, fires and other props with a Practical Light give light in this world's rooms. Off = they stand unlit")]
        [SerializeField] private bool _litByProps;

        [Header("Sky")]
        [Tooltip("Colour the sky domes over this world's open-air rooms (a town square, a park) with the two colours below. Off = the build settings' sky")]
        [SerializeField] private bool _ownSky;
        [SerializeField] private Color _skyHorizon = new(0.78f, 0.89f, 1f);
        [SerializeField] private Color _skyZenith  = new(0.27f, 0.52f, 0.92f);
        [Tooltip("Share of the dome's height, up from its rim, that breaks into shards showing the hull behind (SkyRimPattern): the sky giving the ship away. 0 = whole")]
        [SerializeField, Range(0f, 0.5f)] private float _rimFracture;
        [Tooltip("The hull plating where shards have fallen")]
        [SerializeField] private Color _hullColor = new(0.17f, 0.18f, 0.2f);
        [Tooltip("The light in the seams between shards")]
        [SerializeField] private Color _seamColor = new(0.75f, 0.92f, 1f);
        [Tooltip("Optional — what the sky domes show beyond the room, in front of the sky: a sea and far coasts or hills (Level Build Settings › Sky Vista Material draws it). Empty = sky alone")]
        [SerializeField] private VistaProfile _vista;

        [Header("Wind")]
        [Tooltip("Optional — the wind that sways its grass and leaves (anything drawn with the CGD/Level/Scatter shader). Empty = still air")]
        [SerializeField] private WindProfile _wind;

        public bool  Fog       => _fog;
        public Color FogColor  => _fogColor;
        public float FogStart  => _fogStart;
        public float FogEnd    => Mathf.Max(_fogEnd, _fogStart + 0.1f);
        public float Ambient   => _ambient;
        public float Sun       => _sun;
        public Color SunTint   => _sunTint;
        public bool  LitByProps => _litByProps;
        public bool  OwnSky    => _ownSky;
        public Color SkyHorizon => _skyHorizon;
        public Color SkyZenith  => _skyZenith;
        public float RimFracture => _rimFracture;
        public Color HullColor  => _hullColor;
        public Color SeamColor  => _seamColor;
        public VistaProfile Vista => _vista;
        public WindProfile Wind   => _wind;
    }
}
