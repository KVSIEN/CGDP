using System;
using System.Collections.Generic;
using UnityEngine;

namespace CGD.Level
{
    // One band of what lies beyond an open-air room (VistaProfile): a ring of silhouettes standing
    // `Distance` metres from the level's middle, from `Base` metres above the vista's sea (or floor)
    // up to `Base + Height`, and solid below that down to the sea, like a coast or a range of hills.
    // The sky dome's shader traces each view ray to it, so it moves as something that far away
    // would. Its shape is `Silhouette` (its alpha is solid, wrapped `Repeats` times round), or,
    // without one, a ridgeline generated from noise (VistaRidge) that wraps round without a seam.
    [Serializable]
    public class VistaLayer
    {
        public const float MinDistance = 50f;

        [Tooltip("Only to tell the layers apart in the Inspector")]
        [SerializeField] private string _name = "Layer";
        [Tooltip("Metres from the level's middle to the ring of this layer. Keep it well past the level's size: from beyond it, the layer isn't drawn")]
        [SerializeField, Min(MinDistance)] private float _distance = 1500f;
        [Tooltip("Metres above the vista's sea (or floor) where the silhouette starts; below it the layer is solid down to the sea")]
        [SerializeField] private float _base;
        [Tooltip("Metres from the base to the tallest point of the silhouette")]
        [SerializeField, Min(1f)] private float _height = 120f;
        [Tooltip("Multiplies the silhouette's colour; its alpha fades the whole layer")]
        [SerializeField] private Color _color = new(0.42f, 0.48f, 0.5f);

        [Header("Shape from a texture")]
        [Tooltip("Optional — a strip whose alpha is solid where the layer stands (wraps round horizontally). Empty = a generated ridgeline")]
        [SerializeField] private Texture2D _silhouette;
        [Tooltip("Times the silhouette repeats round the level")]
        [SerializeField, Min(1)] private int _repeats = 1;

        [Header("Generated ridgeline")]
        [Tooltip("About how many peaks stand round the whole ring")]
        [SerializeField, Min(1f)] private float _peaks = 12f;
        [Tooltip("How jagged the ridge is: low rolls, high is broken rock")]
        [SerializeField, Range(0.2f, 0.8f)] private float _roughness = 0.5f;
        [Tooltip("Share of the height the lowest saddles still reach")]
        [SerializeField, Range(0f, 0.9f)] private float _floor = 0.25f;
        [SerializeField] private int _seed = 1;

        public VistaLayer() { }

        // A generated ridgeline layer, for code and tests.
        public VistaLayer(string name, float distance, float height, Color color, float peaks = 12f, int seed = 1)
        {
            _name     = name;
            _distance = distance;
            _height   = height;
            _color    = color;
            _peaks    = peaks;
            _seed     = seed;
        }

        public string    Name       => _name;
        public float     Distance   => Mathf.Max(MinDistance, _distance);
        public float     Base       => _base;
        public float     Height     => Mathf.Max(1f, _height);
        public Color     Color      => _color;
        public Texture2D Silhouette => _silhouette;
        // A generated ridge is made to wrap round once.
        public int       Repeats    => _silhouette != null ? Mathf.Max(1, _repeats) : 1;
        public float     Peaks      => Mathf.Max(1f, _peaks);
        public float     Roughness  => _roughness;
        public float     Floor      => _floor;
        public int       Seed       => _seed;

        // The layers the shader draws: at most `max`, nearest first (an empty entry left out).
        public static List<VistaLayer> Drawn(IEnumerable<VistaLayer> layers, int max)
        {
            var drawn = new List<VistaLayer>();
            if (layers != null)
                foreach (VistaLayer layer in layers)
                    if (layer != null) drawn.Add(layer);
            drawn.Sort((a, b) => a.Distance.CompareTo(b.Distance));
            if (drawn.Count > max) drawn.RemoveRange(max, drawn.Count - max);
            return drawn;
        }
    }
}
