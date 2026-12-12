using System.Collections.Generic;
using CGD.Core;
using UnityEngine;

namespace CGD.Level
{
    // A world's ground cover (WorldForm › Ground Cover): clusters of its elements (grass, clover,
    // pebbles: ScatterElement) scattered over its rolling ground or its outdoor rooms' floor, drawn instanced
    // (GroundCoverRenderer). This sets where and how thickly they grow; what each looks like is the
    // element's. Decoration only: nothing collides with it or hides in it, so the cover and
    // concealment that play stay props the planners count.
    [CreateAssetMenu(fileName = "GroundCoverProfile", menuName = "CGD/Level/Worlds/Ground Cover")]
    public class GroundCoverProfile : ScriptableObject
    {
        [Tooltip("Drawn for every cluster, instanced: a material with the CGD/Level/Scatter shader, GPU Instancing on")]
        [SerializeField] private Material _material;
        [Tooltip("What grows, each as often as its weight. Which one a cluster is doesn't change where clusters grow")]
        [SerializeField] private List<ScatterMix> _elements = new();
        [Tooltip("Rolling Ground: only over rolling ground (BIO's highlands). Open Floor: over any open floor (a world's outdoor rooms; a place's own rooms)")]
        [SerializeField] private GroundCoverGround _ground = GroundCoverGround.RollingGround;
        [Tooltip("Tiles from the room's walls and anything built in it that it grows within, thinner the further out (tufts along a wall's foot). 0 = anywhere")]
        [SerializeField, Min(0)] private int _wallReach;
        [Tooltip("Clusters on a tile where it grows thickest")]
        [SerializeField, Min(0f)] private float _tuftsPerTile = 8f;
        [Tooltip("Each cluster's size, times its element's own (Scatter Element › Length)")]
        [SerializeField] private FloatRange _scale = new(0.8f, 1.2f);
        [Tooltip("Tiles across a patch of thicker or thinner grass")]
        [SerializeField, Min(0.5f)] private float _patchSize = 4f;
        [Tooltip("Share of the grass the thinnest patches keep")]
        [SerializeField, Range(0f, 1f)] private float _thinnest = 0.2f;
        [Tooltip("Steepest ground it grows on, as 1 - the surface's upward facing (0 flat, 1 a wall)")]
        [SerializeField, Range(0f, 1f)] private float _steepest = 0.2f;
        [Tooltip("Metres from the camera past which it isn't drawn")]
        [SerializeField, Min(1f)] private float _drawDistance = 45f;
        [Tooltip("Share of the draw distance from which elements start dropping out, fewer and fewer until none are left at the draw distance (so it thins away rather than stops)")]
        [SerializeField, Range(0f, 1f)] private float _thinFrom = 0.5f;

        public Material  Material     => _material;
        public IReadOnlyList<ScatterMix> Elements => _elements;
        public GroundCoverGround Ground => _ground;
        public int       WallReach    => _wallReach;
        public float     TuftsPerTile => _tuftsPerTile;
        public FloatRange Scale       => _scale;
        public float     PatchSize    => _patchSize;
        public float     Thinnest     => _thinnest;
        public float     Steepest     => _steepest;
        public float     DrawDistance => _drawDistance;
        public float     ThinFrom     => _thinFrom * _drawDistance;
    }
}
