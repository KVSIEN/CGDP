using System.Collections.Generic;
using UnityEngine;
using CGD.Core;

namespace CGD.Level
{
    // A dead end: a pocket against the room's wall, walled along both sides so it is entered only
    // from its open mouth. Off the routes and out of the traffic, it is where something waits in the
    // dark: a dead-end post (RoomEnemyPlanner) or a shadow pocket placed Off Route.
    //
    // A faction design lists one as its Dead End, and its dead-ends level's 60-30-10 share
    // (ConceptShare, FactionLeanings) is the chance of one for every 64 tiles of floor (Carve); in a
    // structure list it carves one for every 64 tiles.
    // The pocket lies on the ground floor, off the walkways and clear of doorways, pillars and stairs;
    // where it meets a corner the room's own wall closes that side. It never divides the room into
    // zones, and a pocket that would cut floor off is left out.
    [CreateAssetMenu(fileName = "DeadEndStructureRule", menuName = "CGD/Level/Structure/Dead End")]
    public class DeadEndStructureRule : RoomStructureRule
    {
        // Floor area one roll is written for; bigger rooms roll more often.
        private const float TilesPerRoll = 64f;
        private const int Attempts = 12;
        private const RoomTileTags KeepOut = RoomTileTags.Walkway | RoomTileTags.NearDoor | RoomTileTags.Centre
                                           | RoomTileTags.Structure | RoomTileTags.Stairs | RoomTileTags.Landing | RoomTileTags.Overpass;

        [Tooltip("Tiles the pocket reaches into the room from its wall")]
        [SerializeField, Min(2)] private int _depth = 3;
        [Tooltip("Tiles across the inside of the pocket")]
        [SerializeField, Range(1, 3)] private int _width = 2;
        [Tooltip("Metres; 0 = full wall height, about 1.1 = low cover. Pulled into low (0.9–1.2) or high (2.2+) cover")]
        [SerializeField, Min(0f)] private float _height;

        public override void Apply(RoomStructure structure, RandomStream random) => Carve(structure, random, 1f);

        // One roll for every 64 tiles of floor (at least one), each carving a dead end with chance
        // `share`; at 1 every roll does, with no random draw for the chance.
        public void Carve(RoomStructure structure, RandomStream random, float share)
        {
            if (share <= 0f) return;
            IReadOnlyList<Vector2Int> tiles = structure.Footprint.Tiles;
            int rolls = Mathf.Max(1, Mathf.RoundToInt(tiles.Count / TilesPerRoll));
            for (int roll = 0; roll < rolls; roll++)
                if (share >= 1f || random.Chance(share)) CarveOne(structure, tiles, random);
        }

        private void CarveOne(RoomStructure structure, IReadOnlyList<Vector2Int> tiles, RandomStream random)
        {
            for (int attempt = 0; attempt < Attempts; attempt++)
                if (TryCarve(structure, random.Pick(tiles))) return;
        }

        // A pocket whose back corner is `start`, against the wall behind it, reaching `_width` tiles
        // along the wall and `_depth` into the room.
        private bool TryCarve(RoomStructure structure, Vector2Int start)
        {
            if (!WallSites.TryInward(structure, start, out Vector2Int inward)) return false;
            var along = new Vector2Int(inward.y, inward.x);
            if (!IsPocket(structure, start, inward, along)) return false;

            float height = CoverHeights.Readable(_height);
            var edges = new List<PartitionEdge>();
            for (int depth = 0; depth < _depth; depth++)
            {
                Vector2Int row = start + inward * depth;
                if (!TryAddSide(structure, row, row - along, height, edges)) return false;
                Vector2Int last = row + along * (_width - 1);
                if (!TryAddSide(structure, last, last + along, height, edges)) return false;
            }
            // A pocket in a corner has one wall of its own; one with none would be just the corner.
            return edges.Count >= _depth && structure.TryAddPartition(edges);
        }

        // Every tile of the pocket is free ground floor against the room's wall, and its mouth opens
        // onto floor.
        private bool IsPocket(RoomStructure structure, Vector2Int start, Vector2Int inward, Vector2Int along)
        {
            for (int across = 0; across < _width; across++)
            {
                Vector2Int back = start + along * across;
                if (structure.Contains(back - inward)) return false;
                if (!structure.Contains(back + inward * _depth)) return false;
                for (int depth = 0; depth < _depth; depth++)
                {
                    Vector2Int tile = back + inward * depth;
                    if (!structure.Contains(tile) || structure.LevelOf(tile) != 0 || structure.Has(tile, KeepOut)) return false;
                }
            }
            return true;
        }

        // The pocket's side between `inside` and `outside`: where `outside` is no floor the room's
        // own wall closes it already.
        private static bool TryAddSide(RoomStructure structure, Vector2Int inside, Vector2Int outside, float height, List<PartitionEdge> edges)
        {
            if (!structure.Contains(outside)) return true;
            if (!WallSites.CanWall(structure, inside, outside)) return false;
            edges.Add(new PartitionEdge(inside, outside, height, dividesZones: false));
            return true;
        }
    }
}
