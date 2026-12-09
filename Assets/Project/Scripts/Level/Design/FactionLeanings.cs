using System;
using UnityEngine;
using CGD.Core;

namespace CGD.Level
{
    // How strongly a faction leans into each part of its territory's character, Low / Medium /
    // High, like its fight-room priorities (RoomTraitPriorities): its space and approach (high
    // ground, fortified entrances, loops, dead ends) and its atmosphere (light, ground cover). A
    // level is how often the concept shows, by the 60-30-10 rule (ConceptShare): within a group of concepts each faction has one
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
        [Tooltip("Ways round in the middle of the fight: the chance a room gets the design's Loop, a wall to circle by the main lane. High 60%, Medium 30%, Low 10%")]
        [SerializeField] private TraitPriority _loops = TraitPriority.Medium;
        [Tooltip("Pockets off the routes to wait in: the chance of the design's Dead End for every 64 tiles of floor. High 60%, Medium 30%, Low 10%")]
        [SerializeField] private TraitPriority _deadEnds = TraitPriority.Medium;
        [Tooltip("How much of its rooms' floor lies in pools of light from above: High 60% (even ceiling light, few shadows), Medium 30% (dappled patches), Low 10% (a few hard pools in the dark). The design's Lighting says what the light looks like")]
        [SerializeField] private TraitPriority _light = TraitPriority.Medium;
        [Tooltip("How much its own growth covers the ground: the design's Overgrowth (moss, frost). In a Breach room where both factions grow, the one with the higher level grows, on its own side. High, Medium, Low")]
        [SerializeField] private TraitPriority _groundCover = TraitPriority.Medium;

        public FactionLeanings() { }

        public FactionLeanings(TraitPriority highGround, TraitPriority fortification,
                               TraitPriority loops = TraitPriority.Medium, TraitPriority deadEnds = TraitPriority.Medium,
                               TraitPriority light = TraitPriority.Medium, TraitPriority groundCover = TraitPriority.Medium)
        {
            _highGround    = highGround;
            _fortification = fortification;
            _loops         = loops;
            _deadEnds      = deadEnds;
            _light         = light;
            _groundCover   = groundCover;
        }

        public TraitPriority HighGround    => _highGround;
        public TraitPriority Fortification => _fortification;
        public TraitPriority Loops         => _loops;
        public TraitPriority DeadEnds      => _deadEnds;
        public TraitPriority Light         => _light;
        public TraitPriority GroundCover   => _groundCover;
    }
}
