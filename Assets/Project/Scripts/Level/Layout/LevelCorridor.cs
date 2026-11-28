using System.Collections.Generic;
using UnityEngine;
using CGD.Map;

namespace CGD.Level
{
    // One run of corridor on one deck: a connection's whole corridor, or for a connection between
    // decks one of its two halves, from a room's doorway to the stairwell (LevelStairwell).
    public sealed class LevelCorridor
    {
        public LevelCorridor(MapConnection connection, int deck, IReadOnlyList<Vector2Int> tiles)
        {
            Connection = connection;
            Deck       = deck;
            Tiles      = tiles;
        }

        public MapConnection             Connection { get; }
        public int                       Deck       { get; }
        public IReadOnlyList<Vector2Int> Tiles      { get; }
    }
}
