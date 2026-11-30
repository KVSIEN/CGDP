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
        }

        public int                          Level  { get; }
        // From the run toward the wall it stands against.
        public Vector2Int                   Wall   { get; }
        // The way the run goes, from its first stair.
        public Vector2Int                   Along  { get; }
        // Every tile along the wall, stairs, deck and lift shaft, in order.
        public IReadOnlyList<Vector2Int>    Run    { get; }
        public IReadOnlyList<Vector2Int>    Deck   { get; }
        public IReadOnlyList<GalleryFlight> Stairs { get; }
        public bool                         StairsBothEnds { get; }
        public bool                         HasLift { get; }
        // The lift's shaft, at the run's end past the deck (HasLift only).
        public Vector2Int                   LiftTile { get; }
        // The floor tile the cab is boarded from at the bottom: under the deck's last tile.
        public Vector2Int                   LiftFoot => LiftTile - Along;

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
