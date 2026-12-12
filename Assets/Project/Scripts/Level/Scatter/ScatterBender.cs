using System.Collections.Generic;
using UnityEngine;

namespace CGD.Level
{
    // Something that pushes scattered elements (grass, reeds, leaves) aside as it moves through
    // them: the player, a creature. Each active bender is handed to the CGD/Level/Scatter shader
    // as a point and a radius (shader globals, at most MaxBenders: the ones marked Always, the
    // player, then those nearest the first of them), and the shader leans everything within the
    // radius out away from it, the tips furthest. An Always bender also leaves a trail: the
    // spots it has just come from stay pressed down, springing back as they fade. Purely
    // visual: it moves nothing a system reads, so it never changes where anyone can hide.
    public class ScatterBender : MonoBehaviour
    {
        // The shader's array size; must match _CGDBenders in Art/Shaders/Scatter.shader.
        public const int MaxBenders = 8;

        private static readonly int BendersId     = Shader.PropertyToID("_CGDBenders");
        private static readonly int BenderCountId = Shader.PropertyToID("_CGDBenderCount");
        private static readonly List<ScatterBender> _active = new();
        private static readonly Vector4[] _published = new Vector4[MaxBenders];
        private static int _publishedFrame = -1;

        [Tooltip("Metres round it that it pushes things aside")]
        [SerializeField, Min(0.05f)] private float _radius = 0.7f;
        [Tooltip("From its pivot to where it meets the ground (a capsule's pivot is at its middle)")]
        [SerializeField] private Vector3 _footOffset = new(0f, -1f, 0f);
        [Tooltip("Always handed to the shader, however many others there are (the player). The rest go by how near they are to the first of these")]
        [SerializeField] private bool _always;
        [Tooltip("Always benders only: spots behind it that stay pressed down after it passes, each taking one of the shader's eight places (0 = none)")]
        [SerializeField, Range(0, MaxTrail)] private int _trail = 3;
        [Tooltip("Seconds a pressed spot takes to spring back")]
        [SerializeField, Min(0.1f)] private float _springBack = 1.5f;

        private const int MaxTrail = 4;
        // How far it moves, as a share of its radius, before the spot it left is pressed.
        private const float TrailSpacing = 0.6f;

        private readonly Vector3[] _trailPoints = new Vector3[MaxTrail];
        private readonly float[] _trailTimes = new float[MaxTrail];
        private int _trailNext;
        private Vector3 _lastMark;
        private bool _marked;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            _active.Clear();
            _publishedFrame = -1;
        }

        private void OnEnable()
        {
            _active.Add(this);
            for (int i = 0; i < MaxTrail; i++) _trailTimes[i] = float.NegativeInfinity;
            _marked = false;
        }

        // Presses the spot it has moved on from, once it is far enough away.
        private void Update()
        {
            if (!_always || _trail == 0) return;
            Vector3 foot = transform.position + _footOffset;
            float spacing = _radius * TrailSpacing;
            if (_marked && (foot - _lastMark).sqrMagnitude < spacing * spacing) return;

            if (_marked)
            {
                _trailPoints[_trailNext] = _lastMark;
                _trailTimes[_trailNext] = Time.time;
                _trailNext = (_trailNext + 1) % _trail;
            }
            _lastMark = foot;
            _marked = true;
        }

        private void OnDisable()
        {
            _active.Remove(this);
            if (_active.Count == 0) Shader.SetGlobalFloat(BenderCountId, 0f);
        }

        // Whichever bender updates first in a frame hands them all over, once.
        private void LateUpdate()
        {
            if (_publishedFrame == Time.frameCount) return;
            _publishedFrame = Time.frameCount;

            if (_active.Count == 0) return;
            int count = 0;
            Vector3 centre = _active[0].transform.position;
            bool centred = false;
            foreach (ScatterBender bender in _active)
            {
                if (!bender._always || count == MaxBenders) continue;
                if (!centred) centre = bender.transform.position;
                centred = true;
                _published[count++] = bender.Point;
            }
            foreach (ScatterBender bender in _active)
                if (bender._always) count = bender.PublishTrail(count);

            // The rest nearest the centre first, a slot at a time without sorting or allocating:
            // each pass takes the nearest one farther out than the last one taken.
            float taken = -1f;
            while (count < MaxBenders)
            {
                ScatterBender nearest = null;
                float nearestDistance = float.MaxValue;
                foreach (ScatterBender bender in _active)
                {
                    if (bender._always) continue;
                    float distance = (bender.transform.position - centre).sqrMagnitude;
                    if (distance <= taken || distance >= nearestDistance) continue;
                    nearest = bender;
                    nearestDistance = distance;
                }
                if (nearest == null) break;
                _published[count++] = nearest.Point;
                taken = nearestDistance;
            }
            Shader.SetGlobalVectorArray(BendersId, _published);
            Shader.SetGlobalFloat(BenderCountId, count);
        }

        // Its pressed spots after `count`, each shrinking as it springs back; the new count.
        private int PublishTrail(int count)
        {
            for (int i = 0; i < _trail && count < MaxBenders; i++)
            {
                float left = 1f - (Time.time - _trailTimes[i]) / _springBack;
                if (left <= 0f) continue;
                Vector3 spot = _trailPoints[i];
                _published[count++] = new Vector4(spot.x, spot.y, spot.z, _radius * left);
            }
            return count;
        }

        private Vector4 Point
        {
            get
            {
                Vector3 foot = transform.position + _footOffset;
                return new Vector4(foot.x, foot.y, foot.z, _radius);
            }
        }
    }
}
