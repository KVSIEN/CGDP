namespace CGD.Map
{
    // Where the stairs of a link between decks stand: inside its two rooms when they are stacked one
    // over the other (a stair core cut out of both floors, opening into each room), in a shaft of
    // their own beside them, joined to each by a corridor, or up the wall of its lower room, which
    // rises into the deck above as one tall hall with the upper room beside it (ThroughLowerRoom).
    // Any leaves it to the level's build settings (LevelBuildSettings.StairCoreChance and
    // ThroughHallChance). Rooms not stacked get a shaft, or the hall where it fits. New values go
    // at the end: maps keep the number.
    public enum StairwellPlacement
    {
        Any,
        InsideRooms,
        Outside,
        ThroughLowerRoom,
    }
}
