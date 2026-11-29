using UnityEngine;
using CGD.Map;

namespace CGD.Level
{
    // A shaft joining a room on one deck to a room on the deck above (a connection whose rooms are
    // on neighbouring decks, MapGraph.ChangesDeck). It takes the same tiles on both decks, out of
    // every room: the lower deck's corridor runs to LowerEntry, beside the shaft, and the upper
    // deck's from UpperEntry, beside it on another side, so the stairs inside climb from one to
    // the other. The flights themselves are the geometry's to build.
    public sealed class LevelStairwell
    {
        public LevelStairwell(MapConnection connection, int lowerDeck, RectInt shaft, Vector2Int lowerEntry, Vector2Int upperEntry)
        {
            Connection = connection;
            LowerDeck  = lowerDeck;
            Shaft      = shaft;
            LowerEntry = lowerEntry;
            UpperEntry = upperEntry;
        }

        public MapConnection Connection { get; }
        public int           LowerDeck  { get; }
        public int           UpperDeck  => LowerDeck + 1;
        // Whether the shaft stands on `deck`: either of its ends.
        public bool Joins(int deck) => deck == LowerDeck || deck == UpperDeck;
        // The shaft's tiles, the same on both decks.
        public RectInt       Shaft      { get; }
        // The tile outside the shaft its lower and upper corridors reach it from.
        public Vector2Int    LowerEntry { get; }
        public Vector2Int    UpperEntry { get; }
    }
}
