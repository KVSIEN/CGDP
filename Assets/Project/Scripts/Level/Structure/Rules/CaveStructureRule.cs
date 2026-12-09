using System.Collections.Generic;
using CGD.Algorithms;
using UnityEngine;
using CGD.Core;

namespace CGD.Level
{
    // A cave (BIO's depths): the room filled with rock but for winding passages and chambers.
    // The rock is grown by a cellular automaton from noise (smooth, natural blobs), then chambers
    // are opened by short drunkard's walks from the room's centre and a few spots spread through it.
    // Each rock tile becomes a block of rock from floor to ceiling (a free-standing pillar as wide
    // as a tile), taken only where it leaves the floor whole: every tile left open is reachable from
    // every doorway, so pockets the noise would seal stay open as nooks. The routes from the doorways
    // to the centre, the floor in front of each doorway and the centre spot are never rock, so the
    // way in is always a passage. List pits and other floor features after it, on what is left.
    [CreateAssetMenu(fileName = "CaveStructureRule", menuName = "CGD/Level/Structure/Cave")]
    public class CaveStructureRule : RoomStructureRule
    {
        [Tooltip("Share of the room that starts as rock before the automaton smooths it: more is a tighter cave")]
        [SerializeField, Range(0.2f, 0.7f)] private float _rockChance = 0.45f;
        [Tooltip("Rounds of the automaton: more is smoother rock")]
        [SerializeField, Range(1, 8)] private int _rounds = 4;
        [Tooltip("Chambers opened through the rock, the room's centre being one")]
        [SerializeField] private IntRange _chambers = new(2, 3);
        [Tooltip("Steps each chamber's walk takes: more is a bigger chamber")]
        [SerializeField, Min(1)] private int _chamberSteps = 40;
        [Tooltip("Metres across each block of rock: the level's tile size, so neighbouring blocks close up")]
        [SerializeField, Min(0.5f)] private float _rockWidth = 3f;
        [Tooltip("Drawn for each block, stretched to it (1 m wide and tall). Empty = a plain box")]
        [SerializeField] private GameObject _rockPrefab;

        public override void Apply(RoomStructure structure, RandomStream random)
        {
            RectInt bounds = structure.Footprint.Bounds;
            bool[,] rock = CellularAutomaton.Run(CellularAutomaton.RandomFill(bounds.width, bounds.height, _rockChance, random), _rounds);
            OpenChambers(structure, rock, bounds, random);

            foreach (Vector2Int tile in structure.Footprint.Tiles)
            {
                if (!rock[tile.x - bounds.xMin, tile.y - bounds.yMin] || !structure.IsOpen(tile)) continue;
                structure.TryAddPillar(tile + Vector2.one * 0.5f, _rockWidth, _rockPrefab);
            }
        }

        // Clears rock along short random walks: one from the centre, the rest from open floor
        // spread through the room.
        private void OpenChambers(RoomStructure structure, bool[,] rock, RectInt bounds, RandomStream random)
        {
            var starts = new List<Vector2Int> { Vector2Int.FloorToInt(structure.Footprint.Anchor) };
            var others = new List<Vector2Int>();
            foreach (Vector2Int tile in structure.Footprint.Tiles)
                if (structure.IsOpen(tile) && !structure.Has(tile, RoomTileTags.Edge)) others.Add(tile);
            random.Shuffle(others);
            int wanted = _chambers.Evaluate(random);
            for (int i = 0; i < others.Count && starts.Count < wanted; i++)
                if (FarFromAll(others[i], starts, Mathf.Min(bounds.width, bounds.height) / 3)) starts.Add(others[i]);

            foreach (Vector2Int start in starts)
                foreach (Vector2Int tile in DrunkardsWalk.Walk(start, _chamberSteps, random, structure.Contains))
                    rock[tile.x - bounds.xMin, tile.y - bounds.yMin] = false;
        }

        private static bool FarFromAll(Vector2Int tile, List<Vector2Int> others, int distance)
        {
            foreach (Vector2Int other in others)
                if (Mathf.Abs(tile.x - other.x) + Mathf.Abs(tile.y - other.y) < distance) return false;
            return true;
        }
    }
}
