using System.Collections.Generic;
using UnityEngine;
using CGD.Map;

namespace CGD.Level
{
    // Reusing a stairwell already built between the same two decks.
    internal sealed partial class DeckLinkBuilder
    {
        // The cheapest way, no longer than `most` corridor tiles, to take a stairwell already built
        // between the same two decks: a corridor from each room to the corridors already on its deck
        // (never along them, and never touching the shaft), meeting them on one tile, which the two
        // then share. Only between rooms one stretch of open map holds (GateRegions), and never for a
        // gate, a secret or a one-way link: a shared stairwell joins every room it serves, and must not
        // be a way round anything.
        private bool TryShare(MapConnection connection, LevelRoom lower, LevelRoom upper, int most, out JoinRoute best)
        {
            best = default;
            if (!_settings.ShareStairwells || !GateRegions.IsOpen(connection)) return false;

            int bestTiles = most;
            bool found = false;
            foreach (LevelStairwell stairwell in Layout.Stairwells)
            {
                if (!CanShare(stairwell, connection, lower)) continue;
                HashSet<Vector2Int> low = Network(stairwell, lower.Deck), up = Network(stairwell, upper.Deck);
                // Not worth a search when even a straight run to the nearest corridor tiles is too long.
                if (StepsTo(lower.Footprint.Bounds, low) + StepsTo(upper.Footprint.Bounds, up) > bestTiles) continue;
                if (!TryRouteToNetwork(lower, stairwell, low, out CorridorDoor lowDoor, out List<Vector2Int> lowPath)) continue;
                if (!TryRouteToNetwork(upper, stairwell, up, out CorridorDoor upDoor, out List<Vector2Int> upPath)) continue;

                int tiles = lowPath.Count + upPath.Count;
                if (tiles > bestTiles) continue;
                best = new JoinRoute(stairwell, lowDoor, lowPath, upDoor, upPath);
                bestTiles = tiles - 1;
                found = true;
            }
            return found;
        }

        private bool CanShare(LevelStairwell stairwell, MapConnection connection, LevelRoom lower)
        {
            if (stairwell.InsideRooms || stairwell.LowerDeck != lower.Deck) return false;
            foreach (MapConnection served in stairwell.Connections)
                if (!GateRegions.IsOpen(served) || !_regions.Same(served.A, connection.A)) return false;
            return true;
        }

        // The corridor tiles on `deck` of every connection the stairwell serves.
        private HashSet<Vector2Int> Network(LevelStairwell stairwell, int deck)
        {
            var tiles = new HashSet<Vector2Int>();
            foreach (MapConnection served in stairwell.Connections)
                foreach (LevelCorridor corridor in Layout.CorridorsOf(served))
                    if (corridor.Deck == deck) tiles.UnionWith(corridor.Tiles);
            return tiles;
        }

        // The shortest corridor from one of the room's doorways onto a tile of `network`: off every
        // room, corridor and ring, but for the ring next to the tile it meets, and off the shaft.
        private bool TryRouteToNetwork(LevelRoom room, LevelStairwell stairwell, HashSet<Vector2Int> network,
                                       out CorridorDoor door, out List<Vector2Int> path)
        {
            door = default;
            path = null;
            RectInt shaft = stairwell.Shaft;
            HashSet<Vector2Int> blocked = _plan.BlockedOn(room.Deck), reserved = _plan.ReservedOn(room.Deck);
            var goals = new List<Vector2Int>();
            foreach (Vector2Int tile in network)
                if (!blocked.Contains(tile) && !CorridorPlan.Touches(shaft, tile)) goals.Add(tile);
            if (goals.Count == 0) return false;

            int tried = 0;
            foreach (CorridorDoor candidate in _plan.EveryDoor(room, shaft.center, CorridorPlan.MaxDoorsAround))
            {
                if (!candidate.Straight) continue;
                if (++tried > CorridorPlan.GoalDoors) break;
                if (CorridorPlan.Touches(shaft, candidate.Outside)) continue;
                Vector2Int from = candidate.Outside;
                goals.Sort((x, y) => Steps(from, x) != Steps(from, y) ? Steps(from, x).CompareTo(Steps(from, y))
                                   : x.y != y.y ? x.y.CompareTo(y.y) : x.x.CompareTo(y.x));
                for (int i = 0; i < Mathf.Min(JoinGoals, goals.Count); i++)
                {
                    Vector2Int goal = goals[i];
                    if (path != null && Steps(from, goal) + 1 >= path.Count) break;
                    List<Vector2Int> route = _plan.Router.FindPath(from, goal, t =>
                        t == goal || (!blocked.Contains(t) && !network.Contains(t) && !shaft.Contains(t) && !CorridorPlan.Touches(shaft, t)
                                      && (!reserved.Contains(t) || Steps(t, goal) == 1)));
                    if (route == null || (path != null && route.Count >= path.Count)) continue;
                    door = candidate;
                    path = route;
                }
            }
            return path != null;
        }

        private static int Steps(Vector2Int a, Vector2Int b) => Mathf.Abs(a.x - b.x) + Mathf.Abs(a.y - b.y);

        // Steps from a room's bounds to the nearest of `tiles`.
        private static int StepsTo(RectInt bounds, HashSet<Vector2Int> tiles)
        {
            int nearest = int.MaxValue;
            foreach (Vector2Int tile in tiles) nearest = Mathf.Min(nearest, StairwellSites.StepsFrom(bounds, tile));
            return nearest;
        }

        // A connection's corridors to a stairwell, from each room's doorway: to its entries, or onto
        // the corridors of the stairwell it shares (Shared).
        private readonly struct JoinRoute
        {
            public JoinRoute(LevelStairwell shared, CorridorDoor lowDoor, List<Vector2Int> lowPath, CorridorDoor upDoor, List<Vector2Int> upPath)
            {
                Shared  = shared;
                LowDoor = lowDoor;
                LowPath = lowPath;
                UpDoor  = upDoor;
                UpPath  = upPath;
            }

            public LevelStairwell   Shared  { get; }
            public CorridorDoor     LowDoor { get; }
            public List<Vector2Int> LowPath { get; }
            public CorridorDoor     UpDoor  { get; }
            public List<Vector2Int> UpPath  { get; }
            public int Tiles => LowPath.Count + UpPath.Count;
        }

        private readonly struct ShaftRoute
        {
            public ShaftRoute(StairwellPlaces.Place place, JoinRoute corridors)
            {
                Place     = place;
                Corridors = corridors;
            }

            public StairwellPlaces.Place Place     { get; }
            public JoinRoute             Corridors { get; }
            public int Tiles => Corridors.Tiles;
        }
    }
}
