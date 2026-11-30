namespace CGD.Level
{
    // What a hallway spot holds (HallwayDressing has the prefabs for each).
    public enum HallwayPieceKind
    {
        // Searchable furniture against a wall, sharing in the level's search finds.
        Search,
        // Searchable furniture by a stairwell's end, where a branch up or down pays best.
        StairwellCache,
        // A supply case that always holds something, outside the search finds.
        Emergency,
        // Searchable furniture at the far end of a gallery, a reason to climb up to it.
        Lookout,
    }
}
