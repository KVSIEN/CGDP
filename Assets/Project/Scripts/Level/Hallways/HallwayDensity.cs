using System;
using UnityEngine;

namespace CGD.Level
{
    // How much a level's hallways hold (HallwayPlanner): how often a searchable piece stands
    // against a corridor's wall, how often a stairwell's corridor ends at a cache, and how often a
    // long corridor has a supply case.
    [Serializable]
    public class HallwayDensity
    {
        [Tooltip("Corridors shorter than this, in tiles, hold nothing: the short passages between rooms that couldn't quite touch")]
        [SerializeField, Min(1)] private int _minCorridorTiles = 4;
        [Tooltip("One searchable piece per this many tiles of straight corridor wall, on average")]
        [SerializeField, Min(1f)] private float _tilesPerPiece = 8f;
        [Tooltip("Fewest tiles between two pieces along a corridor")]
        [SerializeField, Min(1)] private int _spacing = 3;
        [Tooltip("The chance each corridor to a stairwell has a cache against its wall by the shaft")]
        [SerializeField, Range(0f, 1f)] private float _stairwellCacheChance = 0.75f;
        [Tooltip("The chance each gallery has a cache at its far end, backed against the wall")]
        [SerializeField, Range(0f, 1f)] private float _lookoutChance = 0.75f;
        [Tooltip("Corridors at least this long, in tiles, may have a supply case")]
        [SerializeField, Min(1)] private int _emergencyMinTiles = 10;
        [Tooltip("The chance a long enough corridor has a supply case")]
        [SerializeField, Range(0f, 1f)] private float _emergencyChance = 0.5f;

        public HallwayDensity() { }

        public HallwayDensity(int minCorridorTiles, float tilesPerPiece, int spacing, float stairwellCacheChance,
                              int emergencyMinTiles, float emergencyChance, float lookoutChance = 0.75f)
        {
            _minCorridorTiles     = Mathf.Max(1, minCorridorTiles);
            _tilesPerPiece        = Mathf.Max(1f, tilesPerPiece);
            _spacing              = Mathf.Max(1, spacing);
            _stairwellCacheChance = Mathf.Clamp01(stairwellCacheChance);
            _emergencyMinTiles    = Mathf.Max(1, emergencyMinTiles);
            _emergencyChance      = Mathf.Clamp01(emergencyChance);
            _lookoutChance        = Mathf.Clamp01(lookoutChance);
        }

        public int   MinCorridorTiles     => _minCorridorTiles;
        public float TilesPerPiece        => _tilesPerPiece;
        public int   Spacing              => _spacing;
        public float StairwellCacheChance => _stairwellCacheChance;
        public int   EmergencyMinTiles    => _emergencyMinTiles;
        public float EmergencyChance      => _emergencyChance;
        public float LookoutChance        => _lookoutChance;
    }
}
