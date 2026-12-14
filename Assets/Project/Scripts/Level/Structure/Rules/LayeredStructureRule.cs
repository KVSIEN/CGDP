using System;
using UnityEngine;
using CGD.Core;

namespace CGD.Level
{
    // Several structure rules applied in order as one: a world's outside built in layers (TECH's
    // city: raised walks, then a bridge over them, galleries up the walls and shopfronts along
    // the edge). As a host (IPlaceHost) the room's place goes to the first layer that can host
    // it (CanHost); the others build as they always do.
    [CreateAssetMenu(fileName = "LayeredStructureRule", menuName = "CGD/Level/Structure/Layered")]
    public class LayeredStructureRule : RoomStructureRule, IPlaceHost
    {
        [Tooltip("Applied in this order: what others stand on first (terraces before the bridges over them, pillars before pavilions)")]
        [SerializeField] private RoomStructureRule[] _layers = Array.Empty<RoomStructureRule>();

        public override void Apply(RoomStructure structure, RandomStream random)
        {
            foreach (RoomStructureRule layer in _layers)
                if (layer != null) layer.Apply(structure, random);
        }

        public bool CanHost
        {
            get
            {
                foreach (RoomStructureRule layer in _layers)
                    if (layer is IPlaceHost { CanHost: true }) return true;
                return false;
            }
        }

        public void Apply(RoomStructure structure, RandomStream random, HostedPlace place)
        {
            bool hosted = false;
            foreach (RoomStructureRule layer in _layers)
            {
                if (layer == null) continue;
                if (!hosted && layer is IPlaceHost { CanHost: true } host)
                {
                    host.Apply(structure, random, place);
                    hosted = true;
                }
                else layer.Apply(structure, random);
            }
        }
    }
}
