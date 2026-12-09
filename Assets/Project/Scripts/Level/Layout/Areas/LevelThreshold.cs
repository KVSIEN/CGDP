using CGD.Map;

namespace CGD.Level
{
    // A tile of the open threshold between two of an area's rooms (AreaThresholds): no door, sign
    // or lintel, its walls and ceiling as high as the taller room, open to the sky where both are.
    public readonly struct LevelThreshold
    {
        public LevelThreshold(MapConnection connection, float height, bool openToSky)
        {
            Connection = connection;
            Height     = height;
            OpenToSky  = openToSky;
        }

        public MapConnection Connection { get; }
        // Metres its walls and ceiling stand over its deck's floor.
        public float         Height     { get; }
        public bool          OpenToSky  { get; }
    }
}
