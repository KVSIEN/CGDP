namespace CGD.Level
{
    // The ship's place a room stands for (a bar, a police station), handed to a world's structure
    // rule to build as one of its own sites (IPlaceHost): a building on a street, later a level of
    // a city or a chamber in a cave.
    public readonly struct HostedPlace
    {
        public HostedPlace(RoomFunction function, RoomLayout layout)
        {
            Function = function;
            Layout   = layout;
        }

        public RoomFunction Function { get; }
        // Which of the place's arrangements furnishes it (null = the place's own props).
        public RoomLayout   Layout   { get; }
    }
}
