using UnityEngine;

namespace CGD.Level
{
    // Sets the wind the CGD/Level/Scatter shader sways with (shader globals), every frame: the
    // profile it was last told to blow (BlendTo; AtmosphereDirector does as the player walks
    // between worlds), blended in over a few seconds. The gusts' drift is added up here rather
    // than worked out from the time in the shader, so a change of speed never makes the pattern
    // jump. Put back to still air when switched off. LevelBuilder adds one; another scene can have
    // its own with a Profile set.
    public class WindDriver : MonoBehaviour
    {
        private static readonly int WindId       = Shader.PropertyToID("_CGDWind");
        private static readonly int WindMotionId = Shader.PropertyToID("_CGDWindMotion");
        // Metres of drift kept before it starts again from nothing, so the shader's noise stays
        // precise; the gusts jump once when it does, minutes apart even in a storm.
        private const float DriftWrap = 4096f;

        [Tooltip("The scene's own wind, blowing from the start and wherever no world has one. Empty = still air")]
        [SerializeField] private WindProfile _profile;

        private WindProfile _target;
        private WindState _from;
        private float _blend = 1f, _blendSeconds;
        private Vector2 _drift;

        public WindProfile SceneProfile => _profile;
        public WindState Current { get; private set; } = WindState.Still;

        private void Awake()
        {
            _target = _profile;
            Current = StateOf(_target);
        }

        // Blows `profile` (null = still air), blending from the wind now over `seconds`.
        public void BlendTo(WindProfile profile, float seconds)
        {
            if (profile == _target) return;
            _from = Current;
            _target = profile;
            _blendSeconds = seconds;
            _blend = 0f;
        }

        private void LateUpdate()
        {
            if (_blend < 1f) _blend = _blendSeconds > 0f ? Mathf.Min(1f, _blend + Time.deltaTime / _blendSeconds) : 1f;
            WindState target = StateOf(_target);
            Current = _blend < 1f ? WindState.Lerp(_from, target, Mathf.SmoothStep(0f, 1f, _blend)) : target;

            _drift += Current.Direction * (Current.Strength.GustSpeed * Time.deltaTime);
            if (Mathf.Abs(_drift.x) > DriftWrap || Mathf.Abs(_drift.y) > DriftWrap) _drift = Vector2.zero;
            Apply(Current, _drift);
        }

        private void OnDisable() => Apply(WindState.Still, Vector2.zero);

        private static WindState StateOf(WindProfile profile) => profile != null ? profile.StateAtTime(Time.time) : WindState.Still;

        private static void Apply(WindState wind, Vector2 drift)
        {
            WindStrength strength = wind.Strength;
            Shader.SetGlobalVector(WindId, new Vector4(wind.Direction.x, wind.Direction.y, strength.Lean, strength.Gust));
            Shader.SetGlobalVector(WindMotionId, new Vector4(drift.x, drift.y, wind.GustSize, strength.Flutter));
        }
    }
}
