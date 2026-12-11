using System;
using UnityEngine;
using CGD.Core;

namespace CGD.Level
{
    // How areas are made (rework step 10, LevelArea): neighbouring map rooms of one open world run
    // together as one space. Off by default; read by AreaPlanner and AreaThresholds.
    [Serializable]
    public class AreaSettings
    {
        [Tooltip("Make areas where rooms of an open world stand side by side. Needs the rooms' worlds: Build World Forms, or forms pinned")]
        [SerializeField] private bool _enabled;
        [Tooltip("Map rooms an area joins, at least and at most: big enough to feel like a world, small enough that pacing and objectives still read")]
        [SerializeField] private IntRange _rooms = new(2, 4);
        [Tooltip("Tiles wide the open threshold between two of an area's rooms is, at most (their shared wall allowing)")]
        [SerializeField, Min(1)] private int _thresholdTiles = 5;

        public bool     Enabled        => _enabled;
        public IntRange Rooms          => new(Mathf.Max(LevelArea.MinRooms, _rooms.Min), Mathf.Max(LevelArea.MinRooms, _rooms.Min, _rooms.Max), _rooms.Bias);
        public int      ThresholdTiles => Mathf.Max(1, _thresholdTiles);

        // These settings with areas made, the sizes and thresholds kept (LevelBuildSettings.WithWorlds).
        public AreaSettings On()
        {
            var on = (AreaSettings)MemberwiseClone();
            on._enabled = true;
            return on;
        }
    }
}
