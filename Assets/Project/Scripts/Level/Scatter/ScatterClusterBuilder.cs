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
            var curve = new ElementCurve(element);
            var spine = new Spine(curve);
            Quaternion clusterTurn = Quaternion.Euler(0f, turn, 0f);
            int count = Mathf.Max(1, element.Count.Evaluate(random));
            for (int i = 0; i < count; i++)
            {
                float around = i * GoldenAngle;
                float radians = around * Mathf.Deg2Rad;
                Vector3 foot = new Vector3(Mathf.Sin(radians), 0f, Mathf.Cos(radians)) * (element.Spread * Mathf.Sqrt((i + 0.5f) / count));
                float facing = around + random.Range(-180f, 180f) * element.Facing;
                var form = new ElementForm(element, random);
                spine.Set(form);

                var placement = new Placement(Quaternion.Euler(0f, facing, 0f), foot, element.Clump, clusterTurn, origin, scale);
                if (model != null) AddModel(data, element, form, spine, placement, model);
                else               AddStrip(data, element, form, spine, placement, curve);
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
        // one more at the tip. A row's three share everything worked out from how far along they
        // are, so it is worked out once: a level's grass is millions of vertices.
        private static void AddStrip(ScatterMeshData data, ScatterElement element, ElementForm form, Spine spine, Placement placement,
                                     ElementCurve curve)
        {
            int segments = element.Segments;
            int first = data.VertexCount;
            for (int row = 0; row <= segments; row++)
            {
                Along at = curve.Rows[row];
                float t = at.T;
                float half = at.Width * form.Width * 0.5f;
                float fold = element.Thickness * half;
                Spine.Row along = spine.RowAt(at);
                VertexLook look = LookAt(element, form, placement, at, Color.white);
                float drawnIn = placement.DrawnIn(t);
                data.AddVertex(placement.Apply(along.Point(-half, 0f), drawnIn), look.Color, look.Shape, look.Light);
                data.AddVertex(placement.Apply(along.Point(0f, fold), drawnIn), look.Color, look.Shape, look.Light);
                data.AddVertex(placement.Apply(along.Point(half, 0f), drawnIn), look.Color, look.Shape, look.Light);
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
                var at = new Along(element, Mathf.Clamp01((vertex.y - model.Bottom) / model.Height));
                float t = at.T;
                Color tint = model.Colors != null ? model.Colors[i] : Color.white;
                VertexLook look = LookAt(element, form, placement, at, tint);
                Vector3 onSpine = spine.RowAt(at).Point(vertex.x * scale, vertex.z * scale);
                data.AddVertex(placement.Apply(onSpine, placement.DrawnIn(t)), look.Color, look.Shape, look.Light);
            }
            int[] triangles = model.Triangles;
            for (int i = 0; i < triangles.Length; i += 3)
                data.AddTriangle(first + triangles[i], first + triangles[i + 1], first + triangles[i + 2]);
        }

        // What a vertex `t` along an element carries besides its position (ScatterMeshData).
        private static VertexLook LookAt(ScatterElement element, ElementForm form, Placement placement, Along at, Color tint)
        {
            Color color = form.ColorAt(at) * tint;
            color.a = at.Sway * (1f - element.Stiffness);
            var shape = new Vector4(at.T, form.Rank, element.Flutter, form.Length * placement.Scale);
            Color glow = element.Emission;
            var light = new Vector4(glow.r, glow.g, glow.b, element.GroundLighting);
            return new VertexLook(color, shape, light);
        }

        private readonly struct VertexLook
        {
            public VertexLook(Color color, Vector4 shape, Vector4 light)
            {
                Color = color;
                Shape = shape;
                Light = light;
            }

            public Color   Color { get; }
            public Vector4 Shape { get; }
            public Vector4 Light { get; }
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
            public Color ColorAt(Along at)
            {
                Color color = Color.Lerp(Foot, Tip, at.Blend);
                float shade = at.Shade;
                return new Color(color.r * shade, color.g * shade, color.b * shade, 1f);
            }

            private static Color Jitter(Color color, float brightness, float hue)
            {
                Color.RGBToHSV(color, out float h, out float s, out float v);
                return Color.HSVToRGB(Mathf.Repeat(h + hue, 1f), s, Mathf.Clamp01(v * brightness));
            }
        }

        // What a point `t` along an element (0 foot, 1 tip) shares with that point on every
        // element of its kind: its width as a share of the widest, its colour's blend toward the
        // tip and shade, how freely it sways, and how far into its bend it is.
        private readonly struct Along
        {
            public Along(ScatterElement element, float t)
            {
                T     = t;
                Width = WidthAt(element, t);
                Blend = Mathf.Pow(t, element.Gradient);
                Shade = Mathf.Lerp(1f - element.FootShade, 1f, Mathf.SmoothStep(0f, 1f, t / 0.4f));
                Sway  = Mathf.Pow(t, 1.5f);
                Bent  = Mathf.Pow(Mathf.Clamp01(t), element.Curvature);
            }

            public float T     { get; }
            public float Width { get; }
            public float Blend { get; }
            public float Shade { get; }
            public float Sway  { get; }
            public float Bent  { get; }
        }

        // The points every element of a kind is built at — a strip's rows, the middles of its
        // spine's steps — worked out once for a cluster rather than for each of its elements.
        private sealed class ElementCurve
        {
            public ElementCurve(ScatterElement element)
            {
                int segments = element.Segments;
                Rows = new Along[segments + 1];
                for (int row = 0; row <= segments; row++) Rows[row] = new Along(element, row / (float)segments);
                StepBends = new float[Spine.Steps + 1];
                for (int i = 1; i <= Spine.Steps; i++) StepBends[i] = Mathf.Pow(Mathf.Clamp01((i - 0.5f) / Spine.Steps), element.Curvature);
            }

            public Along[] Rows { get; }
            // How far into its bend the middle of each spine step is (from the first step).
            public float[] StepBends { get; }
        }

        // The line an element grows along, from its foot up: leaning out by its tilt and bending
        // over further toward the tip, in the plane of its front (+Z). Kept as a table of points,
        // reused for every element of a cluster.
        private sealed class Spine
        {
            public const int Steps = 16;

            private readonly ElementCurve _curve;
            private readonly Vector3[] _points = new Vector3[Steps + 1];
            private float _tilt, _bend, _curl;

            public Spine(ElementCurve curve) => _curve = curve;

            public void Set(ElementForm form)
            {
                _tilt = form.Tilt;
                _bend = form.Bend;
                _curl = form.Curl;
                float step = form.Length / Steps;
                _points[0] = Vector3.zero;
                for (int i = 1; i <= Steps; i++)
                {
                    float angle = AngleAt(_curve.StepBends[i]);
                    _points[i] = _points[i - 1] + new Vector3(0f, Mathf.Cos(angle), Mathf.Sin(angle)) * step;
                }
            }

            // The spine at a point along it: where it runs, its twist and how far it leans there.
            public Row RowAt(Along along)
            {
                float t = along.T;
                float at = Mathf.Clamp01(t) * Steps;
                int below = Mathf.Min(Mathf.FloorToInt(at), Steps - 1);
                Vector3 centre = Vector3.Lerp(_points[below], _points[below + 1], at - below);

                float twist = _curl * t;
                float angle = AngleAt(along.Bent);
                return new Row(centre, Mathf.Cos(twist), Mathf.Sin(twist), Mathf.Sin(angle), Mathf.Cos(angle));
            }

            // The lean `bent` of the way into the bend (Along.Bent).
            private float AngleAt(float bent) => _tilt + _bend * bent;

            public readonly struct Row
            {
                private readonly Vector3 _centre;
                private readonly float _twistCos, _twistSin, _leanSin, _leanCos;

                public Row(Vector3 centre, float twistCos, float twistSin, float leanSin, float leanCos)
                {
                    _centre   = centre;
                    _twistCos = twistCos;
                    _twistSin = twistSin;
                    _leanSin  = leanSin;
                    _leanCos  = leanCos;
                }

                // The point `across` metres to the spine's side and `front` metres in front of it
                // here, the two turned by its twist.
                public Vector3 Point(float across, float front)
                {
                    float x = across * _twistCos - front * _twistSin;
                    float z = across * _twistSin + front * _twistCos;
                    return _centre + new Vector3(x, -_leanSin * z, _leanCos * z);
                }
            }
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

            // How far in toward the cluster's middle a point `t` along an element is drawn.
            public float DrawnIn(float t) => 1f - _clump * t * t;

            public Vector3 Apply(Vector3 onSpine, float drawnIn)
            {
                Vector3 inCluster = _facing * onSpine + _foot;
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
