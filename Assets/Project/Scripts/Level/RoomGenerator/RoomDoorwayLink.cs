namespace CGD.Level
{
    // How the room meets the neighbour behind one of its doorways, as rooms meet on a map: side by
    // side through one shared doorway, along a corridor (which may climb to a raised entrance), or
    // up or down a stairwell to a neighbour on the deck above or below. Any is rolled by the seed.
    public enum RoomDoorwayLink
    {
        Any,
        Direct,
        Corridor,
        StairsUp,
        StairsDown,
    }
}
