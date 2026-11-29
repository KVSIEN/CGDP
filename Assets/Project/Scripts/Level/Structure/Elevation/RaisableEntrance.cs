using UnityEngine;

namespace CGD.Level
{
    // A doorway the room's floor may be raised in front of, so it opens onto a landing or gallery
    // instead of the room's floor, and how far: as many levels as the corridor beyond can climb
    // to meet it (CorridorSteps, worked out by LevelLayoutBuilder). `Tile` is the floor tile
    // inside the doorway, `Outward` the side of it the doorway is on.
    public readonly struct RaisableEntrance
    {
        public RaisableEntrance(Vector2Int tile, Vector2Int outward, int highest)
        {
            Tile    = tile;
            Outward = outward;
            Highest = highest;
        }

        public Vector2Int Tile    { get; }
        public Vector2Int Outward { get; }
        public int        Highest { get; }
    }
}
