using UnityEngine;

namespace CGD.Combat
{
    [CreateAssetMenu(fileName = "NewActionTimeline", menuName = "CGD/Combat/Action Timeline")]
    public class ActionTimeline : ScriptableObject
    {
        [Min(1)]
        public int TotalFrames = 10;

        [SerializeReference]
        public IActionEvent[] Events;

        public LayerMask HitMask = ~0;

        [Tooltip("Scenery its hit shapes can't strike through: a body wholly behind a wall is spared, one showing round its edge is hit. Nothing = they reach through walls")]
        public LayerMask CoverMask;

        [Tooltip("Frame to emit AI perception noise (-1 = none)")]
        public int NoiseFrame = -1;

        [Min(0f)]
        public float NoiseRadius = 15f;

        // New timelines start with walls as cover; assets made before it existed keep nothing, as they were.
        private void Reset() => CoverMask = 1;
    }
}
