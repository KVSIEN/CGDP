using System.Collections.Generic;
using UnityEngine;
using CGD.Algorithms;
using CGD.Core;

namespace CGD.Level
{
    // A barrier across the way in, a few tiles inside a doorway: two runs of inner wall either
    // side of the route in, with the gap where that route crosses. Low, it is a checkpoint line
    // to shoot over (TECH); full height, a baffle that pinches the entrance (VOID).
    //
    // A faction design lists one as its Entrance Barrier, and its fortification level (FactionLeanings)
    // says how many of a room's doorways get it (Fortify); in a structure list it barricades every doorway.
    // The line stands at least two tiles in, past the floor in front of the doorway that stays clear,
    // and never crosses a route, a pillar or stairs, or floor off the doorways' level. A barrier that
    // would leave fewer than two runs of wall, or cut floor off, is left out. It never divides the
    // room into zones. A doorway in a corner (walled on two sides) has no clear way in and is skipped.
    [CreateAssetMenu(fileName = "EntranceBarrierStructureRule", menuName = "CGD/Level/Structure/Entrance Barrier")]
    public class EntranceBarrierStructureRule : RoomStructureRule
    {
        // The fewest stretches of wall a barrier is built with.
        private const int MinEdges = 2;

        [Tooltip("Tiles in from the doorway the barrier stands behind. 2 is as close as the floor kept clear in front of a doorway allows")]
        [SerializeField, Min(2)] private int _depth = 2;
        [Tooltip("Tiles the barrier reaches to each side of the way in")]
        [SerializeField, Range(1, 4)] private int _halfWidth = 2;
        [Tooltip("Metres; 0 = full wall height, about 1.1 = low cover. Pulled into low (0.9–1.2) or high (2.2+) cover")]
        [SerializeField, Min(0f)] private float _height = 1.1f;

        // What share of a room's doorways a fortification level barricades, before the room's
        // design strength thins it.
        public static float ShareFor(TraitPriority fortification) => fortification switch
        {
            TraitPriority.High   => 1f,
            TraitPriority.Medium => 0.5f,
            _                    => 0f,
        };

        public override void Apply(RoomStructure structure, RandomStream random) => Fortify(structure, random, 1f);

        // Barricades each doorway with chance `share`; at 1 every one, with no random draw.
        public void Fortify(RoomStructure structure, RandomStream random, float share)
        {
            if (share <= 0f) return;
            foreach (Vector2Int entrance in structure.Entrances)
                if (share >= 1f || random.Chance(share)) TryBarricade(structure, entrance);
        }

        private bool TryBarricade(RoomStructure structure, Vector2Int entrance)
        {
            if (!TryInward(structure, entrance, out Vector2Int inward)) return false;

            var lateral = new Vector2Int(inward.y, inward.x);
            Vector2Int line = entrance + inward * _depth;
            float height = CoverHeights.Readable(_height);
            var edges = new List<PartitionEdge>();
            // The middle stays open, whatever the route does: the barrier always has its gap.
            for (int side = -_halfWidth; side <= _halfWidth; side++)
            {
                if (side == 0) continue;
                Vector2Int a = line + lateral * side, b = a + inward;
                if (CanWall(structure, a, b)) edges.Add(new PartitionEdge(a, b, height, dividesZones: false));
            }
            return edges.Count >= MinEdges && structure.TryAddPartition(edges);
        }

        // The way into the room from a doorway on its wall: away from its one side with no floor.
        private static bool TryInward(RoomStructure structure, Vector2Int entrance, out Vector2Int inward)
        {
            inward = default;
            int open = 0;
            foreach (Vector2Int side in GridNeighbours.Four)
            {
                if (structure.Contains(entrance + side)) continue;
                inward = -side;
                open++;
            }
            return open == 1;
        }

        private static bool CanWall(RoomStructure structure, Vector2Int a, Vector2Int b) =>
            structure.Contains(a) && structure.Contains(b)
            && structure.LevelOf(a) == 0 && structure.LevelOf(b) == 0
            && !structure.Has(a, RoomTileTags.Structure) && !structure.Has(b, RoomTileTags.Structure)
            && !structure.IsPartitioned(a, b) && !structure.EdgeMustStayOpen(a, b);
    }
}
