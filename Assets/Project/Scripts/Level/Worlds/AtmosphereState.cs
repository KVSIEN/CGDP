using UnityEngine;

namespace CGD.Level
{
    // The render settings an atmosphere sets, as values that can be blended: fog, ambient
    // strength, and the sun's strength and colour. No fog is fog pushed out of sight, so blending
    // into or out of a foggy world draws it in or lifts it rather than switching it at once.
    public readonly struct AtmosphereState
    {
        // Fog this far off hides nothing a level holds.
        public const float NoFogDistance = 5000f;

        public AtmosphereState(Color fogColor, float fogStart, float fogEnd, float ambient, float sun, Color sunColor)
        {
            FogColor = fogColor;
            FogStart = fogStart;
            FogEnd   = fogEnd;
            Ambient  = ambient;
            Sun      = sun;
            SunColor = sunColor;
        }

        public Color FogColor { get; }
        public float FogStart { get; }
        public float FogEnd   { get; }
        public float Ambient  { get; }
        public float Sun      { get; }
        public Color SunColor { get; }

        public bool HasFog => FogEnd < NoFogDistance;

        // The scene as it is now: its linear fog if on, its ambient strength and its sun.
        public static AtmosphereState Capture(Light sun) => new(
            RenderSettings.fogColor,
            RenderSettings.fog ? RenderSettings.fogStartDistance : NoFogDistance,
            RenderSettings.fog ? RenderSettings.fogEndDistance : NoFogDistance,
            RenderSettings.ambientIntensity,
            sun != null ? sun.intensity : 0f,
            sun != null ? sun.color : Color.white);

        // `profile` laid over `scene`: its strengths are shares of the scene's, and without fog of
        // its own the scene's fog stays.
        public static AtmosphereState Of(AtmosphereProfile profile, AtmosphereState scene)
        {
            if (profile == null) return scene;
            return new AtmosphereState(
                profile.Fog ? profile.FogColor : scene.FogColor,
                profile.Fog ? profile.FogStart : scene.FogStart,
                profile.Fog ? profile.FogEnd : scene.FogEnd,
                scene.Ambient * profile.Ambient,
                scene.Sun * profile.Sun,
                scene.SunColor * profile.SunTint);
        }

        // Fog colour moves only while one end has fog, so fog drawing in arrives in its own colour.
        public static AtmosphereState Lerp(AtmosphereState from, AtmosphereState to, float t)
        {
            t = Mathf.Clamp01(t);
            Color fog = !from.HasFog ? to.FogColor : !to.HasFog ? from.FogColor : Color.Lerp(from.FogColor, to.FogColor, t);
            return new AtmosphereState(fog,
                Mathf.Lerp(from.FogStart, to.FogStart, t), Mathf.Lerp(from.FogEnd, to.FogEnd, t),
                Mathf.Lerp(from.Ambient, to.Ambient, t),
                Mathf.Lerp(from.Sun, to.Sun, t), Color.Lerp(from.SunColor, to.SunColor, t));
        }

        public bool Approximately(AtmosphereState other) =>
            Mathf.Approximately(FogStart, other.FogStart) && Mathf.Approximately(FogEnd, other.FogEnd)
            && Mathf.Approximately(Ambient, other.Ambient) && Mathf.Approximately(Sun, other.Sun)
            && FogColor == other.FogColor && SunColor == other.SunColor;

        // Sets the render settings (linear fog) and the sun.
        public void Apply(Light sun)
        {
            RenderSettings.fog = HasFog;
            if (HasFog)
            {
                RenderSettings.fogMode          = FogMode.Linear;
                RenderSettings.fogColor         = FogColor;
                RenderSettings.fogStartDistance = FogStart;
                RenderSettings.fogEndDistance   = FogEnd;
            }
            RenderSettings.ambientIntensity = Ambient;
            if (sun == null) return;
            sun.intensity = Sun;
            sun.color     = SunColor;
        }
    }
}
