using UnityEngine;

namespace CGD.Level
{
    // A lift's shaft: one tile a cab rides up and down in, from floor at Bottom to floor at Top,
    // boarded at each stop from the tile beside it that way (BottomEntry, TopEntry: from the shaft
    // toward that floor), its call panels on the solid side (Wall: the room's wall or a block).
    // A gallery's lift (Gallery.Lift) is boarded from the same side at both stops, under and on its
    // deck; a tower core's (RoomStructure.TryAddLift) from the floor beside it at the bottom and
    // from its raised top at the top. A way up besides the stairs, never the only one: the room's
    // reachability counts stairs only, and enemies don't ride lifts yet.
    public sealed class LiftShaft
    {
        public LiftShaft(Vector2Int tile, int bottom, int top, Vector2Int bottomEntry, Vector2Int topEntry, Vector2Int wall)
        {
            Tile        = tile;
            Bottom      = bottom;
            Top         = top;
            BottomEntry = bottomEntry;
            TopEntry    = topEntry;
            Wall        = wall;
        }

        public Vector2Int Tile        { get; }
        public int        Bottom      { get; }
        public int        Top         { get; }
        public Vector2Int BottomEntry { get; }
        public Vector2Int TopEntry    { get; }
        public Vector2Int Wall        { get; }

        // The floor tiles it is boarded from, at the bottom and at the top.
        public Vector2Int BottomFloor => Tile + BottomEntry;
        public Vector2Int TopFloor    => Tile + TopEntry;
    }
}
