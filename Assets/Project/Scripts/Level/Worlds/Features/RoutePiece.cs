using System;
using UnityEngine;

namespace CGD.Level
{
    // One kind of thing a route (RouteFeature) stands along its path at a spacing: gates every
    // three tiles, lanterns in pairs every two, pipes on the alley walls.
    [Serializable]
    public class RoutePiece
    {
        [Tooltip("What stands there, its +Z along the path (Over), away from its wall (Against Wall) or toward the path (Beside)")]
        public GameObject Prefab;
        public RouteStance Stance;
        [Tooltip("Tiles of path from one piece to the next, at least; the first stands this far from the path's start")]
        [Min(1)] public int Spacing = 3;
        [Tooltip("Most pieces along one path")]
        [Min(1)] public int Most = 5;
        [Tooltip("Over: the floor either side must be open and is kept free (a gate's posts). Beside: a piece on each side at once, a pair, else one side and then the other. Against Wall: on each wall there is, else one and then the other")]
        public bool BothSides;
        [Tooltip("Beside: metres tall, for sight over it and cover behind it (low cover 0.9–1.2 m, high from 2.2 m)")]
        [Min(0f)] public float Height = 1f;
        [Tooltip("Walks the path from its far end back, so the first stands a spacing short of where the path arrives: guardians before the top hall's door")]
        public bool FromEnd;
        [Tooltip("On a building's frontage: the building's own sign (BuildingPlan › Front Sign) stands here in place of Prefab, which is what a building with no sign of its own gets")]
        public bool TakesBuildingSign;

        // The same piece standing a different prefab.
        public RoutePiece Using(GameObject prefab)
        {
            var copy = (RoutePiece)MemberwiseClone();
            copy.Prefab = prefab;
            return copy;
        }
    }
}
