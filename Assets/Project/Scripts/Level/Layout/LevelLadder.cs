using UnityEngine;
using CGD.Map;

namespace CGD.Level
{
    // A ladder up through a hatch from a room to the room stacked right over it, a second way
    // between two rooms a stairwell already joins (LadderPlanner): it stands on Tile in the lower
    // room, against the hatch's Back edge, and climbs through the lower room's ceiling and a hole
    // in the upper room's floor, where the climber steps off over that edge onto the tile past it.
    public sealed class LevelLadder
    {
        public LevelLadder(MapConnection connection, int lowerDeck, Vector2Int tile, Vector2Int back)
        {
            Connection = connection;
            LowerDeck  = lowerDeck;
            Tile       = tile;
            Back       = back;
        }

        public MapConnection Connection { get; }
        public int           LowerDeck  { get; }
        public int           UpperDeck  => LowerDeck + 1;
        // The hatch: floor in the lower room, a hole in the upper room's floor.
        public Vector2Int    Tile       { get; }
        // The way from the hatch's middle to the edge the ladder stands against.
        public Vector2Int    Back       { get; }
        // Where the climber steps off at the top, in the upper room.
        public Vector2Int    Exit       => Tile + Back;

        public bool Joins(int deck) => deck == LowerDeck || deck == UpperDeck;
    }
}
