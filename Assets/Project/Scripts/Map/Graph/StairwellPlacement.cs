namespace CGD.Map
{
    // Where the stairs of a link between decks stand, when its two rooms are stacked one over the
    // other: inside them (a stair core cut out of both floors, opening into each room), or in a
    // shaft of their own beside them, joined to each by a corridor. Any leaves it to the level's
    // build settings (LevelBuildSettings.StairCoreChance). Rooms not stacked always get a shaft.
    public enum StairwellPlacement
    {
        Any,
        InsideRooms,
        Outside,
    }
}
