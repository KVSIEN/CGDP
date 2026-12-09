using CGD.Core;
using UnityEngine;

namespace CGD.Level
{
    // A world's ground cover (WorldForm › Ground Cover): tufts of grass scattered over its rolling
    // ground, drawn instanced (GroundCoverRenderer). Decoration only: nothing collides with it or
    // hides in it, so the cover and concealment that play stay props the planners count.
    [CreateAssetMenu(fileName = "GroundCoverProfile", menuName = "CGD/Level/Worlds/Ground Cover")]
    public class GroundCoverProfile : ScriptableObject
    {
        [Tooltip("Drawn for every tuft, instanced: enable GPU Instancing on it, and render both faces")]
        [SerializeField] private Material _material;
        [Tooltip("Blades in each tuft's mesh")]
        [SerializeField, Range(1, 12)] private int _blades = 7;
        [Tooltip("Tufts on a tile where the grass grows thickest")]
        [SerializeField, Min(0f)] private float _tuftsPerTile = 8f;
        [Tooltip("Metres tall a tuft stands")]
        [SerializeField] private FloatRange _height = new(0.3f, 0.6f);
        [Tooltip("Tiles across a patch of thicker or thinner grass")]
        [SerializeField, Min(0.5f)] private float _patchSize = 4f;
        [Tooltip("Share of the grass the thinnest patches keep")]
        [SerializeField, Range(0f, 1f)] private float _thinnest = 0.2f;
        [Tooltip("Steepest ground it grows on, as 1 - the surface's upward facing (0 flat, 1 a wall)")]
        [SerializeField, Range(0f, 1f)] private float _steepest = 0.2f;
        [Tooltip("Metres from the camera past which it isn't drawn")]
        [SerializeField, Min(1f)] private float _drawDistance = 45f;

        public Material  Material     => _material;
        public int       Blades       => _blades;
        public float     TuftsPerTile => _tuftsPerTile;
        public FloatRange Height      => _height;
        public float     PatchSize    => _patchSize;
        public float     Thinnest     => _thinnest;
        public float     Steepest     => _steepest;
        public float     DrawDistance => _drawDistance;
    }
}
