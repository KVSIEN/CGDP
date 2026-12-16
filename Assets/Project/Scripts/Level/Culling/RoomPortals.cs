using System;
using System.Collections.Generic;
using UnityEngine;
using CGD.Map;

namespace CGD.Level
{
    // A generated level as rooms and the doorways between them, for working out which rooms
    // the camera could see into (cells and portals). From the camera's room, a room is in view
    // when a doorway (or a window between rooms) leading to it is in view, and so on through
    // that room's doorways, a few rooms deep. Each doorway narrows what is open behind it
    // (IPortalSight), so a room is counted only when a doorway chain is open to it, not merely
    // because its doorway is somewhere in the view. Conservative: it can count a room that is in
    // fact hidden, but never misses one seen through a chain of open doorways.
    public sealed class RoomPortals
    {
        // A doorway box this thick across the opening, so a camera right at it still finds it.
        private const float PortalDepth = 0.5f;

        private readonly struct Portal
        {
            public Portal(int to, Bounds box)
            {
                To  = to;
                Box = box;
            }

            public int    To  { get; }
            public Bounds Box { get; }
        }

        private readonly LevelLayout _layout;
        private readonly Dictionary<int, List<Portal>> _portals = new();
        // Per deck and tile: the connections whose corridor (or stairwell) runs there: one for a corridor,
        // every one a stairwell serves for its shaft.
        private readonly Dictionary<(int, Vector2Int), IReadOnlyList<MapConnection>> _corridorTiles = new();
        private readonly Queue<(int Room, int Depth, ScreenRect Open)> _open = new();
        // The part of the view known to be open at each room reached so far.
        private readonly Dictionary<int, ScreenRect> _openAt = new();

        // `toWorld` turns a box in the level's own space into world space (null = the same).
        public RoomPortals(LevelLayout layout, Func<Bounds, Bounds> toWorld = null)
        {
            _layout = layout;
            foreach (LevelDoorway doorway in layout.Doorways)
            {
                int from = doorway.Room.Node.Id;
                int to = doorway.Connection.A == from ? doorway.Connection.B : doorway.Connection.A;
                Bounds box = Box(doorway);
                if (!_portals.TryGetValue(from, out List<Portal> portals)) _portals[from] = portals = new List<Portal>();
                portals.Add(new Portal(to, toWorld != null ? toWorld(box) : box));
                var own = new[] { doorway.Connection };
                foreach (LevelCorridor corridor in layout.CorridorsOf(doorway.Connection))
                    foreach (Vector2Int tile in corridor.Tiles) _corridorTiles[(corridor.Deck, tile)] = own;
            }
            // A stairwell's shaft leads to every room it serves, from either deck.
            foreach (LevelStairwell stairwell in layout.Stairwells)
                foreach (Vector2Int tile in stairwell.Shaft.allPositionsWithin)
                {
                    _corridorTiles[(stairwell.LowerDeck, tile)] = stairwell.Connections;
                    _corridorTiles[(stairwell.UpperDeck, tile)] = stairwell.Connections;
                }
            // A shared stairwell joins every room it serves: a doorway onto it looks into all of them.
            var served = new HashSet<int>();
            foreach (LevelStairwell stairwell in layout.Stairwells)
            {
                if (stairwell.Connections.Count < 2) continue;
                served.Clear();
                foreach (MapConnection connection in stairwell.Connections)
                {
                    served.Add(connection.A);
                    served.Add(connection.B);
                }
                foreach (LevelDoorway doorway in layout.Doorways)
                {
                    if (!stairwell.Serves(doorway.Connection)) continue;
                    // Its own connection's other room already has its portal (above).
                    int from = doorway.Room.Node.Id, own = doorway.Connection.Other(from);
                    Bounds box = Box(doorway);
                    if (toWorld != null) box = toWorld(box);
                    foreach (int to in served)
                        if (to != from && to != own) AddPortal(from, to, box);
                }
            }
            // A window between rooms is a portal both ways, as tall as its slot.
            foreach (RoomWindow window in layout.Windows)
            {
                Bounds box = Box(window);
                if (toWorld != null) box = toWorld(box);
                AddPortal(window.A.Node.Id, window.B.Node.Id, box);
                AddPortal(window.B.Node.Id, window.A.Node.Id, box);
            }
        }

        private void AddPortal(int from, int to, Bounds box)
        {
            if (!_portals.TryGetValue(from, out List<Portal> portals)) _portals[from] = portals = new List<Portal>();
            portals.Add(new Portal(to, box));
        }

        // The rooms the camera could see into from `local` (the camera's position in the level's
        // own space), given what it can see through each doorway; false when it is in no room or
        // corridor, so the caller should show everything. `fallback` is a room to start from
        // instead (the player's) when the camera is in neither.
        public bool TryVisible(Vector3 local, IPortalSight sight, int maxDepth, HashSet<int> visible, int fallback = -1)
        {
            visible.Clear();
            _open.Clear();
            _openAt.Clear();
            LevelRoom room = _layout.RoomAtLocal(local);
            var tile = new Vector2Int(Mathf.FloorToInt(local.x / _layout.TileSize), Mathf.FloorToInt(local.z / _layout.TileSize));
            if (room != null) Start(room.Node.Id);
            else if (_corridorTiles.TryGetValue((_layout.DeckAtLocal(local), tile), out IReadOnlyList<MapConnection> corridors))
            {
                for (int i = 0; i < corridors.Count; i++)
                {
                    Start(corridors[i].A);
                    Start(corridors[i].B);
                }
            }
            else if (fallback >= 0) Start(fallback);
            else return false;

            while (_open.Count > 0)
            {
                (int current, int depth, ScreenRect open) = _open.Dequeue();
                if (depth >= maxDepth || !_portals.TryGetValue(current, out List<Portal> portals)) continue;
                foreach (Portal portal in portals)
                {
                    if (!sight.TryNarrow(portal.Box, open, out ScreenRect through)) continue;

                    // A room reached again by a wider way is walked again with the wider view.
                    if (_openAt.TryGetValue(portal.To, out ScreenRect known))
                    {
                        if (known.Contains(through)) continue;
                        through = known.Union(through);
                    }
                    visible.Add(portal.To);
                    _openAt[portal.To] = through;
                    _open.Enqueue((portal.To, depth + 1, through));
                }
            }
            return true;

            void Start(int id)
            {
                if (!visible.Add(id)) return;
                _openAt[id] = ScreenRect.Full;
                _open.Enqueue((id, 0, ScreenRect.Full));
            }
        }

        // A window's slot, from sill to head, through its whole tile.
        private Bounds Box(RoomWindow window)
        {
            float tile = _layout.TileSize;
            float floor = _layout.WindowFloor(window);
            Vector3 middle = _layout.TileToLocal(window.Slot) + Vector3.up * (floor + (WallGaps.WindowSill + WallGaps.WindowHead) * 0.5f);
            return new Bounds(middle, new Vector3(tile, WallGaps.WindowHead - WallGaps.WindowSill, tile));
        }

        // The opening between a doorway's room tile and the tile outside it, floor to the
        // room's wall height.
        private Bounds Box(LevelDoorway doorway)
        {
            float tile = _layout.TileSize;
            float height = Mathf.Max(doorway.Room.WallHeight, 1f);
            Vector3 middle = _layout.DoorwayMiddle(doorway);
            // The opening as a thin slab across the doorway, turned with it (45° in a slanted wall),
            // and the box round that.
            Vector2 facing = doorway.Facing, across = new(-facing.y, facing.x);
            Vector2 extent = new Vector2(Mathf.Abs(across.x), Mathf.Abs(across.y)) * (tile * doorway.Width)
                           + new Vector2(Mathf.Abs(facing.x), Mathf.Abs(facing.y)) * PortalDepth;
            return new Bounds(middle + Vector3.up * (height * 0.5f), new Vector3(extent.x, height, extent.y));
        }
    }
}
