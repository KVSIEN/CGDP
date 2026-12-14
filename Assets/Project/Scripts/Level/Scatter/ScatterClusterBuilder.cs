using CGD.Core;
using UnityEngine;

namespace CGD.Level
{
    // Builds clusters of a ScatterElement into a ScatterMeshData. Each element is laid along a
    // spine that leans out (Tilt), then bends over (Bend, Curvature) and twists (Curl) from foot
    // to tip; a Blade or Leaf is a folded strip along it, a Model is its own mesh bent the same
    // way. The feet spread round the cluster's middle by the golden angle, so none line up, and
    // the tips are drawn back in by Clump. Plain C#: every draw comes from the stream it is given.
    public static class ScatterClusterBuilder
    {
        private const float GoldenAngle = 137.508f;

        // One cluster with its foot's middle at `origin`, turned `turn` degrees about the vertical
        // and `scale` times the element's own size.
        public static void AddCluster(ScatterMeshData data, ScatterElement element, RandomStream random,
                                      Vector3 origin, float turn, float scale)
        {
            if (element.Shape == ScatterShape.Model && (element.Model == null || !element.Model.isReadable)) return;

            ModelData model = element.Shape == ScatterShape.Model ? new ModelData(element.Model) : null;
            var spine = new Spine();
            Quaternion clusterTurn = Quaternion.Euler(0f, turn, 0f);
            int count = Mathf.Max(1, element.Count.Evaluate(random));
            for (int i = 0; i < count; i++)
            {
                float around = i * GoldenAngle;
                float radians = around * Mathf.Deg2Rad;
                Vector3 foot = new Vector3(Mathf.Sin(radians), 0f, Mathf.Cos(radians)) * (element.Spread * Mathf.Sqrt((i + 0.5f) / count));
                float facing = around + random.Range(-180f, 180f) * element.Facing;
                var form = new ElementForm(element, random);
                spine.Set(form, element.Curvature);

                var placement = new Placement(Quaternion.Euler(0f, facing, 0f), foot, element.Clump, clusterTurn, origin, scale);
                if (model != null) AddModel(data, element, form, spine, placement, model);
                else               AddStrip(data, element, form, spine, placement);
            }
        }

        // Width along a Blade or Leaf as a share of its widest: rounding up to the widest point,
        // then running straight to the tip.
        public static float WidthAt(ScatterElement element, float t)
        {
            float widest = element.Widest;
            if (t <= widest && widest > 0f)
                return Mathf.Lerp(element.FootWidth, 1f, Mathf.Sin(t / widest * Mathf.PI * 0.5f));
            float fromWidest = widest < 1f ? (t - widest) / (1f - widest) : 1f;
            return Mathf.Lerp(1f, element.TipWidth, Mathf.Clamp01(fromWidest));
        }

        // Three vertices a row (the two edges and the fold between them), a row per segment and
        // one more at the tip.
        private static void AddStrip(ScatterMeshData data, ScatterElement element, ElementForm form, Spine spine, Placement placement)
        {
            int segments = element.Segments;
            int first = data.VertexCount;
            for (int row = 0; row <= segments; row++)
            {
                float t = row / (float)segments;
                float half = WidthAt(element, t) * form.Width * 0.5f;
                float fold = element.Thickness * half;
                AddVertex(data, element, form, placement, spine.Point(t, -half, 0f), t);
                AddVertex(data, element, form, placement, spine.Point(t, 0f, fold), t);
                AddVertex(data, element, form, placement, spine.Point(t, half, 0f), t);
            }
            for (int row = 0; row < segments; row++)
            {
                int left = first + row * 3, middle = left + 1, right = left + 2;
                int above = 3;
                data.AddTriangle(left, left + above, middle);
                data.AddTriangle(middle, left + above, middle + above);
                data.AddTriangle(middle, middle + above, right);
                data.AddTriangle(right, middle + above, right + above);
            }
        }

        // The model scaled so its height is the element's length, each vertex carried along the
        // spine at its own height.
        private static void AddModel(ScatterMeshData data, ScatterElement element, ElementForm form, Spine spine,
                                     Placement placement, ModelData model)
        {
            float scale = form.Length / model.Height;
            int first = data.VertexCount;
            for (int i = 0; i < model.Vertices.Length; i++)
            {
                Vector3 vertex = model.Vertices[i];
                float t = Mathf.Clamp01((vertex.y - model.Bottom) / model.Height);
                Color tint = model.Colors != null ? model.Colors[i] : Color.white;
                AddVertex(data, element, form, placement, spine.Point(t, vertex.x * scale, vertex.z * scale), t, tint);
            }
            int[] triangles = model.Triangles;
            for (int i = 0; i < triangles.Length; i += 3)
                data.AddTriangle(first + triangles[i], first + triangles[i + 1], first + triangles[i + 2]);
        }

        private static void AddVertex(ScatterMeshData data, ScatterElement element, ElementForm form, Placement placement,
                                      Vector3 onSpine, float t, Color? tint = null)
        {
            Color color = form.ColorAt(t, element.Gradient, element.FootShade) * (tint ?? Color.white);
            color.a = Mathf.Pow(t, 1.5f) * (1f - element.Stiffness);
            var shape = new Vector4(t, form.Rank, element.Flutter, form.Length * placement.Scale);
            Color glow = element.Emission;
            var light = new Vector4(glow.r, glow.g, glow.b, element.GroundLighting);
            data.AddVertex(placement.Apply(onSpine, t), color, shape, light);
        }

        // What each element of a cluster draws for itself.
        private readonly struct ElementForm
        {
            public ElementForm(ScatterElement element, RandomStream random)
            {
                Length = Mathf.Max(0.001f, element.Length.Evaluate(random));
                Width  = Mathf.Max(0f, element.Width.Evaluate(random));
                Tilt   = element.Tilt.Evaluate(random) * Mathf.Deg2Rad;
                Bend   = element.Bend.Evaluate(random) * Mathf.Deg2Rad;
                Curl   = element.Curl.Evaluate(random) * Mathf.Deg2Rad;
                Rank   = random.Value;

                Color tip = random.Chance(element.VariantShare) ? element.VariantColor : element.TipColor;
                float brightness = 1f + random.Range(-1f, 1f) * element.ColorJitter;
                float hue = random.Range(-1f, 1f) * element.ColorJitter * 0.1f;
                Foot = Jitter(element.FootColor, brightness, hue);
                Tip  = Jitter(tip, brightness, hue);
            }

            public float Length { get; }
            public float Width  { get; }
            public float Tilt   { get; }
            public float Bend   { get; }
            public float Curl   { get; }
            public float Rank   { get; }
            public Color Foot   { get; }
            public Color Tip    { get; }

            // Foot to tip, darker toward the foot as if shaded by the rest of the cluster.
            public Color ColorAt(float t, float gradient, float footShade)
            {
                Color color = Color.Lerp(Foot, Tip, Mathf.Pow(t, gradient));
                float shade = Mathf.Lerp(1f - footShade, 1f, Mathf.SmoothStep(0f, 1f, t / 0.4f));
                return new Color(color.r * shade, color.g * shade, color.b * shade, 1f);
            }

            private static Color Jitter(Color color, float brightness, float hue)
            {
                Color.RGBToHSV(color, out float h, out float s, out float v);
                return Color.HSVToRGB(Mathf.Repeat(h + hue, 1f), s, Mathf.Clamp01(v * brightness));
            }
        }

        // The line an element grows along, from its foot up: leaning out by its tilt and bending
        // over further toward the tip, in the plane of its front (+Z). Kept as a table of points,
        // reused for every element of a cluster.
        private sealed class Spine
        {
            private const int Steps = 16;

            private readonly Vector3[] _points = new Vector3[Steps + 1];
            private float _tilt, _bend, _curvature, _curl;

            public void Set(ElementForm form, float curvature)
            {
                _tilt = form.Tilt;
                _bend = form.Bend;
                _curvature = curvature;
                _curl = form.Curl;
                float step = form.Length / Steps;
                _points[0] = Vector3.zero;
                for (int i = 1; i <= Steps; i++)
                {
                    float angle = AngleAt((i - 0.5f) / Steps);
                    _points[i] = _points[i - 1] + new Vector3(0f, Mathf.Cos(angle), Mathf.Sin(angle)) * step;
                }
            }

            // The point `across` metres to its side and `front` metres in front of the spine at
            // `t` along it, the two turned by its twist there.
            public Vector3 Point(float t, float across, float front)
            {
                float at = Mathf.Clamp01(t) * Steps;
                int below = Mathf.Min(Mathf.FloorToInt(at), Steps - 1);
                Vector3 centre = Vector3.Lerp(_points[below], _points[below + 1], at - below);

                float twist = _curl * t;
                float cos = Mathf.Cos(twist), sin = Mathf.Sin(twist);
                float x = across * cos - front * sin;
                float z = across * sin + front * cos;
                float angle = AngleAt(t);
                return centre + new Vector3(x, -Mathf.Sin(angle) * z, Mathf.Cos(angle) * z);
            }

            private float AngleAt(float t) => _tilt + _bend * Mathf.Pow(Mathf.Clamp01(t), _curvature);
        }

        // From an element's own space into the mesh's: faced, set on its foot, its tip drawn in
        // toward the cluster's middle, then the whole cluster turned, scaled and moved.
        private readonly struct Placement
        {
            private readonly Quaternion _facing;
            private readonly Vector3 _foot;
            private readonly float _clump;
            private readonly Quaternion _turn;
            private readonly Vector3 _origin;

            public Placement(Quaternion facing, Vector3 foot, float clump, Quaternion turn, Vector3 origin, float scale)
            {
                _facing = facing;
                _foot   = foot;
                _clump  = clump;
                _turn   = turn;
                _origin = origin;
                Scale   = scale;
            }

            public float Scale { get; }

            public Vector3 Apply(Vector3 onSpine, float t)
            {
                Vector3 inCluster = _facing * onSpine + _foot;
                float drawnIn = 1f - _clump * t * t;
                inCluster.x *= drawnIn;
                inCluster.z *= drawnIn;
                return _origin + _turn * (inCluster * Scale);
            }
        }

        // A model's vertices, read once per cluster.
        private sealed class ModelData
        {
            public ModelData(Mesh mesh)
            {
                Vertices  = mesh.vertices;
                Triangles = mesh.triangles;
                Color[] colors = mesh.colors;
                Colors = colors.Length == Vertices.Length ? colors : null;
                Bounds bounds = mesh.bounds;
                Bottom = bounds.min.y;
                Height = Mathf.Max(bounds.size.y, 0.001f);
            }

            public Vector3[] Vertices  { get; }
            public int[]     Triangles { get; }
            public Color[]   Colors    { get; }
            public float     Bottom    { get; }
            public float     Height    { get; }
        }
    }
}
