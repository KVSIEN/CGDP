using System.Collections.Generic;
using UnityEngine;
using CGD.Algorithms;
using CGD.Core;

namespace CGD.Level
{
    // Lays balconies along a tall room's walls (Gallery): a deck at least GalleryClearance levels
    // up against a straight stretch of wall, with standing room under it, a stair from the floor
    // onto one end, or onto both (a double stair) where the chance falls and the wall is long
    // enough, or else, by chance, a lift at the far end (Gallery.HasLift), so the way up and the way
    // down differ, or, failing both, often a ladder up its far end (LedgeLadder). The highest level
    // the ceiling leaves headroom for, within Level, is used (with Fit Lower Levels, the highest
    // whose stairs still fit the wall). The longest
    // stretches of flat wall-side floor are tried first, each placed in their middle, then from
    // either end; RoomStructure.TryAddGallery keeps doorways, the centre and the room's routes clear.
    // List it after the rules that raise or sink floor, which it keeps off.
    //
    // Does nothing, and draws no random number, in a room too low for a gallery or with no wall to put one on.
    [CreateAssetMenu(fileName = "GalleryStructureRule", menuName = "CGD/Level/Structure/Gallery")]
    public class GalleryStructureRule : RoomStructureRule
    {
        [SerializeField, Range(1, 2)] private int _count = 1;
        [Tooltip("The deck's level, lowest and highest (a level is 1 m; 3 leaves 2.8 m of standing room under it). The highest the ceiling allows is used")]
        [SerializeField] private IntRange _level = new(3, 4);
        [Tooltip("Deck tiles along the wall, fewest and most")]
        [SerializeField] private IntRange _deck = new(3, 8);
        [Tooltip("The chance of a stair at both ends rather than one, where the wall is long enough")]
        [SerializeField, Range(0f, 1f)] private float _doubleStairChance = 0.5f;
        [Tooltip("The chance, with a stair at one end only, of a lift at the other: a cab riding from the floor to the deck's end, so the gallery makes a loop")]
        [SerializeField, Range(0f, 1f)] private float _liftChance = 0.5f;
        [Tooltip("The chance, with a stair at one end only and no lift, of a ladder up the deck's open side at its far end (LedgeLadder), so the gallery makes a loop")]
        [SerializeField, Range(0f, 1f)] private float _ladderChance = 0.6f;
        [Tooltip("Where a wall is too short for a gallery at the highest level (its stairs climb a tile a level), try each lower level down to the lowest. Off = the highest level or none")]
        [SerializeField] private bool _fitLowerLevels;

        public override void Apply(RoomStructure structure, RandomStream random)
        {
            int level = HighestLevel(structure);
            if (level < RoomElevation.GalleryClearance) return;
            List<(List<Vector2Int> run, Vector2Int wall)> runs = WallRuns(structure);
            if (runs.Count == 0) return;

            bool both = random.Chance(_doubleStairChance);
            bool lift = random.Chance(_liftChance) && !both;
            int deck = Mathf.Max(1, _deck.Evaluate(random));
            runs.Sort((a, b) => b.run.Count.CompareTo(a.run.Count));

            // Its own stream: the ladders don't move anything else the rule lays.
            RandomStream ladders = random.Fork("ledge ladders");
            int laid = 0;
            foreach ((List<Vector2Int> run, Vector2Int wall) in runs)
            {
                if (laid >= _count) break;
                if (TryLayAnyLevel(structure, run, wall, level, deck, both, lift))
                {
                    AddLadder(structure, structure.Galleries[structure.Galleries.Count - 1], ladders.Chance(_ladderChance));
                    laid++;
                }
            }
        }

        // A ladder from the floor up the open side of the deck's far end, where nothing else makes
        // the gallery a loop (one stair, no lift) and `chance` fell.
        private static void AddLadder(RoomStructure structure, Gallery gallery, bool chance)
        {
            if (!chance || gallery.StairsBothEnds || gallery.HasLift || gallery.Deck.Count == 0) return;
            Vector2Int end = gallery.Deck[gallery.Deck.Count - 1];
            structure.TryAddLedgeLadder(new LedgeLadder(end - gallery.Wall, end, gallery.Level));
        }

        // At `level`, or with Fit Lower Levels at each level below it in turn (shorter stairs fit
        // shorter walls); at each, falling back to a single stair where a second stair or a lift
        // will not fit. No random draw, so trying more levels moves nothing else.
        private bool TryLayAnyLevel(RoomStructure structure, List<Vector2Int> run, Vector2Int wall, int level, int deck, bool both, bool lift)
        {
            int lowest = _fitLowerLevels ? Mathf.Max(_level.Min, RoomElevation.GalleryClearance) : level;
            for (int at = level; at >= lowest; at--)
                if (TryLay(structure, run, wall, at, deck, _deck.Min, both, lift)
                    || ((both || lift) && TryLay(structure, run, wall, at, deck, _deck.Min, false, false)))
                    return true;
            return false;
        }

        // The highest deck level within Level that leaves headroom under the ceiling; 0 when none does.
        private int HighestLevel(RoomStructure structure)
        {
            for (int level = _level.Max; level >= Mathf.Max(_level.Min, RoomElevation.GalleryClearance); level--)
                if (structure.AllowsDeck(level)) return level;
            return 0;
        }

        // A gallery on this stretch, nearest its middle first, each way along it. Its deck shortens
        // to fit, down to `minDeck` tiles, leaving a tile of the stretch in front of each stair for
        // its foot, and a tile at its far end for a lift's shaft with `lift`.
        private static bool TryLay(RoomStructure structure, List<Vector2Int> run, Vector2Int wall, int level, int deck, int minDeck, bool both, bool lift)
        {
            // Tiles of the run that are not deck: the stairs, and a lift's shaft.
            int notDeck = level * (both ? 2 : 1) + (lift ? 1 : 0), feet = both ? 2 : 1;
            int length = Mathf.Min(Mathf.Max(1, deck), run.Count - feet - notDeck) + notDeck;
            if (length - notDeck < Mathf.Max(1, minDeck)) return false;

            int middle = (run.Count - length) / 2;
            for (int offset = 0; offset <= run.Count - length; offset++)
                foreach (int start in new[] { middle - offset, middle + offset })
                {
                    if (start < 0 || start > run.Count - length || (offset == 0 && start != middle)) continue;
                    foreach (bool reversed in new[] { false, true })
                    {
                        List<Vector2Int> window = run.GetRange(start, length);
                        if (reversed) window.Reverse();
                        if (structure.TryAddGallery(new Gallery(level, wall, window, both, lift))) return true;
                    }
                }
            return false;
        }

        // Every straight stretch of flat floor along a wall: the tiles whose neighbour toward
        // `wall` is off the floor plan, in order along it, for each wall direction.
        private static List<(List<Vector2Int>, Vector2Int)> WallRuns(RoomStructure structure)
        {
            var runs = new List<(List<Vector2Int>, Vector2Int)>();
            foreach (Vector2Int wall in GridNeighbours.Four)
            {
                var beside = new HashSet<Vector2Int>();
                foreach (Vector2Int tile in structure.Footprint.Tiles)
                    if (structure.LevelOf(tile) == 0 && !structure.Contains(tile + wall)) beside.Add(tile);

                var along = new Vector2Int(Mathf.Abs(wall.y), Mathf.Abs(wall.x));
                foreach (Vector2Int tile in structure.Footprint.Tiles)
                {
                    if (!beside.Contains(tile) || beside.Contains(tile - along)) continue;
                    var run = new List<Vector2Int>();
                    for (Vector2Int t = tile; beside.Contains(t); t += along) run.Add(t);
                    runs.Add((run, wall));
                }
            }
            return runs;
        }
    }
}
