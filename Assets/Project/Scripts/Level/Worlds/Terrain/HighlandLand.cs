namespace CGD.Level
{
    // A highland's ground as HighlandHeights shapes it: a whole level per tile, and the finer
    // detail on top of the smooth surface through them.
    public readonly struct HighlandLand
    {
        public HighlandLand(int[] levels, GroundRelief relief)
        {
            Levels = levels;
            Relief = relief;
        }

        // Row-major over the room's bounds (HighlandHeights.IndexOf); tiles outside the room are 0.
        public int[]        Levels { get; }
        public GroundRelief Relief { get; }
    }
}
