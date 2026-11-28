using UnityEngine;

namespace CGD.Level
{
    // A window between two rooms that stand one solid tile apart: a slot through that tile at eye
    // height (WallGaps), seen through standing from either room, too high to climb into and too
    // low to fit through. Planned by RoomWindowPlanner, built by LevelWallBuilder, seen through by
    // RoomPortals.
    public readonly struct RoomWindow
    {
        public RoomWindow(LevelRoom a, LevelRoom b, Vector2Int slot, Vector2Int across)
        {
            A      = a;
            B      = b;
            Slot   = slot;
            Across = across;
        }

        public LevelRoom  A      { get; }
        public LevelRoom  B      { get; }
        // The solid tile the window runs through.
        public Vector2Int Slot   { get; }
        // One step from A's side to B's, along a row or a column.
        public Vector2Int Across { get; }
        // The floor tile in each room the window opens onto.
        public Vector2Int TileA  => Slot - Across;
        public Vector2Int TileB  => Slot + Across;
    }
}
