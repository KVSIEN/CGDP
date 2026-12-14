using System.Collections.Generic;
using UnityEngine;
using CGD.Map;

namespace CGD.Level
{
    // Where a corridor meets a room: the room's edge tile and the corridor tile just outside it;
    // or, for two rooms that share a wall (OpensIntoRoom), the other room's tile across the wall.
    public class LevelDoorway
    {
        public LevelDoorway(LevelRoom room, MapConnection connection, Vector2Int roomTile, Vector2Int outsideTile, bool hasGate,
                            DoorwayDirection direction = DoorwayDirection.Level, Vector2Int slant = default, bool threshold = false,
                            bool opensIntoRoom = false)
        {
            IsThreshold   = threshold;
            Slant         = slant;
            Room          = room;
            Connection    = connection;
            RoomTile      = roomTile;
            OutsideTile   = outsideTile;
            HasGate       = hasGate;
            Direction     = direction;
            OpensIntoRoom = opensIntoRoom;
        }

        public LevelRoom     Room        { get; }
        public MapConnection Connection  { get; }
        public Vector2Int    RoomTile    { get; }
        public Vector2Int    OutsideTile { get; }
        // Each connection gets one door or gate, on the end nearer the Start room, so a
        // locked branch is locked from the side the player arrives from.
        public bool          HasGate     { get; }
        // One tile of the open threshold between two of an area's rooms (AreaThresholds): no door,
        // gate, sign, frame or lintel, the opening as high as the rooms.
        public bool          IsThreshold { get; }
        // Whether it leads back toward Start, onward, or neither (RoomFlowPlanner reads it).
        public DoorwayDirection Direction { get; }

        public Vector2Int Outward => OutsideTile - RoomTile;

        // An opening in the wall two directly joined rooms share (DirectLink.SharesWall): no corridor
        // beyond, OutsideTile is the other room's doorway tile, and the other room's doorway is the
        // same opening seen from its side.
        public bool OpensIntoRoom { get; }

        // The room's floor level it opens onto (RoomElevation): 0, the room's own floor, unless
        // the room raised the floor in front of it (a landing or gallery the way in arrives on),
        // when the corridor beyond climbs to meet it (CorridorSteps). Known once the room's
        // structure is planned (LevelLayoutBuilder).
        public int Level { get; private set; }

        internal void SetLevel(int level) => Level = level;

        // The deck the corridor beyond runs on: the room's own, unless the room is a tall hall a
        // link between decks runs through (LevelLayoutBuilder): its doorway onto the deck above then
        // stands Level (a deck's height) up its wall, onto EntranceGallery (straight or turning,
        // ThroughRoomEntrance), and that deck's corridor meets it on its own floor.
        public int CorridorDeck => _corridorDeck ?? Room.Deck;
        public bool OpensOnDeckAbove => CorridorDeck != Room.Deck;
        public Gallery EntranceGallery { get; private set; }

        // The level of the corridor's floor where it meets this doorway, over its own deck's.
        public int CorridorLevel => OpensOnDeckAbove ? 0 : Level;

        private int? _corridorDeck;

        internal void OpenOnDeckAbove(int corridorDeck, int level, Gallery entrance)
        {
            _corridorDeck = corridorDeck;
            Level = level;
            EntranceGallery = entrance;
        }

        // Set into a 45° wall (DoorSocket.Slant): the wall's way out, a diagonal step; zero on a
        // straight wall. A slanted doorway stands across the wall's diagonal, centred on the same
        // point as a straight one would, √2 tiles wide.
        public Vector2Int Slant   { get; }
        public bool       Slanted => Slant != Vector2Int.zero;

        // Where everything built at a doorway stands (door, gate, shutter, sign, lintel, frame,
        // culling portal): the middle of the opening on the floor plan (tile units), the way out of
        // the room it faces, and how wide it is in tiles.
        public Vector2 Middle => RoomTile + Vector2.one * 0.5f + (Vector2)Outward * 0.5f;
        public Vector2 Facing => Slanted ? ((Vector2)Slant).normalized : Outward;
        public float   Width  => Slanted ? Mathf.Sqrt(2f) : 1f;

        // The opening's two ends, tile units.
        public (Vector2, Vector2) Ends
        {
            get
            {
                var across = new Vector2(-Facing.y, Facing.x) * (Width * 0.5f);
                return (Middle - across, Middle + across);
            }
        }
    }
}
