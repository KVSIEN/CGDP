using System.Collections.Generic;
using UnityEngine;

namespace CGD.Level
{
    // A deck across a tall room from one gallery to another facing it (RoomStructure.TryAddSkybridge):
    // a straight run of tiles at Level from a deck tile of the first gallery to a deck tile of the
    // second, walked onto from their open sides, with standing room under it all the way. It has no
    // stairs of its own: the galleries' are its ways up. Railed along both sides; the galleries'
    // railings are left open where it meets them. A second way between the galleries and a lookout
    // over the middle of the room, never a way anywhere the floor doesn't already reach.
    public sealed class Skybridge
    {
        // `start` and `end`: the galleries' deck tiles it joins; the deck is every tile between them.
        public Skybridge(int level, Vector2Int start, Vector2Int end)
        {
            Level = level;
            Start = start;
            End   = end;
            Vector2Int span = end - start;
            Along = new Vector2Int(System.Math.Sign(span.x), System.Math.Sign(span.y));

            var deck = new List<Vector2Int>();
            if ((span.x == 0) != (span.y == 0))
                for (Vector2Int tile = start + Along; tile != end; tile += Along) deck.Add(tile);
            Deck = deck;
        }

        public int                       Level { get; }
        // The gallery deck tile at each end.
        public Vector2Int                Start { get; }
        public Vector2Int                End   { get; }
        // The way it runs, from Start to End (zero for ends not in line).
        public Vector2Int                Along { get; }
        public IReadOnlyList<Vector2Int> Deck  { get; }

        // Whether its deck crosses over `tile`.
        public bool Spans(Vector2Int tile)
        {
            foreach (Vector2Int deck in Deck)
                if (deck == tile) return true;
            return false;
        }

        // Whether it meets the gallery deck tile `tile` from side `side` (the gallery's open side there).
        public bool Meets(Vector2Int tile, Vector2Int side) => (tile == Start && side == Along) || (tile == End && side == -Along);
    }
}
