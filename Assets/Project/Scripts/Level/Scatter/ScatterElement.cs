using CGD.Core;
using UnityEngine;

namespace CGD.Level
{
    // One kind of scattered element: a blade of grass, a reed, a leaf, a pebble. It describes a
    // single element (its model, size, curvature and colour) and how a few of them gather into a
    // cluster (a tuft, a rosette), which is the unit that gets placed: by a GroundCoverProfile
    // over a world's rolling ground, or by a ScatterPatch over a box (a hiding place's long grass).
    // Every element in a field comes from the same few cluster meshes (Variants), so a field costs
    // a handful of meshes however big it is. Changing a value in play mode rebuilds those meshes,
    // so the whole field reshapes at once; placement (how many, where) stays as it was.
    [CreateAssetMenu(fileName = "ScatterElement", menuName = "CGD/Level/Scatter/Element")]
    public class ScatterElement : ScriptableObject
    {
        [Header("Model")]
        [SerializeField] private ScatterShape _shape = ScatterShape.Blade;
        [Tooltip("Model shape only: the element's model, up along +Y with its foot at the origin. Needs Read/Write enabled in its import settings. Scaled so its height is the Length")]
        [SerializeField] private Mesh _model;
        [Tooltip("Blade and Leaf: rows of vertices from foot to tip. More bend smoothly; 3–4 is enough for grass")]
        [SerializeField, Range(1, 8)] private int _segments = 4;

        [Header("Size")]
        [Tooltip("Metres from foot to tip, per element")]
        [SerializeField] private FloatRange _length = new(0.75f, 1f);
        [Tooltip("Blade and Leaf: metres across at the widest point, per element")]
        [SerializeField] private FloatRange _width = new(0.05f, 0.08f);
        [Tooltip("Blade and Leaf: where along it it is widest (0 the foot, 1 the tip). Grass 0, a leaf about 0.4")]
        [SerializeField, Range(0f, 1f)] private float _widest;
        [Tooltip("Blade and Leaf: width at the foot, as a share of the widest. A leaf's stalk is narrow")]
        [SerializeField, Range(0f, 1f)] private float _footWidth = 1f;
        [Tooltip("Blade and Leaf: width at the tip, as a share of the widest. 0 = a point")]
        [SerializeField, Range(0f, 1f)] private float _tipWidth;
        [Tooltip("Blade and Leaf: depth of the fold down its middle, as a share of its width. Gives a flat strip body so it reads as solid from the side")]
        [SerializeField, Range(0f, 1f)] private float _thickness = 0.3f;

        [Header("Curvature")]
        [Tooltip("Degrees the tip leans over from where the foot points, per element")]
        [SerializeField] private FloatRange _bend = new(10f, 40f);
        [Tooltip("Where along it the bend happens: 1 an even arc, higher keeps the foot straight and curls the tip over (droop)")]
        [SerializeField, Range(0.5f, 4f)] private float _curvature = 1.5f;
        [Tooltip("Degrees it twists about its own length from foot to tip, per element")]
        [SerializeField] private FloatRange _curl = new(-30f, 30f);
        [Tooltip("Degrees its foot leans out from the cluster's middle, per element")]
        [SerializeField] private FloatRange _tilt = new(5f, 25f);

        [Header("Cluster")]
        [Tooltip("Elements in each cluster")]
        [SerializeField] private IntRange _count = new(5, 9);
        [Tooltip("Metres from the cluster's middle the feet spread out to")]
        [SerializeField, Min(0f)] private float _spread = 0.08f;
        [Tooltip("How far the tips are drawn back toward the cluster's middle (0 none, 1 they meet)")]
        [SerializeField, Range(0f, 1f)] private float _clump = 0.2f;
        [Tooltip("0 = every element faces out from the cluster's middle, 1 = each faces any way")]
        [SerializeField, Range(0f, 1f)] private float _facing = 0.3f;
        [Tooltip("Different clusters built, so no two neighbours repeat. Each is a mesh of its own (a draw call more per field)")]
        [SerializeField, Range(1, 8)] private int _variants = 3;

        [Header("Colour")]
        [SerializeField] private Color _footColor = new(0.16f, 0.27f, 0.09f);
        [SerializeField] private Color _tipColor = new(0.45f, 0.6f, 0.24f);
        [Tooltip("How the colour runs from foot to tip: 1 evenly, higher keeps the foot colour further up")]
        [SerializeField, Range(0.25f, 4f)] private float _gradient = 1f;
        [Tooltip("A second colour some elements take in place of the tip colour (dry, flowering, autumn)")]
        [SerializeField] private Color _variantColor = new(0.62f, 0.56f, 0.3f);
        [Tooltip("Share of elements that take the variant colour")]
        [SerializeField, Range(0f, 1f)] private float _variantShare = 0.1f;
        [Tooltip("How much each element's brightness and hue wander from the others'")]
        [SerializeField, Range(0f, 0.5f)] private float _colorJitter = 0.08f;
        [Tooltip("How dark the foot is, as if shaded by the rest of the cluster (0 none)")]
        [SerializeField, Range(0f, 1f)] private float _footShade = 0.4f;
        [Tooltip("Light it gives off itself (glowing moss). Black = none")]
        [SerializeField, ColorUsage(false, true)] private Color _emission = Color.black;
        [Tooltip("How much it is lit like the ground under it rather than like its own faces. Higher reads softer and calmer across a field")]
        [SerializeField, Range(0f, 1f)] private float _groundLighting = 0.5f;

        [Header("Motion")]
        [Tooltip("How little the wind moves it: 0 sways fully, 1 not at all (a pebble)")]
        [SerializeField, Range(0f, 1f)] private float _stiffness = 0.2f;
        [Tooltip("How much it shivers in the wind on top of the sway (leaves more than grass)")]
        [SerializeField, Range(0f, 1f)] private float _flutter = 0.1f;

        public ScatterShape Shape       => _shape;
        public Mesh       Model         => _model;
        public int        Segments      => _segments;
        public FloatRange Length        => _length;
        public FloatRange Width         => _width;
        public float      Widest        => _widest;
        public float      FootWidth     => _footWidth;
        public float      TipWidth      => _tipWidth;
        public float      Thickness     => _thickness;
        public FloatRange Bend          => _bend;
        public float      Curvature     => _curvature;
        public FloatRange Curl          => _curl;
        public FloatRange Tilt          => _tilt;
        public IntRange   Count         => _count;
        public float      Spread        => _spread;
        public float      Clump         => _clump;
        public float      Facing        => _facing;
        public int        Variants      => Mathf.Max(1, _variants);
        public Color      FootColor     => _footColor;
        public Color      TipColor      => _tipColor;
        public float      Gradient      => _gradient;
        public Color      VariantColor  => _variantColor;
        public float      VariantShare  => _variantShare;
        public float      ColorJitter   => _colorJitter;
        public float      FootShade     => _footShade;
        public Color      Emission      => _emission;
        public float      GroundLighting => _groundLighting;
        public float      Stiffness     => _stiffness;
        public float      Flutter       => _flutter;

        // Bumped by every change in the inspector, so the meshes built from it (ScatterMeshes)
        // know to rebuild.
        public int Version { get; private set; }

        private void OnValidate() => Version++;
    }
}
