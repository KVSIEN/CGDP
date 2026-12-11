using System;
using UnityEngine;

namespace CGD.Level
{
    // One kind of particle in a reality's air (AmbientEffectsProfile): pollen, spores, dust, mist,
    // sparks. Its Share is its part of the profile's density, after the GDD's 60:30:10 split
    // (More Faction Splits › Particles and effects), so the dominant layer is most of what hangs
    // in a room and the accent is rare.
    [Serializable]
    public class AmbientEffectLayer
    {
        [Tooltip("What it is, to tell the layers apart (pollen, icy mist…); names the particle object in the hierarchy")]
        [SerializeField] private string _name = "Motes";
        [Tooltip("Its part of the profile's density: 0.6 dominant, 0.3 supporting, 0.1 accent")]
        [SerializeField, Range(0f, 1f)] private float _share = 0.6f;
        [SerializeField] private AmbientMotion _motion = AmbientMotion.Drift;

        [Header("Look")]
        [Tooltip("Each particle takes a colour between these two")]
        [SerializeField] private Color _colorA = Color.white;
        [SerializeField] private Color _colorB = Color.white;
        [Tooltip("How much of what is behind a particle it covers, at its most")]
        [SerializeField, Range(0f, 1f)] private float _opacity = 0.5f;
        [Tooltip("0 = covers what is behind it (dust, mist), 1 = adds light to it (spores, sparks)")]
        [SerializeField, Range(0f, 1f)] private float _glow;
        [Tooltip("Metres across, smallest and largest")]
        [SerializeField] private Vector2 _size = new(0.04f, 0.08f);

        [Header("Placement and movement")]
        [Tooltip("Metres above the floor the particles start, lowest and highest (kept under the room's walls). Burst layers start at the highest, under the ceiling")]
        [SerializeField] private Vector2 _height = new(0.5f, 3f);
        [Tooltip("Metres a second it moves: drifting, falling, rising or creeping")]
        [SerializeField, Min(0f)] private float _speed = 0.15f;
        [Tooltip("Seconds each particle lasts, shortest and longest. It fades in and out over them")]
        [SerializeField] private Vector2 _lifetime = new(6f, 10f);

        public string Name => string.IsNullOrEmpty(_name) ? _motion.ToString() : _name;
        public float Share => _share;
        public AmbientMotion Motion => _motion;
        public Color ColorA => _colorA;
        public Color ColorB => _colorB;
        public float Opacity => _opacity;
        public float Glow => _glow;
        public float MinSize => Mathf.Max(0.001f, Mathf.Min(_size.x, _size.y));
        public float MaxSize => Mathf.Max(0.001f, Mathf.Max(_size.x, _size.y));
        public float LowestHeight  => Mathf.Max(0f, Mathf.Min(_height.x, _height.y));
        public float HighestHeight => Mathf.Max(0f, Mathf.Max(_height.x, _height.y));
        public float Speed => _speed;
        public float MinLifetime => Mathf.Max(0.1f, Mathf.Min(_lifetime.x, _lifetime.y));
        public float MaxLifetime => Mathf.Max(0.1f, Mathf.Max(_lifetime.x, _lifetime.y));
        public float MeanLifetime => (MinLifetime + MaxLifetime) * 0.5f;
    }
}
