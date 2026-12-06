using System;
using UnityEngine;

namespace CGD.Level
{
    // How strongly a faction leans into each part of its territory's character, Low / Medium /
    // High, like its fight-room priorities (RoomTraitPriorities). Medium is the ship as it is:
    // a faction left at Medium builds exactly as before. The levels are balanced across the
    // factions: within a group of concepts each faction has one High, one Medium and one Low
    // (ROOM_GENERATION.md › Realities). FactionStyle turns a level into numbers at the room's
    // design strength, so a frontier room leans less than a core one.
    [Serializable]
    public class FactionLeanings
    {
        [Tooltip("Raised floor to hold and shoot down from. High: more of the floor off level, and raised rather than sunk (perches, platforms). Low: sunk rather than raised (pits, craters, hollows). Steers the elevation budget's picks (ElevationLean)")]
        [SerializeField] private TraitPriority _highGround = TraitPriority.Medium;
        [Tooltip("How hard its rooms' ways in are held: a barrier just inside a doorway, its gap on the way in (the design's Entrance Barrier). Low: none. Medium: about half the doorways. High: every doorway")]
        [SerializeField] private TraitPriority _fortification = TraitPriority.Medium;

        public FactionLeanings() { }

        public FactionLeanings(TraitPriority highGround, TraitPriority fortification)
        {
            _highGround    = highGround;
            _fortification = fortification;
        }

        public TraitPriority HighGround    => _highGround;
        public TraitPriority Fortification => _fortification;
    }
}
