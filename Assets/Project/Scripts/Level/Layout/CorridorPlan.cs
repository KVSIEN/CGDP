using System;
using System.Collections.Generic;
using UnityEngine;
using CGD.Map;

namespace CGD.Level
{
    // What the corridors of one layout are planned against, while LevelLayoutBuilder (on one deck)
    // and DeckLinkBuilder (between decks) lay them one connection at a time: per deck, the tiles
    // rooms keep (each room and a ring round it) and the tiles corridors have claimed (each corridor
    // tile and a ring round it, so two connections never merge into one), the doorways each room
    // has used, the router, and the doorways each connection gets.
    internal sealed class CorridorPlan
    {
        // Every free doorway of a room tried when its corridor may leave from any of them.
        public const int MaxDoorsAround = 12;
        // Doorways tried on a room toward one goal tile (a stairwell's entry, a hall's high doorway).
        public const int GoalDoors = 4;
        // Doorways on one side of a room sit this many tiles apart, so neighbouring
        // corridors still have a wall between them.
        private const int DoorSpacing = 2;

        private readonly DeckTileSets _blocked = new();
        private readonly DeckTileSets _reserved = new();
        private readonly Dictionary<int, HashSet<Vector2Int>> _usedDoors = new();

        public CorridorPlan(MapGraph graph, LevelLayout layout, LevelBuildSettings settings)
        {
            Layout   = layout;
            Analysis = new MapGraphAnalysis(graph);
            foreach (LevelRoom room in layout.Rooms.Values)
            {
                _usedDoors[room.Node.Id] = new HashSet<Vector2Int>();
                HashSet<Vector2Int> blockedHere = _blocked.On(room.Deck);
                // A room taller than the deck over it is kept clear on that deck too (DeckClearance).
                HashSet<Vector2Int> blockedAbove = DeckClearance.ReachesIntoDeckAbove(layout, room, settings) ? _blocked.On(room.Deck + 1) : null;
                foreach (Vector2Int tile in room.Footprint.Tiles)
                    for (int dx = -1; dx <= 1; dx++)
                        for (int dy = -1; dy <= 1; dy++)
                        {
                            blockedHere.Add(tile + new Vector2Int(dx, dy));
                            blockedAbove?.Add(tile + new Vector2Int(dx, dy));
                        }
            }
            // A keep is solid stone on its deck: nothing is routed through it.
            foreach (LevelKeep keep in layout.Keeps) _blocked.On(keep.Lower.Deck).UnionWith(keep.Tiles);
            Router = new CorridorRouter(Expand(Bounds(layout), settings.GapTiles));
        }

        public LevelLayout      Layout   { get; }
        public MapGraphAnalysis Analysis { get; }
        public CorridorRouter   Router   { get; }

        // Rooms and the ring round each, on `deck`.
        public HashSet<Vector2Int> BlockedOn(int deck) => _blocked.On(deck);
        // Corridors, shafts and the ring round each, on `deck`.
        public HashSet<Vector2Int> ReservedOn(int deck) => _reserved.On(deck);

        // Off every room and corridor of `deck`, and their rings.
        public Func<Vector2Int, bool> FreeOn(int deck)
        {
            HashSet<Vector2Int> blocked = BlockedOn(deck), reserved = ReservedOn(deck);
            return t => !blocked.Contains(t) && !reserved.Contains(t);
        }

        public HashSet<Vector2Int> UsedDoors(LevelRoom room) => _usedDoors[room.Node.Id];

        public void UseDoor(LevelRoom room, Vector2Int outside) => _usedDoors[room.Node.Id].Add(outside);

        // Claims `tiles` on `deck`, and the ring round them.
        public void Reserve(IReadOnlyList<Vector2Int> tiles, int deck)
        {
            HashSet<Vector2Int> reserved = ReservedOn(deck);
            foreach (Vector2Int tile in tiles)
            {
                reserved.Add(tile);
                reserved.Add(tile + Vector2Int.up);
                reserved.Add(tile + Vector2Int.down);
                reserved.Add(tile + Vector2Int.left);
                reserved.Add(tile + Vector2Int.right);
            }
        }

        // A connection's doorways: the gate (or door) goes on the end nearer Start, and each end
        // knows whether it leads back toward Start or onward.
        // `threshold`: a tile of an area's open threshold (AreaThresholds), with no gate at either end.
        // `sharedWall`: the rooms stand wall to wall, both doorways the one opening between them
        // (LevelDoorway.OpensIntoRoom).
        public void AddDoorways(MapConnection connection, LevelRoom a, Vector2Int insideA, Vector2Int outsideA,
                                LevelRoom b, Vector2Int insideB, Vector2Int outsideB, Vector2Int slantA = default, Vector2Int slantB = default,
                                bool threshold = false, bool sharedWall = false)
        {
            bool gateAtA = Analysis.Progress(a.Node.Id) <= Analysis.Progress(b.Node.Id);
            int depthA = Analysis.Depth(a.Node.Id), depthB = Analysis.Depth(b.Node.Id);
            Layout.Doorways.Add(new LevelDoorway(a, connection, insideA, outsideA, gateAtA && !threshold, DirectionOf(depthA, depthB), slantA,
                                                 threshold, sharedWall));
            Layout.Doorways.Add(new LevelDoorway(b, connection, insideB, outsideB, !gateAtA && !threshold, DirectionOf(depthB, depthA), slantB,
                                                 threshold, sharedWall));
        }

        public void AddDoorways(MapConnection connection, CorridorDoor a, CorridorDoor b) =>
            AddDoorways(connection, a.Room, a.Inside, a.Outside, b.Room, b.Inside, b.Outside, a.Slant, b.Slant);

        private static DoorwayDirection DirectionOf(int ownDepth, int otherDepth)
        {
            if (ownDepth == MapGraphAnalysis.Unreachable || otherDepth == MapGraphAnalysis.Unreachable) return DoorwayDirection.Level;
            if (otherDepth < ownDepth) return DoorwayDirection.Back;
            return otherDepth > ownDepth ? DoorwayDirection.Onward : DoorwayDirection.Level;
        }

        // The shortest route from one of the room's free doorways (straight ones; a slanted
        // doorway's throat is left to room-to-room corridors) to `goal`.
        public bool TryRouteTo(LevelRoom room, Vector2Int goal, Func<Vector2Int, bool> isPassable, out CorridorDoor door, out List<Vector2Int> path)
        {
            door = default;
            path = null;
            int tried = 0;
            foreach (CorridorDoor candidate in EveryDoor(room, goal, MaxDoorsAround))
            {
                if (!candidate.Straight) continue;
                if (++tried > GoalDoors) break;
                List<Vector2Int> route = Router.FindPath(candidate.Outside, goal, isPassable);
                if (route == null || (path != null && route.Count >= path.Count)) continue;
                door = candidate;
                path = route;
            }
            return path != null;
        }

        public List<CorridorDoor> EveryDoor(LevelRoom room, LevelRoom other, int most) => EveryDoor(room, other.Center, most);

        // The room's free doorways, nearest `toward` first.
        public List<CorridorDoor> EveryDoor(LevelRoom room, Vector2 toward, int most)
        {
            HashSet<Vector2Int> used = UsedDoors(room);
            var doors = new List<CorridorDoor>();
            foreach (DoorSocket socket in room.Footprint.Sockets)
                if (!IsNearUsed(socket.Outside, used))
                    doors.Add(new CorridorDoor(room, socket));
            // Sockets come in a fixed order and the sort is deterministic, so a seed lays out the same.
            doors.Sort((x, y) => Vector2.Distance(x.Outside, toward).CompareTo(Vector2.Distance(y.Outside, toward)));
            if (doors.Count > most) doors.RemoveRange(most, doors.Count - most);
            return doors;
        }

        // One free doorway per side of `room`, the side facing `other` first.
        public List<CorridorDoor> DoorCandidates(LevelRoom room, LevelRoom other)
        {
            Vector2 toOther = other.Center - room.Center;
            Vector2Int primary = Mathf.Abs(toOther.x) >= Mathf.Abs(toOther.y)
                ? new Vector2Int(toOther.x >= 0f ? 1 : -1, 0)
                : new Vector2Int(0, toOther.y >= 0f ? 1 : -1);
            Vector2Int secondary = primary.x != 0
                ? new Vector2Int(0, toOther.y >= 0f ? 1 : -1)
                : new Vector2Int(toOther.x >= 0f ? 1 : -1, 0);

            HashSet<Vector2Int> used = UsedDoors(room);
            var doors = new List<CorridorDoor>(4);
            foreach (Vector2Int side in new[] { primary, secondary, -secondary, -primary })
                if (TryPickSocket(room, side, toOther, used, out CorridorDoor door))
                    doors.Add(door);
            return doors;
        }

        // Of the free sockets facing `side`: the outermost first (the end of a T's arm, not
        // the notch beside it), then the one nearest the middle of that side, leaning toward
        // the other room.
        private static bool TryPickSocket(LevelRoom room, Vector2Int side, Vector2 toOther, HashSet<Vector2Int> used, out CorridorDoor door)
        {
            var across = new Vector2(side.y, side.x);
            float toward = Mathf.Sign(Vector2.Dot(toOther, across));
            float bestScore = float.MinValue;
            door = default;

            foreach (DoorSocket socket in room.Footprint.Sockets)
            {
                if (socket.Outward != side || IsNearUsed(socket.Outside, used)) continue;

                Vector2 offset = socket.Inside + new Vector2(0.5f, 0.5f) - room.Center;
                float sideways = Vector2.Dot(offset, across);
                float score = Vector2.Dot(offset, side) * 100f - Mathf.Abs(sideways)
                            + (Mathf.Sign(sideways) == toward ? 0.1f : 0f);
                if (score <= bestScore) continue;

                bestScore = score;
                door = new CorridorDoor(room, socket);
            }
            return bestScore > float.MinValue;
        }

        private static bool IsNearUsed(Vector2Int tile, HashSet<Vector2Int> used)
        {
            foreach (Vector2Int door in used)
                if (Mathf.Abs(door.x - tile.x) + Mathf.Abs(door.y - tile.y) < DoorSpacing) return true;
            return false;
        }

        // Whether a tile shares an edge with the area.
        public static bool Touches(RectInt area, Vector2Int tile) =>
            area.Contains(tile + Vector2Int.up) || area.Contains(tile + Vector2Int.down) || area.Contains(tile + Vector2Int.left) || area.Contains(tile + Vector2Int.right);

        public static string Describe(LevelRoom room) => $"{room.Node.Type} #{room.Node.Id}";

        private static RectInt Bounds(LevelLayout layout)
        {
            Vector2Int min = new(int.MaxValue, int.MaxValue), max = new(int.MinValue, int.MinValue);
            foreach (LevelRoom room in layout.Rooms.Values)
            {
                min = Vector2Int.Min(min, room.Footprint.Bounds.min);
                max = Vector2Int.Max(max, room.Footprint.Bounds.max);
            }
            return new RectInt(min, max - min);
        }

        private static RectInt Expand(RectInt rect, int by) =>
            new(rect.xMin - by, rect.yMin - by, rect.width + by * 2, rect.height + by * 2);
    }
}
