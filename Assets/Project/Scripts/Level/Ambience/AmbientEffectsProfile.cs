using System.Collections.Generic;
using UnityEngine;

namespace CGD.Level
{
    // What hangs in the air of the rooms a faction holds (GDD › More Faction Splits › Particles and
    // effects): TECH's steam and sparks, BIO's pollen, spores and falling leaves, VOID's icy mist,
    // dust and snow drifting indoors. Up to three layers split by 60:30:10, each a kind of particle
    // with its own look and movement. Purely a look: nothing in the game reads it. A faction design
    // names its profile (FactionDesign › Ambient Effects); AmbientEffectsBuilder fills each room.
    [CreateAssetMenu(fileName = "AmbientEffectsProfile", menuName = "CGD/Level/Ambient Effects Profile")]
    public class AmbientEffectsProfile : ScriptableObject
    {
        [Tooltip("Particles in the air per 100 m² of floor, all layers together, in the core of the faction's territory (fewer toward its frontier)")]
        [SerializeField, Min(0f)] private float _density = 40f;
        [Tooltip("The most particles one layer keeps alive in a room, however big: an open highland stays affordable")]
        [SerializeField, Min(1)] private int _maxPerLayer = 1500;
        [Tooltip("The kinds of particle, each with its share of the density: dominant (0.6), supporting (0.3) and accent (0.1)")]
        [SerializeField] private List<AmbientEffectLayer> _layers = new();

        public float Density => _density;
        public int   MaxPerLayer => _maxPerLayer;
        public IReadOnlyList<AmbientEffectLayer> Layers => _layers;

        // How many of a layer's particles a floor of `floorArea` m² keeps alive at `strength`
        // (the room's design strength: thinner toward the frontier).
        public int CountFor(AmbientEffectLayer layer, float floorArea, float strength)
        {
            if (layer == null) return 0;
            float count = _density * layer.Share * Mathf.Clamp01(strength) * floorArea / 100f;
            return Mathf.Min(_maxPerLayer, Mathf.RoundToInt(count));
        }
    }
}
