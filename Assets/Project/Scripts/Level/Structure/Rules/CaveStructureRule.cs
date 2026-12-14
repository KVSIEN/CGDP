using System.Collections.Generic;
using CGD.Algorithms;
using UnityEngine;
using CGD.Core;

namespace CGD.Level
{
    // A cave (BIO's depths): the room filled with rock but for winding passages and chambers.
    // The rock is grown by a cellular automaton from noise (smooth, natural blobs), then chambers
    // are opened by short drunkard's walks from the room's centre and a few spots spread through it.
    // Each rock tile becomes a block of rock from floor to ceiling (StructurePillar.Block), taken
    // only where it leaves the floor whole: every tile left open is reachable from every doorway,
    // so pockets the noise would seal stay open as nooks. Where the rock turns a corner (open floor
    // on two sides that meet) it is cut at 45° (DiagonalWall), so the passages read as hewn rather
    // than tiled. The routes from the doorways to the centre, the floor in front of each doorway
    // and the centre spot are never rock, so the way in is always a passage. List pits and other
    // floor features after it, on what is left.
    //
    // As a world's outside (IPlaceHost) the room's own place gets a chamber of its own (CaveChamber):
    // grown from open floor far from the way in, its mouth walled but for one doorway. Without a
    // chamber that fits, the place is furnished through the passages.
    [CreateAssetMenu(fileName = "CaveStructureRule", menuName = "CGD/Level/Structure/Cave")]
    public class CaveStructureRule : RoomStructureRule, IPlaceHost
    {
        // Spots tried as the place's chamber, farthest from the way in first.
        private const int ChamberSeeds = 6;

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
        [Tooltip("Cut the rock at 45° where it turns a corner, so passages read as hewn rather than tiled")]
        [SerializeField] private bool _roundCorners = true;

        [Header("The place's chamber")]
        [Tooltip("Least and most tiles of floor in the chamber that holds the room's own place")]
        [SerializeField] private Vector2Int _placeChamberTiles = new(6, 20);
        [Tooltip("Most tile edges of open mouth the chamber may have; all but one are walled, the last its doorway")]
        [SerializeField, Min(1)] private int _widestMouth = 5;
        [Tooltip("Metres tall the chamber's doorway is")]
        [SerializeField, Min(1f)] private float _doorHeight = BuildingPlan.DefaultDoorHeight;

        public override void Apply(RoomStructure structure, RandomStream random) => Carve(structure, random);

        public bool CanHost => true;

        public void Apply(RoomStructure structure, RandomStream random, HostedPlace place)
        {
            Carve(structure, random);
            if (place.Function != null) TryChamberFor(structure, place);
        }

        private void Carve(RoomStructure structure, RandomStream random)
        {
            RectInt bounds = structure.Footprint.Bounds;
            bool[,] rock = CellularAutomaton.Run(CellularAutomaton.RandomFill(bounds.width, bounds.height, _rockChance, random), _rounds);
            OpenChambers(structure, rock, bounds, random);

            foreach (Vector2Int tile in structure.Footprint.Tiles)
            {
                if (!rock[tile.x - bounds.xMin, tile.y - bounds.yMin] || !structure.IsOpen(tile)) continue;
                if (_roundCorners && TryCorner(structure, rock, bounds, tile, out DiagonalWall corner) && structure.TryAddDiagonals(new[] { corner })) continue;
                structure.TryAddBlock(tile, _rockWidth, _rockPrefab);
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

        // A rock tile with open floor on exactly two sides, and those two meeting at a corner:
        // a 45° wall across it, facing the open corner. The rock behind it closes the other half.
        private static bool TryCorner(RoomStructure structure, bool[,] rock, RectInt bounds, Vector2Int tile, out DiagonalWall corner)
        {
            corner = default;
            Vector2Int open = Vector2Int.zero;
            int sides = 0;
            foreach (Vector2Int side in GridNeighbours.Four)
            {
                Vector2Int next = tile + side;
                if (!structure.Contains(next) || rock[next.x - bounds.xMin, next.y - bounds.yMin]) continue;
                open += side;
                sides++;
            }
            // Two open sides that meet sum to a diagonal step; two opposite ones cancel out.
            if (sides != 2 || open.x == 0 || open.y == 0) return false;

            // "/" faces (1, -1) and (-1, 1); "\" faces (1, 1) and (-1, -1).
            corner = new DiagonalWall(tile, rising: open.x != open.y);
            return true;
        }

        private static bool FarFromAll(Vector2Int tile, List<Vector2Int> others, int distance)
        {
            foreach (Vector2Int other in others)
                if (Mathf.Abs(tile.x - other.x) + Mathf.Abs(tile.y - other.y) < distance) return false;
            return true;
        }

        // The place's chamber: the mouth walled but for a doorway on the side nearest the way in,
        // the floor inside its own zone, set apart from what is built after (RoomTileTags.Enclosed)
        // and furnished as the place.
        private void TryChamberFor(RoomStructure structure, HostedPlace place)
        {
            Vector2 wayIn = WayIn(structure);
            CaveChamber chamber = CaveChamber.Find(structure, Seeds(structure, wayIn), _placeChamberTiles.x, _placeChamberTiles.y, _widestMouth);
            if (chamber == null) return;

            (Vector2Int inside, Vector2Int outside) door = Doorway(structure, chamber, wayIn);
            var walls = new List<PartitionEdge>();
            foreach ((Vector2Int inside, Vector2Int outside) edge in chamber.Mouth)
                if (edge != door) walls.Add(new PartitionEdge(edge.inside, edge.outside, 0f, dividesZones: false));
            if (walls.Count > 0 && !structure.TryAddPartition(walls)) return;

            structure.AddOpening(new PartitionEdge(door.inside, door.outside, _doorHeight, dividesZones: false), separatesZones: true);
            structure.Tag(door.inside, RoomTileTags.Access);
            structure.Tag(door.outside, RoomTileTags.Access);
            foreach (Vector2Int tile in chamber.Tiles) structure.Tag(tile, RoomTileTags.Enclosed);
            BuildingBlueprintWriter.TagWalls(structure, chamber.Tiles);
            structure.AddSpace(chamber.Tiles[0], place.Function, place.Function.DisplayName, place.Layout);
        }

        private static Vector2 WayIn(RoomStructure structure) =>
            structure.Arrival ?? (structure.Entrances.Count > 0 ? structure.Entrances[0] : structure.Footprint.Anchor);

        // Open floor, farthest from the way in first, each a few tiles from those before it.
        private static List<Vector2Int> Seeds(RoomStructure structure, Vector2 wayIn)
        {
            var open = new List<Vector2Int>();
            foreach (Vector2Int tile in structure.Footprint.Tiles)
                if (structure.IsOpen(tile) && structure.IsFree(tile)) open.Add(tile);
            open.Sort((a, b) => (b - wayIn).sqrMagnitude.CompareTo((a - wayIn).sqrMagnitude));

            var seeds = new List<Vector2Int>();
            foreach (Vector2Int tile in open)
            {
                if (seeds.Count >= ChamberSeeds) break;
                if (FarFromAll(tile, seeds, 4)) seeds.Add(tile);
            }
            return seeds;
        }

        private static (Vector2Int, Vector2Int) Doorway(RoomStructure structure, CaveChamber chamber, Vector2 wayIn)
        {
            (Vector2Int, Vector2Int) door = default;
            float nearest = float.MaxValue;
            foreach ((Vector2Int inside, Vector2Int outside) edge in chamber.Mouth)
            {
                if (!CaveChamber.OpensOntoFloor(structure, edge)) continue;
                float distance = (edge.outside - wayIn).sqrMagnitude;
                if (distance >= nearest) continue;
                nearest = distance;
                door = edge;
            }
            return door;
        }
    }
}
