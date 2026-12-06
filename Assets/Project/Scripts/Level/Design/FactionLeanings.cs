using System;
using UnityEngine;

namespace CGD.Level
{
    // How strongly a faction leans into each part of its territory's character, Low / Medium /
    // High, like its fight-room priorities (RoomTraitPriorities). A level is how often the concept
    // shows, by the 60-30-10 rule (ConceptShare): within a group of concepts each faction has one
    // High, one Medium and one Low, so all get the same total (ROOM_GENERATION.md › Realities).
    // FactionStyle turns a level into numbers at the room's design strength, so a frontier room
    // leans less than a core one.
    [Serializable]
    public class FactionLeanings
    {
        [Tooltip("Raised floor to hold and shoot down from: the share of the elevation budget's picks that raise the floor rather than sink it. High 60% (perches, platforms), Medium 30%, Low 10% (pits, craters, hollows) (ElevationLean)")]
        [SerializeField] private TraitPriority _highGround = TraitPriority.Medium;
        [Tooltip("How hard its rooms' ways in are held: the chance each doorway gets the design's Entrance Barrier just inside it, its gap on the way in. High 60%, Medium 30%, Low 10%")]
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
