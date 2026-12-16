namespace CGD.Map
{
    // One room of a non-structural type, for the type rules.
    internal readonly struct RoomInstance
    {
        public RoomInstance(MapNodeType type, bool onMainPath, float progress, bool deadEnd)
        {
            Type = type; OnMainPath = onMainPath; Progress = progress; DeadEnd = deadEnd;
        }

        public MapNodeType Type { get; }
        public bool  OnMainPath { get; }
        public float Progress   { get; }
        public bool  DeadEnd    { get; }
    }
}
