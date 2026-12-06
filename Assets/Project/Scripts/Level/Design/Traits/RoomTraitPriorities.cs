using System;
using UnityEngine;
using CGD.Core;

namespace CGD.Level
{
    // How much each RoomTrait matters in a faction's fight rooms. Generation steers toward them
    // (RoomTraitFit); the Room Lab measures every room against them and says where one still
    // falls short or overshoots.
    [Serializable]
    public class RoomTraitPriorities
    {
        [Tooltip("Floor to hide in: foliage and concealment patches")]
        [SerializeField] private TraitPriority _concealment = TraitPriority.Medium;
        [Tooltip("Floor with hard cover beside it to fight from: walls and half walls, pillars, solid furniture")]
        [SerializeField] private TraitPriority _cover = TraitPriority.Medium;
        [Tooltip("Floor that hurts or hinders whoever crosses it: the faction's hazards (FactionDesign › Hazards)")]
        [SerializeField] private TraitPriority _hazards = TraitPriority.Medium;

        public RoomTraitPriorities() { }

        public RoomTraitPriorities(TraitPriority concealment, TraitPriority cover, TraitPriority hazards)
        {
            _concealment = concealment;
            _cover       = cover;
            _hazards     = hazards;
        }

        public TraitPriority Of(RoomTrait trait) => trait switch
        {
            RoomTrait.Concealment => _concealment,
            RoomTrait.Cover       => _cover,
            _                     => _hazards,
        };
    }
}
