using UnityEngine;

namespace CGD.Level
{
    // A ladder up the side of a deck too high to mantle onto (RoomStructure.TryAddLedgeLadder): a
    // gallery's or an overpass's, at Level, climbed from the floor of Foot, beside it, through a gap
    // in the deck's railing onto Top. Another way onto the deck than its stairs: up the far end of
    // a gallery whose stair is at the other, or onto the middle of a bridge from the lane under it.
    public sealed class LedgeLadder
    {
        // A deck at least this many levels over the ladder's foot takes one: anything lower is
        // mantled (PlayerMovementSettings › Mantle Max Height 1.5 m, before a railing on top).
        public const int LeastRise = 2;

        public LedgeLadder(Vector2Int foot, Vector2Int top, int level)
        {
            Foot  = foot;
            Top   = top;
            Level = level;
        }

        // The floor tile the ladder stands on, in front of the deck.
        public Vector2Int Foot  { get; }
        // The deck tile it climbs onto, beside Foot.
        public Vector2Int Top   { get; }
        // The deck's level.
        public int        Level { get; }
        // From the foot toward the deck: the ladder's rungs face back the other way.
        public Vector2Int Back  => Top - Foot;
    }
}
