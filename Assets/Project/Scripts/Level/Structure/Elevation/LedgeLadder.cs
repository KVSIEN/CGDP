using UnityEngine;

namespace CGD.Level
{
    // A ladder up the side of a deck or a ledge too high to mantle onto (RoomStructure.TryAddLedgeLadder):
    // a gallery's or an overpass's deck, or raised floor a storey up (a long-flight platform's), at
    // Level, climbed from the floor of Foot, beside it, through a gap in the railing or half wall
    // onto Top. Another way up than the stairs: up the far end of a gallery whose stair is at the
    // other, onto the middle of a bridge from the lane under it, or up a platform's far side.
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
        // The deck or raised floor tile it climbs onto, beside Foot.
        public Vector2Int Top   { get; }
        // The deck's or the raised floor's level.
        public int        Level { get; }
        // From the foot toward the deck: the ladder's rungs face back the other way.
        public Vector2Int Back  => Top - Foot;
    }
}
