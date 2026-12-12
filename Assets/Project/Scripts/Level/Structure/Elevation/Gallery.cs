using System.Collections.Generic;
using UnityEngine;

namespace CGD.Level
{
    // A balcony along one of a tall room's walls, above its floor (RoomStructure.TryAddGallery): a
    // straight run of deck tiles at Level against the wall toward Wall, with standing room under
    // it, and a stair at one or both of its ends climbing from the floor beside the wall, a level
    // a tile, onto it. The stair's tiles are solid blocks (nobody walks the floor under them); the
    // floor under the deck stays walkable. Railed along its open side and at an end with no stair.
    // With a lift (HasLift, one stair only), the run's last tile is its shaft instead: a cab
    // riding from the floor up to the deck's end, boarded from the deck and, at the bottom, from
    // the floor under the deck's end (LiftFoot); the two make a loop, up one way and down the other.
    // A lookout and a way up, never the only way anywhere: the floor round it stays whole.
    // A turning gallery (Turning) climbs in half the wall: a flight up the floor beside the wall to
    // a landing half way up, then back along the wall onto the deck; a tall hall's entrance gallery
    // takes one where the wall is too short for the straight stair.
    public sealed class Gallery
    {
        // `run`: the tiles along the wall, in order; `level`: the deck's; a stair takes the first
        // `level` tiles of the run, and the last `level` too when `stairsBothEnds`; otherwise, with
        // `lift`, the last tile is the lift's shaft.
        public Gallery(int level, Vector2Int wall, IReadOnlyList<Vector2Int> run, bool stairsBothEnds, bool lift = false)
        {
            Level = level;
            Wall  = wall;
            Along = run.Count > 1 ? run[1] - run[0] : Vector2Int.zero;

            var stairs = new List<GalleryFlight>();
            var deck = new List<Vector2Int>();
            int stairTiles = Mathf.Max(1, level);
            HasLift = lift && !stairsBothEnds && run.Count > stairTiles + 1;
            if (HasLift) LiftTile = run[run.Count - 1];
            for (int i = 0; i < run.Count; i++)
            {
                if (HasLift && i == run.Count - 1) break;
                if (i < stairTiles) stairs.Add(new GalleryFlight(run[i], Along, i));
                else if (stairsBothEnds && i >= run.Count - stairTiles) stairs.Add(new GalleryFlight(run[i], -Along, run.Count - 1 - i));
                else deck.Add(run[i]);
            }
            Run    = run;
            Deck   = deck;
            Stairs = stairs;
            StairsBothEnds = stairsBothEnds;
            Landings = System.Array.Empty<Vector2Int>();
        }

        private Gallery(int level, Vector2Int wall, IReadOnlyList<Vector2Int> run, List<GalleryFlight> stairs, List<Vector2Int> deck,
                        List<Vector2Int> landings, int landingLevel)
        {
            Level        = level;
            Wall         = wall;
            Along        = run[1] - run[0];
            Run          = run;
            Stairs       = stairs;
            Deck         = deck;
            Landings     = landings;
            LandingLevel = landingLevel;
        }

        // A turning gallery `level` up against the wall toward `wall`. `run`: the tiles along the
        // wall, the landing first, then the upper flight's (climbing toward the deck from the
        // landing's level, half the climb), then the deck's. The lower flight climbs the other half
        // from the floor, up the tiles beside the upper one (away from the wall) to the landing's
        // second tile, beside the first. Null when `run` is too short for its flights and a deck.
        public static Gallery Turning(int level, Vector2Int wall, IReadOnlyList<Vector2Int> run)
        {
            int lower = level / 2, upper = level - lower;
            if (lower < 1 || run.Count < upper + 2) return null;

            Vector2Int along = run[1] - run[0], inward = -wall;
            var stairs = new List<GalleryFlight>(level);
            for (int i = 1; i <= upper; i++) stairs.Add(new GalleryFlight(run[i], along, lower + i - 1));
            for (int step = 0; step < lower; step++) stairs.Add(new GalleryFlight(run[0] + inward + along * (lower - step), -along, step));
            var deck = new List<Vector2Int>();
            for (int i = upper + 1; i < run.Count; i++) deck.Add(run[i]);
            var landings = new List<Vector2Int> { run[0], run[0] + inward };
            return new Gallery(level, wall, run, stairs, deck, landings, lower);
        }

        public int                          Level  { get; }
        // From the run toward the wall it stands against.
        public Vector2Int                   Wall   { get; }
        // The way the run goes, from its first stair.
        public Vector2Int                   Along  { get; }
        // Every tile along the wall, stairs, deck and lift shaft (and a turning gallery's landing), in order.
        public IReadOnlyList<Vector2Int>    Run    { get; }
        public IReadOnlyList<Vector2Int>    Deck   { get; }
        public IReadOnlyList<GalleryFlight> Stairs { get; }
        public bool                         StairsBothEnds { get; }
        public bool                         HasLift { get; }
        // A turning gallery's landing (Turning): its tile against the wall and the one beside it,
        // solid up to LandingLevel. None on a straight gallery.
        public IReadOnlyList<Vector2Int>    Landings { get; }
        public int                          LandingLevel { get; }
        public bool                         Turns => Landings.Count > 0;
        // The lift's shaft, at the run's end past the deck (HasLift only).
        public Vector2Int                   LiftTile { get; }
        // The floor tile the cab is boarded from at the bottom: under the deck's last tile.
        public Vector2Int                   LiftFoot => LiftTile - Along;
        // Its lift as a shaft (HasLift only, else null): boarded under and on the deck's last tile,
        // its panels on the room's wall.
        public LiftShaft                    Lift => HasLift ? new LiftShaft(LiftTile, 0, Level, -Along, -Along, Wall) : null;

        // The floor tile in front of each stair's first step, in line with the run: where the climb starts.
        public IEnumerable<Vector2Int> Feet
        {
            get
            {
                foreach (GalleryFlight flight in Stairs)
                    if (flight.Step == 0) yield return flight.Tile - flight.Up;
            }
        }
    }
}
