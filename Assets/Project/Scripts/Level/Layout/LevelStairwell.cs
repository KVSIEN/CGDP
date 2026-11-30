using System.Collections.Generic;
using UnityEngine;
using CGD.Map;

namespace CGD.Level
{
    // A shaft joining a room on one deck to a room on the deck above (a connection whose rooms are
    // on neighbouring decks, MapGraph.ChangesDeck). It takes the same tiles on both decks, out of
    // every room: the lower deck's corridor runs to LowerEntry, beside the shaft, and the upper
    // deck's from UpperEntry, so the stairs inside climb from one to the other. Its Shape:
    //   - straight: one flight the shaft's length, LowerEntry past its low end, UpperEntry past
    //     its high end;
    //   - switchback: two lanes side by side, the first climbing from the near end to a landing
    //     across the far end, the second climbing back from it, both entries past the near end
    //     (the lower in front of the first lane, the upper in front of the second);
    //   - open well: a switchback with a one-tile well between its lanes, open from the lower
    //     deck's floor, the landing running across it.
    // A shaft stands on its own beside its rooms, or, as a stair core, is cut out of two rooms
    // stacked one over the other (StairCorePlaces), each entry then a lobby opening into its room.
    // A shaft beside its rooms may serve more connections between the same two decks (Share): their
    // corridors join its own on each deck (DeckLinkBuilder), so one stair tower serves several rooms.
    // The geometry is StairwellGeometryBuilder's; where each flight climbs is this class's.
    public sealed class LevelStairwell
    {
        public LevelStairwell(MapConnection connection, int lowerDeck, RectInt shaft, Vector2Int lowerEntry, Vector2Int upperEntry,
                              StairwellShape shape = StairwellShape.Straight, bool insideRooms = false)
        {
            Connection = connection;
            _connections = new List<MapConnection> { connection };
            LowerDeck  = lowerDeck;
            Shaft      = shaft;
            LowerEntry = lowerEntry;
            UpperEntry = upperEntry;
            Shape      = shape;
            InsideRooms = insideRooms;
            Inward     = shape != StairwellShape.Straight ? InwardFrom(shaft, lowerEntry) : StraightUp(lowerEntry, upperEntry);
        }

        // The connection it was built for: its corridors reach the entries.
        public MapConnection  Connection { get; }
        // Every connection it serves: its own first, then those that share it.
        public IReadOnlyList<MapConnection> Connections => _connections;
        public bool Serves(MapConnection connection) => _connections.Contains(connection);

        private readonly List<MapConnection> _connections;

        // Another connection between the same two decks takes these stairs too, its corridors on
        // each deck joining the ones already there.
        internal void Share(MapConnection connection)
        {
            if (!_connections.Contains(connection)) _connections.Add(connection);
        }

        public int            LowerDeck  { get; }
        public int            UpperDeck  => LowerDeck + 1;
        // Whether the shaft stands on `deck`: either of its ends.
        public bool Joins(int deck) => deck == LowerDeck || deck == UpperDeck;
        // The shaft's tiles, the same on both decks.
        public RectInt        Shaft      { get; }
        // The tile outside the shaft its lower and upper corridors reach it from.
        public Vector2Int     LowerEntry { get; }
        public Vector2Int     UpperEntry { get; }
        public StairwellShape Shape      { get; }
        // A stair core cut out of its two rooms rather than a shaft beside them.
        public bool           InsideRooms { get; }
        // Whether its stairs turn back round a landing (a switchback or an open well).
        public bool           Switchback => Shape != StairwellShape.Straight;
        public bool           OpenWell   => Shape == StairwellShape.OpenWell;
        // The way into the shaft from the lower entry: a straight flight's climb, or a turning
        // one's first lane (its second climbs back the other way).
        public Vector2Int     Inward     { get; }

        // Tiles of stairs from the lower deck to the upper: each climbs the deck height over this many.
        public int ClimbTiles => Switchback ? LaneLength * 2 : Length;

        // Tiles of a turning stairwell's lane, from the near end to the landing.
        public int LaneLength => Length - 1;

        // A turning stairwell's landing: the row across the shaft's far end; empty for a straight shaft.
        public RectInt Landing
        {
            get
            {
                if (!Switchback) return new RectInt(Shaft.position, Vector2Int.zero);
                return Inward.x != 0
                    ? new RectInt(Inward.x > 0 ? Shaft.xMax - 1 : Shaft.xMin, Shaft.yMin, 1, Shaft.height)
                    : new RectInt(Shaft.xMin, Inward.y > 0 ? Shaft.yMax - 1 : Shaft.yMin, Shaft.width, 1);
            }
        }

        // The flight on a shaft tile: the way it climbs and how many tiles of climb are below it
        // (its foot stands at step / ClimbTiles of the deck height). False on a landing and in a well.
        public bool TryGetFlight(Vector2Int tile, out Vector2Int up, out int step)
        {
            int depth = DepthOf(tile);
            if (!Switchback)
            {
                up = Inward;
                step = depth;
                return true;
            }
            up = Vector2Int.zero;
            step = LaneLength;
            if (depth >= LaneLength || InWell(tile)) return false;

            bool firstLane = InFirstLane(tile);
            up = firstLane ? Inward : -Inward;
            step = firstLane ? depth : LaneLength * 2 - 1 - depth;
            return true;
        }

        // A turning stairwell's first lane: the side of the shaft across from its lower entry.
        public bool InFirstLane(Vector2Int tile) => Switchback && LaneOf(tile) == 0;

        // An open well's column, landing row included.
        public bool InWell(Vector2Int tile) => OpenWell && LaneOf(tile) < 0;

        // How many tiles in from the end Inward starts at.
        public int DepthOf(Vector2Int tile)
        {
            if (Inward.x > 0) return tile.x - Shaft.xMin;
            if (Inward.x < 0) return Shaft.xMax - 1 - tile.x;
            if (Inward.y > 0) return tile.y - Shaft.yMin;
            return Shaft.yMax - 1 - tile.y;
        }

        // A turning stairwell's lanes are this many tiles across, either side of its well.
        public int LaneWidth => OpenWell ? (Across - 1) / 2 : Across / 2;

        // The direction across the shaft from its first lane toward its second.
        public Vector2Int TowardSecondLane
        {
            get
            {
                Vector2Int across = Inward.x != 0 ? Vector2Int.up : Vector2Int.right;
                return Lateral(LowerEntry) < LaneWidth ? across : -across;
            }
        }

        // 0: the first lane, 1: the second, -1: an open well's column.
        private int LaneOf(Vector2Int tile)
        {
            int lateral = Lateral(tile), width = LaneWidth;
            int side = lateral < width ? 0 : OpenWell && lateral == width ? -1 : 1;
            if (side < 0) return -1;
            bool entryLow = Lateral(LowerEntry) < width;
            return (side == 0) == entryLow ? 0 : 1;
        }

        // Tiles from the shaft's side to a tile, across it.
        private int Lateral(Vector2Int tile) => Inward.x != 0 ? tile.y - Shaft.yMin : tile.x - Shaft.xMin;

        // Tiles of the shaft along Inward, and across it.
        private int Length => Inward.x != 0 ? Shaft.width : Shaft.height;
        private int Across => Inward.x != 0 ? Shaft.height : Shaft.width;

        private static Vector2Int StraightUp(Vector2Int lower, Vector2Int upper)
        {
            Vector2Int d = upper - lower;
            return Mathf.Abs(d.x) >= Mathf.Abs(d.y) ? new Vector2Int(d.x >= 0 ? 1 : -1, 0) : new Vector2Int(0, d.y >= 0 ? 1 : -1);
        }

        private static Vector2Int InwardFrom(RectInt shaft, Vector2Int entry)
        {
            if (entry.x < shaft.xMin) return Vector2Int.right;
            if (entry.x >= shaft.xMax) return Vector2Int.left;
            return entry.y < shaft.yMin ? Vector2Int.up : Vector2Int.down;
        }
    }
}
