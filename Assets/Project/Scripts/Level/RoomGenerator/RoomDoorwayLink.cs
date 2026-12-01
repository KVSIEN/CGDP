namespace CGD.Level
{
    // How the room meets the neighbour behind one of its doorways, as rooms meet on a map: side by
    // side through one shared doorway, along a corridor (which may climb to a raised entrance), or
    // up or down to a neighbour on the deck above or below, stacked over or under the room: by a
    // stairwell beside the two rooms with a corridor to each (StairsUp, StairsDown), by a stair
    // core inside both (StairCoreUp, StairCoreDown), or by a stair inside the lower of the two,
    // which rises into the deck above as one tall hall with the upper room beside it (HallUp: this
    // room is the hall; HallDown: the neighbour below is). Any is rolled by the seed. New values go
    // at the end: scenes keep the number.
    public enum RoomDoorwayLink
    {
        Any,
        Direct,
        Corridor,
        StairsUp,
        StairsDown,
        StairCoreUp,
        StairCoreDown,
        HallUp,
        HallDown,
    }
}
