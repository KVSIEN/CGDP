using UnityEngine;

namespace CGD.Player
{
    // What one look around the upright eye found: how much room there is on each side of it,
    // and on which sides a corner is worth peeking. Sides are -1 (left) and +1 (right).
    public readonly struct CornerSample
    {
        // Horizontal unit vector to the player's right.
        public readonly Vector3 Right;

        private readonly float _gapLeft;
        private readonly float _gapRight;
        private readonly bool  _cornerLeft;
        private readonly bool  _cornerRight;

        public CornerSample(Vector3 right, float gapLeft, float gapRight, bool cornerLeft, bool cornerRight)
        {
            Right        = right;
            _gapLeft     = gapLeft;
            _gapRight    = gapRight;
            _cornerLeft  = cornerLeft;
            _cornerRight = cornerRight;
        }

        // Distance from the eye to the nearest solid thing on that side — scenery, characters
        // or loose objects alike — or infinity when nothing is within reach.
        public float Gap(int side) => side < 0 ? _gapLeft : _gapRight;

        public bool IsCorner(int side) => side < 0 ? _cornerLeft : _cornerRight;
    }
}
