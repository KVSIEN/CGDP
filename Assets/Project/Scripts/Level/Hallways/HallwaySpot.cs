using UnityEngine;
using CGD.Map;

namespace CGD.Level
{
    // One piece planned on the way between rooms or up off the floor (HallwayPlanner): the
    // connection whose way it is on, or the room it stands in (a gallery's deck), the deck and tile
    // it stands on (a corridor's, the nook under a switchback stairwell's upper flight, a gallery's),
    // how far over that tile's floor (Lift: a gallery's deck), the wall it backs onto (a step from
    // its tile toward that wall), and what it is.
    public readonly struct HallwaySpot
    {
        public HallwaySpot(MapConnection connection, int deck, Vector2Int tile, Vector2Int wall, HallwayPieceKind kind,
                           LevelRoom room = null, float lift = 0f)
        {
            Room       = room;
            Lift       = lift;
            Connection = connection;
            Deck       = deck;
            Tile       = tile;
            Wall       = wall;
            Kind       = kind;
        }

        public MapConnection    Connection { get; }
        public LevelRoom        Room       { get; }
        public float            Lift       { get; }
        public int              Deck       { get; }
        public Vector2Int       Tile       { get; }
        public Vector2Int       Wall       { get; }
        public HallwayPieceKind Kind       { get; }
    }
}
