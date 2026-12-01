using System.Collections.Generic;
using UnityEngine;
using CGD.Core;
using CGD.Map;

namespace CGD.Level
{
    // The links between decks that climb through their lower room instead of a stairwell: the room
    // rises into the deck above as one tall hall, a stair runs up its wall to a gallery, and the
    // upper room's corridor arrives at a doorway there (DeckLinkBuilder.TryBuildThroughHall). They
    // are chosen as soon as the rooms are placed, so RoomCompactor can lay each upper room beside its
    // hall rather than over it, and keep every room of the deck above off the hall.
    //
    // A link is chosen when its placement asks for it (StairwellPlacement.ThroughLowerRoom) or,
    // left to the settings (Any), its ThroughHallChance falls; and only when its lower room may rise
    // (LevelBuildSettings.SpansDecks; no curved walls, whose smoothing would bend the gallery's wall,
    // and no landmark) and has a straight wall with room for the stair (ThroughRoomEntrance), clear
    // of the corners its outline cuts at 45°. A hall takes one such link, the first in the graph.
    internal sealed class ThroughHalls
    {
        private readonly HashSet<MapConnection> _links = new();
        private readonly List<LevelRoom> _halls = new();

        private ThroughHalls() { }

        // None: every link between decks takes a stair core or a stairwell.
        public static ThroughHalls None { get; } = new();

        // `seed`: the layout's stairwell seed, each link drawing from its own by its two rooms.
        public static ThroughHalls Plan(MapGraph graph, LevelLayout layout, LevelBuildSettings settings, Seed seed)
        {
            var plan = new ThroughHalls();
            int levels = Levels(layout);
            foreach (MapConnection connection in graph.Connections)
            {
                if (connection.Direct || !Wanted(connection, settings, seed)) continue;
                if (!layout.Rooms.TryGetValue(connection.A, out LevelRoom a) || !layout.Rooms.TryGetValue(connection.B, out LevelRoom b)) continue;
                if (Mathf.Abs(a.Deck - b.Deck) != 1) continue;

                LevelRoom hall = a.Deck < b.Deck ? a : b;
                // One way up through a hall: a second gallery could take the first one's wall.
                if (plan._halls.Contains(hall)) continue;
                if (!CanRise(hall, settings) || !HasWallForTheStair(hall, levels))
                {
                    if (connection.Stairwell == StairwellPlacement.ThroughLowerRoom)
                        layout.Warnings.Add($"{CorridorPlan.Describe(hall)} has no wall for stairs up through it: other stairs instead.");
                    continue;
                }
                plan._links.Add(connection);
                if (!plan._halls.Contains(hall)) plan._halls.Add(hall);
            }
            return plan;
        }

        public bool Has(MapConnection connection) => _links.Contains(connection);

        // The rooms that rise into the deck above, each once.
        public IReadOnlyList<LevelRoom> Halls => _halls;

        // Steps a hall's stair climbs: a deck.
        public static int Levels(LevelLayout layout) => Mathf.RoundToInt(layout.DeckHeight / RoomElevation.StepHeight);

        // A gallery's run (ThroughRoomEntrance.RunFor) that keeps off the tiles the hall's outline
        // cuts (CutTiles), its stair's foot included.
        public static bool KeepsOff(List<Vector2Int> run, HashSet<Vector2Int> cut)
        {
            if (cut.Count == 0) return true;
            Vector2Int foot = run[0] - (run[1] - run[0]);
            if (cut.Contains(foot)) return false;
            foreach (Vector2Int tile in run)
                if (cut.Contains(tile)) return false;
            return true;
        }

        // The floor the room's 45° corners cut into, whatever doorways it gets (one near a corner only
        // keeps the cut away, so this is the most it can be).
        public static HashSet<Vector2Int> CutTiles(LevelRoom room) =>
            room.Chamfer > 0 ? RoomOutline.Plan(room.Footprint, (_, _) => false, room.Chamfer).CutTiles : new HashSet<Vector2Int>();

        private static bool Wanted(MapConnection connection, LevelBuildSettings settings, Seed seed) => connection.Stairwell switch
        {
            StairwellPlacement.ThroughLowerRoom => true,
            StairwellPlacement.Any              => seed.Derive("through hall").Derive(connection.A).Derive(connection.B).Stream().Chance(settings.ThroughHallChance),
            _                                   => false,
        };

        private static bool CanRise(LevelRoom room, LevelBuildSettings settings) =>
            settings.SpansDecks(room.Function) && !room.Footprint.CurvedWalls && room.Landmark == null;

        private static bool HasWallForTheStair(LevelRoom hall, int levels)
        {
            HashSet<Vector2Int> cut = CutTiles(hall);
            foreach (DoorSocket socket in hall.Footprint.Sockets)
            {
                if (socket.Slanted) continue;
                List<Vector2Int> run = ThroughRoomEntrance.RunFor(hall.Footprint, socket.Inside, socket.Outward, levels, hall.Center);
                if (run != null && KeepsOff(run, cut)) return true;
            }
            return false;
        }
    }
}
