using System.Collections.Generic;
using UnityEngine;

namespace CGD.Level
{
    // Something that pushes scattered elements (grass, reeds, leaves) aside as it moves through
    // them: the player, a creature. Each active bender is handed to the CGD/Level/Scatter shader
    // as a point and a radius (shader globals, at most MaxBenders: the ones marked Always, the
    // player, then those nearest the first of them), and the shader leans everything within the
    // radius out away from it, the tips furthest. Purely visual: it moves nothing a system
    // reads, so it never changes where anyone can hide.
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

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            _active.Clear();
            _publishedFrame = -1;
        }

        private void OnEnable() => _active.Add(this);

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
