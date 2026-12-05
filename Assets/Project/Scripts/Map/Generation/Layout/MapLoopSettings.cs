using System;
using CGD.Core;
using UnityEngine;

namespace CGD.Map
{
    // Extra links that turn the map from a tree into a web. Only Multiple Boss Entrances ever
    // touches the Boss, none the Exit (the Boss always has one way out), and none brings the
    // Boss closer to Start than Min Boss Depth.
    [Serializable]
    public class MapLoopSettings
    {
        [Tooltip("Links between neighbouring rooms that aren't connected yet")]
        [SerializeField] private IntRange _loopCount = new(1, 2);
        [Tooltip("Shortcut links that jump from a shallow room to a deeper one nearby")]
        [SerializeField] private IntRange _shortcutCount = new(0, 1);
        [Tooltip("Furthest apart a shortcut's two rooms may be, in grid steps")]
        [SerializeField, Min(1)] private int _shortcutReach = 2;
        [Tooltip("Fewest rooms a shortcut must skip")]
        [SerializeField, Min(1)] private int _shortcutMinSkip = 1;
        [Tooltip("Chance a shortcut is one-way: barred until opened from its deep end, so it's a way back rather than a way ahead")]
        [SerializeField, Range(0f, 1f)] private float _oneWayShortcutChance = 0.5f;
        [Tooltip("Off: the Boss room has a single entrance. On: rooms beside it may also open into it (Boss Entrance Chance each), never past Min Boss Depth and only rooms with a way of their own, so nothing lies beyond the Boss. Either way the Boss has one exit, to the Exit")]
        [SerializeField] private bool _multipleBossEntrances;
        [Tooltip("With Multiple Boss Entrances on: chance each room beside the Boss room also opens into it")]
        [SerializeField, Range(0f, 1f)] private float _bossEntranceChance = 0.5f;

        public IntRange LoopCount       => _loopCount;
        public IntRange ShortcutCount   => _shortcutCount;
        public int      ShortcutReach   => _shortcutReach;
        public int      ShortcutMinSkip => _shortcutMinSkip;
        public float    OneWayShortcutChance => _oneWayShortcutChance;
        public bool     MultipleBossEntrances => _multipleBossEntrances;
        public float    BossEntranceChance   => _bossEntranceChance;
    }
}
