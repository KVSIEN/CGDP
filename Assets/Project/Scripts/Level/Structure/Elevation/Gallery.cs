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
    // An approach (Approach) is no balcony: a grand stair climbing straight at the wall, onto a row
    // against it that is solid to the top, a keep's way in from the ground (KeepApproach).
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

        private Gallery(int level, Vector2Int wall, Vector2Int along, IReadOnlyList<Vector2Int> run, List<GalleryFlight> stairs, List<Vector2Int> deck,
                        List<Vector2Int> landings, int landingLevel, bool approaches = false)
        {
            Level        = level;
            Wall         = wall;
            Along        = along;
            Run          = run;
            Stairs       = stairs;
            Deck         = deck;
            Landings     = landings;
            LandingLevel = landingLevel;
            Approaches   = approaches;
        }

        // A grand stair `level` up, climbing straight toward `wall` onto `top`: the tiles against
        // the wall it arrives on, in order along it, solid to the top (its deck). In front of each,
        // a column of flights a level a tile from the floor; with `landing`, broken half way by a
        // row solid to the landing's level, where the climb pauses. As wide as `top`, a tile deeper
        // than its climb with a landing. Null under two levels.
        public static Gallery Approach(int level, Vector2Int wall, IReadOnlyList<Vector2Int> top, bool landing)
        {
            if (level < 2 || top.Count == 0) return null;

            Vector2Int along = top.Count > 1 ? top[1] - top[0] : new Vector2Int(-wall.y, wall.x);
            int upper = landing ? level / 2 : level, lower = level - upper;
            var stairs = new List<GalleryFlight>(top.Count * level);
            var landings = new List<Vector2Int>(landing ? top.Count : 0);
            foreach (Vector2Int head in top)
            {
                int row = 1;
                for (int i = 0; i < upper; i++, row++) stairs.Add(new GalleryFlight(head - wall * row, wall, level - 1 - i));
                if (!landing) continue;
                landings.Add(head - wall * row++);
                for (int i = 0; i < lower; i++, row++) stairs.Add(new GalleryFlight(head - wall * row, wall, lower - 1 - i));
            }
            return new Gallery(level, wall, along, top, stairs, new List<Vector2Int>(top), landings, lower, approaches: true);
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
            return new Gallery(level, wall, along, run, stairs, deck, landings, lower);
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
        // solid up to LandingLevel; an approach's row half way up. None on a straight gallery.
        public IReadOnlyList<Vector2Int>    Landings { get; }
        public int                          LandingLevel { get; }
        public bool                         Turns => Landings.Count > 0 && !Approaches;
        // A grand stair straight at the wall (Approach): its deck is solid from the floor, not a balcony.
        public bool                         Approaches { get; }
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

        // The tiles it fills from the floor up, which nobody walks under: its stairs, landings and
        // lift shaft, and an approach's deck.
        public IEnumerable<Vector2Int> Solid
        {
            get
            {
                foreach (GalleryFlight flight in Stairs) yield return flight.Tile;
                foreach (Vector2Int tile in Landings) yield return tile;
                if (HasLift) yield return LiftTile;
                if (!Approaches) yield break;
                foreach (Vector2Int tile in Deck) yield return tile;
            }
        }
    }
}
