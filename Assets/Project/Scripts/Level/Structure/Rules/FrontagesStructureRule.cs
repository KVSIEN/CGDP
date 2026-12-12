using System.Collections.Generic;
using CGD.Core;
using UnityEngine;

namespace CGD.Level
{
    // The fronts of the room's annexes (a shopfront pavilion, a kiosk hut: StructureSpace.Annex
    // with an area), each the strip of floor a tile out along the wall its doorway is in, handed
    // out as Frontage sites for the world's features: a shop's sign, vending machines beside its
    // door. A layer that goes last in a world's outside (LayeredStructureRule), after the annexes
    // are built and the other layers have stood their pieces; its features build from a stream of
    // their own, so the other layers build as they would without it.
    [CreateAssetMenu(fileName = "FrontagesStructureRule", menuName = "CGD/Level/Structure/Frontages")]
    public class FrontagesStructureRule : RoomStructureRule
    {
        [Tooltip("What stands along the annexes' fronts: the set's Frontage features")]
        [SerializeField] private FeatureSet _features;

        public override void Apply(RoomStructure structure, RandomStream random)
        {
            if (_features == null || !_features.Builds(SiteSlot.Frontage)) return;

            var built = new List<RectInt>();
            var fronts = new List<WorldSite>();
            foreach (StructureSpace space in structure.Spaces)
                if (space.Annex && space.HasArea && TryFront(structure, space.Area, out Vector2Int front)
                    && WorldSite.Front(structure, space.Area, front, built) is WorldSite site)
                    fronts.Add(site);
            _features.BuildOn(fronts, random.Fork("frontages"));
        }

        // The side of `area` its doorway is in: the first opening with one tile inside and the other out.
        private static bool TryFront(RoomStructure structure, RectInt area, out Vector2Int front)
        {
            foreach (PartitionEdge opening in structure.Openings)
            {
                bool inside = area.Contains(opening.Tile), other = area.Contains(opening.Other);
                if (inside == other) continue;
                front = inside ? opening.Other - opening.Tile : opening.Tile - opening.Other;
                return true;
            }
            front = default;
            return false;
        }
    }
}
