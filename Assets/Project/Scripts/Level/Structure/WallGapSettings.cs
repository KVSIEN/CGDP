using System;
using UnityEngine;
using CGD.Core;

namespace CGD.Level
{
    // How many windows and crawlspaces are cut through a room's full-height inner walls
    // (WallGapPlanner), and how many windows between rooms (RoomWindowPlanner). Zero chances
    // leave every wall solid.
    [Serializable]
    public sealed class WallGapSettings
    {
        [Tooltip("Chance each straight run of full-height inner wall at least Min Window Run edges long gets a window, at the spot where the two sides are farthest apart on foot: what lies ahead is seen before it is reached")]
        [SerializeField, Range(0f, 1f)] private float _windowChance = 0.6f;
        [Tooltip("Edges (tiles) a window spans")]
        [SerializeField] private IntRange _windowWidth = new(1, 2);
        [Tooltip("Shortest run of wall that takes a window; its first and last edges always stay solid")]
        [SerializeField, Min(3)] private int _minWindowRun = 3;
        [Tooltip("Chance a room gets one crawlspace, through the full-height inner wall where crawling saves the longest walk round. The player crawls through crouched; enemies walk round")]
        [SerializeField, Range(0f, 1f)] private float _crawlspaceChance = 0.4f;
        [Tooltip("Steps the walk round a crawlspace's wall has to take at least, so it is a real shortcut")]
        [SerializeField, Min(2)] private int _minCrawlShortcut = 8;
        [Tooltip("Chance of a window between two rooms that stand one solid tile apart (the rooms a direct door joins, and neighbours that close): a glimpse into the next room before going in")]
        [SerializeField, Range(0f, 1f)] private float _roomWindowChance = 0.5f;

        public WallGapSettings() { }

        public WallGapSettings(float windowChance, IntRange windowWidth, int minWindowRun, float crawlspaceChance, int minCrawlShortcut)
        {
            _windowChance     = windowChance;
            _windowWidth      = windowWidth;
            _minWindowRun     = minWindowRun;
            _crawlspaceChance = crawlspaceChance;
            _minCrawlShortcut = minCrawlShortcut;
        }

        public float    WindowChance     => _windowChance;
        public IntRange WindowWidth      => _windowWidth;
        public int      MinWindowRun     => _minWindowRun;
        public float    CrawlspaceChance => _crawlspaceChance;
        public int      MinCrawlShortcut => _minCrawlShortcut;
        public float    RoomWindowChance => _roomWindowChance;
    }
}
