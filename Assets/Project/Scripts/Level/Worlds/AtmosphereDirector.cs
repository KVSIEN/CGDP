using UnityEngine;

namespace CGD.Level
{
    // Blends the scene's fog, ambient light and sun to the atmosphere of the world the player is
    // in (the room's WorldForm › Atmosphere), and back to the scene's own in a room without one.
    // Its wind (WindDriver) blends with it, back to the scene's own wind in a room without one.
    // Corridors keep the last room's, so a walk between two rooms of one world never flickers.
    // The scene's settings are captured when it starts and put back when it is destroyed. Added
    // and started by LevelBuilder.
    public class AtmosphereDirector : MonoBehaviour
    {
        private PlayerRoomTracker _tracker;
        private Light _sun;
        private WindDriver _wind;
        private float _blendSeconds;
        private AtmosphereState _scene, _from, _to, _current;
        private FogMode _sceneFogMode;
        private bool _sceneFog;
        private float _blend = 1f;

        // `sun`: the scene's directional light, or null to leave the sun alone. `wind`: what blows
        // each world's wind, or null for none.
        public void Begin(PlayerRoomTracker tracker, Light sun, WindDriver wind, float blendSeconds)
        {
            _tracker      = tracker;
            _sun          = sun;
            _wind         = wind;
            _blendSeconds = blendSeconds;
            _sceneFog     = RenderSettings.fog;
            _sceneFogMode = RenderSettings.fogMode;
            _scene = _from = _to = _current = AtmosphereState.Capture(sun);
            _tracker.RoomChanged += OnRoomChanged;
        }

        private void OnDestroy()
        {
            if (_tracker == null) return;
            _tracker.RoomChanged -= OnRoomChanged;
            _scene.Apply(_sun);
            RenderSettings.fog     = _sceneFog;
            RenderSettings.fogMode = _sceneFogMode;
        }

        private void OnRoomChanged(LevelRoom left, LevelRoom room)
        {
            if (room == null) return;

            AtmosphereProfile atmosphere = room.Form != null ? room.Form.Atmosphere : null;
            if (_wind != null) _wind.BlendTo(atmosphere != null ? atmosphere.Wind : _wind.SceneProfile, _blendSeconds);

            AtmosphereState target = AtmosphereState.Of(atmosphere, _scene);
            if (target.Approximately(_to)) return;
            _from  = _current;
            _to    = target;
            _blend = 0f;
        }

        private void Update()
        {
            if (_blend >= 1f) return;
            _blend   = _blendSeconds > 0f ? Mathf.Min(1f, _blend + Time.deltaTime / _blendSeconds) : 1f;
            _current = AtmosphereState.Lerp(_from, _to, Mathf.SmoothStep(0f, 1f, _blend));
            _current.Apply(_sun);
        }
    }
}
