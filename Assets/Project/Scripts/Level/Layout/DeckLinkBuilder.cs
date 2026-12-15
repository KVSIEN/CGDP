using System.Collections.Generic;
using UnityEngine;
using CGD.Algorithms;
using CGD.Core;
using CGD.Map;

namespace CGD.Level
{
    // Lays one connection between neighbouring decks (LevelLayoutBuilder hands each over), the
    // first way that fits:
    //   0. up the wall of the keep the upper room stands on in the lower one (CastleKeeps), on an
    //      outside stair;
    //   1. up through its lower room, a tall hall, where the link was chosen to (ThroughHalls);
    //   2. a stair core inside its two rooms, where they stand one over the other (StairCorePlaces);
    //   3. a stairwell beside the rooms: a shaft of its own (StairwellSites), or one already built
    //      between the same decks that it shares, its corridors joining that stairwell's, when that
    //      is no more than a few tiles longer (LevelBuildSettings.SharedStairwellReach). Where its
    //      corridors would come out longer than MostStairwellCorridorTiles, or no stairwell fits,
    //      a stair core is built instead where one fits, whatever its chance drew: corridors are
    //      only as long as the link needs.
    // Corridors are claimed in the CorridorPlan the layout's other corridors are planned against.
    internal sealed class DeckLinkBuilder
    {
        // Shafts whose corridors are routed, the best ranked first (StairwellSites), before the
        // shortest is kept; fewer once no place left could beat it. And places tried at all, routed
        // or not: a place whose corridors can't be routed costs a whole search each.
        private const int MostRoutedShafts = 6;
        private const int MostTriedShafts = 48;
        // Tiles of a stairwell's corridors tried as the meeting point from each doorway, nearest first.
        private const int JoinGoals = 4;
        // Corridor tiles, both decks together, past which a stair core is built instead of the
        // stairwell where the rooms have room for one: a stairwell beside two stacked rooms needs a
        // few tiles, so more means its corridors wind round other rooms to reach it.
        private const int MostStairwellCorridorTiles = 12;

        private readonly LevelBuildSettings _settings;
        private readonly CorridorPlan _plan;
        private readonly Seed _seed;
        private readonly GateRegions _regions;
        private readonly ThroughHalls _halls;

        public DeckLinkBuilder(LevelBuildSettings settings, CorridorPlan plan, MapGraph graph, Seed seed, ThroughHalls halls)
        {
            _settings = settings;
            _plan     = plan;
            _seed     = seed;
            _regions  = new GateRegions(graph);
            _halls    = halls;
        }

        private LevelLayout Layout => _plan.Layout;

        public void Build(MapConnection connection, LevelRoom a, LevelRoom b)
        {
            LevelRoom lower = a.Deck < b.Deck ? a : b, upper = lower == a ? b : a;
            if (upper.Deck - lower.Deck != 1)
            {
                Layout.Warnings.Add($"{Describe(a)} and {Describe(b)} are more than a deck apart: no stairwell joins them.");
                return;
            }
            if (TryClimbKeep(connection, lower, upper)) return;
            if (_halls.Has(connection) && TryBuildThroughHall(connection, lower, upper)) return;
            if (WantsStairCore(connection) && TryBuildStairCore(connection, lower, upper)) return;
            BuildStairwell(connection, lower, upper);
        }

        // --- Stairwells beside the rooms --------------------------------------------------

        // A shaft free on both decks whose stairs climb a deck (LevelStairwell: a switchback where the
        // settings ask and one fits, else a straight flight), the lower room's corridor running to its
        // lower entry and the upper room's from its upper entry. Of the places round the two rooms
        // (StairwellSites), the one whose corridors come out shortest, so the shaft stands beside the
        // rooms with its entries facing them rather than making a corridor wind round it. A stairwell
        // already standing near is shared instead where the settings allow (TryShare).
        private void BuildStairwell(MapConnection connection, LevelRoom lower, LevelRoom upper)
        {
            bool own = TryBestShaft(connection, lower, upper, out ShaftRoute shaft);
            int most = own ? shaft.Tiles + _settings.SharedStairwellReach : int.MaxValue;
            bool shared = TryShare(connection, lower, upper, most, out JoinRoute join);
            int tiles = shared ? join.Tiles : own ? shaft.Tiles : int.MaxValue;
            if (tiles > MostStairwellCorridorTiles && connection.Stairwell == StairwellPlacement.Any
                && !WantsStairCore(connection) && TryBuildStairCore(connection, lower, upper)) return;
            if (shared)
            {
                Commit(connection, join);
                return;
            }
            if (own)
            {
                Commit(connection, shaft);
                return;
            }
            Layout.Warnings.Add($"No room for a stairwell between {Describe(lower)} and {Describe(upper)}.");
        }

        private bool TryBestShaft(MapConnection connection, LevelRoom lower, LevelRoom upper, out ShaftRoute best)
        {
            best = default;
            System.Func<Vector2Int, bool> freeLow = _plan.FreeOn(lower.Deck), freeUp = _plan.FreeOn(upper.Deck);
            int bestCost = int.MaxValue, routed = 0, tried = 0;
            RectInt low = lower.Footprint.Bounds, up = upper.Footprint.Bounds;
            System.Func<Vector2Int, int> toLower = DoorSteps(lower) ?? (t => StairwellSites.StepsFrom(low, t)),
                                         toUpper = DoorSteps(upper) ?? (t => StairwellSites.StepsFrom(up, t));
            foreach (StairwellSites.Site site in StairwellSites.Ranked(low, up, toLower, toUpper, Shapes(connection),
                                                                        _settings.StairwellWidth, Length, freeLow, freeUp))
            {
                if (site.Rank >= bestCost || routed >= MostRoutedShafts || ++tried > MostTriedShafts) break;
                if (!TryRouteShaft(site.Place, lower, upper, freeLow, freeUp, out ShaftRoute route)) continue;

                routed++;
                int cost = site.CostWith(route.Tiles);
                if (cost >= bestCost) continue;
                best = route;
                bestCost = cost;
            }
            return routed > 0;
        }

        // Steps from the room's floor to a tile through the nearest doorway a corridor can leave by.
        private System.Func<Vector2Int, int> DoorSteps(LevelRoom room)
        {
            var outsides = new List<Vector2Int>();
            foreach (CorridorDoor door in _plan.EveryDoor(room, room.Center, int.MaxValue))
                if (door.Straight) outsides.Add(door.Outside);
            return StairwellSites.StepsToDoors(outsides);
        }

        // The corridors from each room to its entry of a shaft at `place`. Each touches the shaft only at
        // its own entry: shaft tiles are open floor on both decks, so a corridor running beside it would
        // open onto the flights (on the upper deck, a drop down the shaft).
        private bool TryRouteShaft(StairwellPlaces.Place place, LevelRoom lower, LevelRoom upper,
                                   System.Func<Vector2Int, bool> freeLow, System.Func<Vector2Int, bool> freeUp, out ShaftRoute route)
        {
            route = default;
            RectInt shaft = place.Shaft;
            Vector2Int lowEntry = place.LowerEntry, upEntry = place.UpperEntry;
            System.Func<Vector2Int, bool> passLow = t => freeLow(t) && !shaft.Contains(t) && (t == lowEntry || !CorridorPlan.Touches(shaft, t));
            System.Func<Vector2Int, bool> passUp  = t => freeUp(t) && !shaft.Contains(t) && (t == upEntry || !CorridorPlan.Touches(shaft, t));
            if (!_plan.TryRouteTo(lower, lowEntry, passLow, out CorridorDoor lowDoor, out List<Vector2Int> lowPath)) return false;
            if (!_plan.TryRouteTo(upper, upEntry, passUp, out CorridorDoor upDoor, out List<Vector2Int> upPath)) return false;
            // The router doesn't hold a route's first tile, just outside its room, to the same rule.
            if (lowPath[0] != lowEntry && CorridorPlan.Touches(shaft, lowPath[0])) return false;
            if (upPath[0] != upEntry && CorridorPlan.Touches(shaft, upPath[0])) return false;

            route = new ShaftRoute(place, new JoinRoute(null, lowDoor, lowPath, upDoor, upPath));
            return true;
        }

        private void Commit(MapConnection connection, ShaftRoute route)
        {
            StairwellPlaces.Place place = route.Place;
            var shaft = new List<Vector2Int>();
            foreach (Vector2Int tile in place.Shaft.allPositionsWithin) shaft.Add(tile);
            LevelRoom lower = route.Corridors.LowDoor.Room;
            _plan.Reserve(shaft, lower.Deck);
            _plan.Reserve(shaft, lower.Deck + 1);
            Layout.AddStairwell(new LevelStairwell(connection, lower.Deck, place.Shaft, place.LowerEntry, place.UpperEntry, place.Shape));
            Commit(connection, route.Corridors);
        }

        // The corridors and doorways of a connection to a stairwell, its own or one it shares.
        private void Commit(MapConnection connection, JoinRoute route)
        {
            LevelRoom lower = route.LowDoor.Room, upper = route.UpDoor.Room;
            _plan.UseDoor(lower, route.LowDoor.Outside);
            _plan.UseDoor(upper, route.UpDoor.Outside);
            _plan.Reserve(route.LowPath, lower.Deck);
            _plan.Reserve(route.UpPath, upper.Deck);
            Layout.AddCorridor(connection, lower.Deck, route.LowPath);
            Layout.AddCorridor(connection, upper.Deck, route.UpPath);
            route.Shared?.Share(connection);
            _plan.AddDoorways(connection, route.LowDoor, route.UpDoor);
        }

        // Its own draw, by its two rooms, so whether one stairwell has a well never moves another's.
        private List<StairwellShape> Shapes(MapConnection connection) =>
            StairwellPlaces.ShapesFor(_settings.SwitchbackStairwells,
                                      _seed.Derive(connection.A).Derive(connection.B).Stream().Chance(_settings.OpenWellChance));

        private int Length => StairwellPlaces.LengthFor(_settings.DeckHeight);

        // --- Sharing a stairwell ------------------------------------------------------------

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

        // --- Stair cores --------------------------------------------------------------------

        // Built inside its two rooms when its placement asks (MapConnection.Stairwell), the settings'
        // chance falls, or a stairwell beside them would need long corridors (BuildStairwell): a
        // stair core (StairCorePlaces) cut out of both rooms' floors. The shaft and each
        // deck's lobby are the connection's own tiles, like an outside stairwell's shaft and corridors,
        // so the walls, doors, signs, culling and everything else that follows a connection treat it as
        // one; its doorways open from each room onto its lobby. Rooms with a landmark don't take one.
        // A room with curved walls or its corners cut at 45° does: the core is a hole in its floor,
        // which its outline walls square on the tiles' edges (RoomOutline), and it keeps out of the
        // cut corners and clear of the curve (StairCorePlaces).
        private bool TryBuildStairCore(MapConnection connection, LevelRoom lower, LevelRoom upper)
        {
            if (!HoldsStairCore(lower) || !HoldsStairCore(upper)
                || !StairCorePlaces.TryFind(lower.Footprint, upper.Footprint, Shapes(connection), _settings.StairwellWidth, Length,
                                            out StairCorePlaces.Core core, cornerCut: Mathf.Max(lower.Chamfer, upper.Chamfer)))
            {
                if (connection.Stairwell == StairwellPlacement.InsideRooms)
                    Layout.Warnings.Add($"No room for stairs inside {Describe(lower)} and {Describe(upper)}: a stairwell beside them instead.");
                return false;
            }

            StairwellPlaces.Place place = core.Place;
            Layout.CutFromRoom(lower, core.LowerCut);
            Layout.CutFromRoom(upper, core.UpperCut);
            Layout.AddCorridor(connection, lower.Deck, new[] { place.LowerEntry });
            Layout.AddCorridor(connection, upper.Deck, new[] { place.UpperEntry });
            Layout.AddStairwell(new LevelStairwell(connection, lower.Deck, place.Shaft, place.LowerEntry, place.UpperEntry, place.Shape, insideRooms: true));
            _plan.AddDoorways(connection, lower, core.LowerDoor, place.LowerEntry, upper, core.UpperDoor, place.UpperEntry);
            return true;
        }

        private bool WantsStairCore(MapConnection connection) => connection.Stairwell switch
        {
            StairwellPlacement.InsideRooms => true,
            StairwellPlacement.Outside     => false,
            _ => _seed.Derive("stair core").Derive(connection.A).Derive(connection.B).Stream().Chance(_settings.StairCoreChance),
        };

        private static bool HoldsStairCore(LevelRoom room) => room.Landmark == null;

        // --- Through a tall hall --------------------------------------------------------------

        // Run through its lower room instead of a stairwell, when the link was chosen to (ThroughHalls),
        // the room's floor plan and the ring round it are clear on the deck above (RoomCompactor laid
        // the deck above off it), and a doorway on its wall has room for the gallery it opens onto
        // (ThroughRoomEntrance), clear of the corners its outline will cut: the hall's ceiling rises a
        // deck, its tiles are kept clear on the deck above, and the upper room's corridor is routed on
        // that deck to the doorway, which stands a deck up the wall (LevelDoorway.OpenOnDeckAbove). Its
        // structure lays the gallery first (RoomStructurePlanner): a straight stair along the wall
        // where it is long enough, else one turning on a landing half way up.
        private bool TryBuildThroughHall(MapConnection connection, LevelRoom hall, LevelRoom upper)
        {
            if (TryRunThroughHall(connection, hall, upper)) return true;
            if (connection.Stairwell == StairwellPlacement.ThroughLowerRoom)
                Layout.Warnings.Add($"No way up through {Describe(hall)} to {Describe(upper)}: other stairs instead.");
            return false;
        }

        private bool TryRunThroughHall(MapConnection connection, LevelRoom hall, LevelRoom upper)
        {
            HashSet<Vector2Int> blockedUp = _plan.BlockedOn(upper.Deck), reservedUp = _plan.ReservedOn(upper.Deck);
            var above = new HashSet<Vector2Int>();
            foreach (Vector2Int tile in hall.Footprint.Tiles)
                foreach (Vector2Int step in GridNeighbours.Eight)
                {
                    above.Add(tile);
                    above.Add(tile + step);
                }
            // No room, corridor or shaft of the deck above over it (a tall hall keeps those off already).
            foreach (Vector2Int tile in above)
                if (Layout.RoomAt(upper.Deck, tile) != null || reservedUp.Contains(tile)) return false;

            int levels = ThroughHalls.Levels(Layout);
            HashSet<Vector2Int> cut = ThroughHalls.CutTiles(hall), doorways = new();
            foreach (LevelDoorway doorway in Layout.Doorways)
                if (doorway.Room == hall) doorways.Add(doorway.RoomTile);
            System.Func<Vector2Int, bool> passUp = t => !blockedUp.Contains(t) && !reservedUp.Contains(t) && !above.Contains(t);
            int tried = 0;
            foreach (CorridorDoor door in _plan.EveryDoor(hall, upper.Center, CorridorPlan.MaxDoorsAround))
            {
                if (!door.Straight) continue;
                Gallery entrance = ThroughRoomEntrance.GalleryFor(hall.Footprint, door.Inside, door.Outside - door.Inside, levels, hall.Center);
                if (entrance == null || !ThroughHalls.KeepsOff(entrance, cut) || !ThroughHalls.KeepsOff(entrance, doorways)) continue;
                if (++tried > CorridorPlan.GoalDoors) break;
                if (!_plan.TryRouteTo(upper, door.Outside, passUp, out CorridorDoor upDoor, out List<Vector2Int> path)) continue;

                hall.LiftCeilingTo(Mathf.Min(Layout.DeckHeight + _settings.WallHeightOf(hall.Function), Layout.DeckHeight + _settings.MostHeightUnderADeck));
                foreach (Vector2Int tile in above) blockedUp.Add(tile);
                // No other doorway onto any tile of the gallery: its stairs and deck stand there.
                foreach (Vector2Int tile in ThroughRoomEntrance.TilesOf(entrance))
                    foreach (Vector2Int step in GridNeighbours.Four)
                        if (!hall.Footprint.Contains(tile + step)) _plan.UseDoor(hall, tile + step);
                _plan.UseDoor(upper, upDoor.Outside);
                _plan.Reserve(path, upper.Deck);
                Layout.AddCorridor(connection, upper.Deck, path);
                _plan.AddDoorways(connection, door, upDoor);
                LevelDoorway high = Layout.Doorways.FindLast(d => d.Connection == connection && d.Room == hall);
                high.OpenOnDeckAbove(upper.Deck, levels, entrance);
                return true;
            }
            return false;
        }

        // --- Up a keep's wall --------------------------------------------------------------------

        // Upper rooms of at least this many tiles are entered through a courtyard on the keep's top
        // (CourtWidth across, CourtDepth deep); smaller ones through a gatehouse porch a tile deep.
        private const int CourtRoomTiles = 150;
        private const int CourtWidth = 3;
        private const int CourtDepth = 2;

        // Where the upper room stands on a keep in the lower one (CastleKeeps), a castle's way in: a
        // stair up from the lower room's floor (KeepApproach: a broad one straight at the keep where
        // it fits, the grandest first, else one along the keep's face) to a gate a deck up the
        // keep's face (LevelDoorway.OpenOnDeckAbove), which the lower room's structure lays first.
        // Beyond the gate, on the keep's top, a yard cut from the upper room's edge (corridor tiles of
        // the upper deck, the keep still under them), with the room's doorway at its back: a
        // courtyard in a big room, a one-tile porch in a small one (or where no courtyard fits).
        // Of the upper room's doorways, those nearest the lower room's middle are tried first, every
        // one for each shape before the next. Not from a curved room, whose outline would round the
        // yard's corners off; a chamfered one cuts no corner beside a doorway. A link pinned to a way
        // of its own (StairwellPlacement) keeps it.
        private bool TryClimbKeep(MapConnection connection, LevelRoom lower, LevelRoom upper)
        {
            LevelKeep keep = Layout.Keeps.Find(k => k.Lower == lower && k.Upper == upper);
            if (keep == null || upper.Footprint.CurvedWalls || connection.Stairwell != StairwellPlacement.Any) return false;

            int levels = ThroughHalls.Levels(Layout);
            var doorways = new HashSet<Vector2Int>();
            foreach (LevelDoorway doorway in Layout.Doorways)
                if (doorway.Room == lower || doorway.Room == upper) doorways.Add(doorway.RoomTile);
            HashSet<Vector2Int> reservedUp = _plan.ReservedOn(upper.Deck);
            HashSet<Vector2Int> cut = CastleKeeps.OutlineCuts(lower, _settings.CurveSmoothing);
            List<CorridorDoor> doors = _plan.EveryDoor(upper, lower.Center, CorridorPlan.MaxDoorsAround);
            System.Func<Vector2Int, bool> isKeep = tile => Layout.KeepAt(lower.Deck, tile) == keep;
            for (int shape = 0; shape < KeepApproach.ShapeCount; shape++)
                foreach (CorridorDoor door in doors)
                {
                    if (!door.Straight) continue;
                    // The gate's tile in the lower room, against the keep, and the yard's first tile over it.
                    Vector2Int porch = door.Inside, outward = door.Outside - door.Inside, gate = door.Outside;
                    if (!isKeep(porch) || !lower.Footprint.Contains(gate)) continue;
                    if (!TryYard(upper, porch, outward, isKeep, doorways, reservedUp, out List<Vector2Int> yard, out Vector2Int inside)) continue;
                    Gallery entrance = KeepApproach.For(shape, lower.Footprint, gate, -outward, levels, isKeep, lower.Center);
                    if (entrance == null || !ThroughHalls.KeepsOff(entrance, doorways) || !ThroughHalls.KeepsOff(entrance, cut)
                        || !OpenAbove(entrance, upper.Deck, reservedUp)) continue;

                    ClimbKeep(connection, lower, upper, gate, entrance, yard, inside, levels);
                    return true;
                }
            Layout.Warnings.Add($"No outside stair up the keep under {Describe(upper)}: other stairs instead.");
            return false;
        }

        // The yard behind a keep's gate at `porch` (a tile of the upper room's edge facing `outward`):
        // a courtyard where the room is big enough and one fits, else the porch alone. Every tile of
        // it the keep's, the room's, and no doorway's or other corridor's; `inside`, the room's tile
        // behind its middle, where the room's doorway opens onto it, the room's too; and the room
        // still in one piece without it.
        private bool TryYard(LevelRoom upper, Vector2Int porch, Vector2Int outward, System.Func<Vector2Int, bool> isKeep,
                             HashSet<Vector2Int> doorways, HashSet<Vector2Int> reservedUp, out List<Vector2Int> yard, out Vector2Int inside)
        {
            var along = new Vector2Int(-outward.y, outward.x);
            foreach ((int width, int depth) in upper.Footprint.Count >= CourtRoomTiles ? new[] { (CourtWidth, CourtDepth), (1, 1) } : new[] { (1, 1) })
            {
                // The middle column first, from the gate inward, so the yard's tiles run gate to doorway
                // and its ends are those two (CorridorClimbs reads a corridor's doorways off its ends).
                yard = new List<Vector2Int>(width * depth);
                for (int row = 0; row < depth; row++) yard.Add(porch - outward * row);
                for (int column = 1; column <= width / 2; column++)
                    for (int row = 0; row < depth; row++)
                    {
                        yard.Insert(yard.Count - 1, porch - outward * row + along * column);
                        yard.Insert(yard.Count - 1, porch - outward * row - along * column);
                    }
                inside = porch - outward * depth;
                if (YardFits(upper, yard, inside, isKeep, doorways, reservedUp)) return true;
            }
            yard = null;
            inside = default;
            return false;
        }

        private static bool YardFits(LevelRoom upper, List<Vector2Int> yard, Vector2Int inside, System.Func<Vector2Int, bool> isKeep,
                                     HashSet<Vector2Int> doorways, HashSet<Vector2Int> reservedUp)
        {
            if (!upper.Footprint.Contains(inside) || doorways.Contains(inside)) return false;
            foreach (Vector2Int tile in yard)
                if (!isKeep(tile) || !upper.Footprint.Contains(tile) || doorways.Contains(tile) || reservedUp.Contains(tile)) return false;
            return upper.Footprint.StaysWholeWithout(yard);
        }

        // Lays a castle's way in (TryClimbKeep): the yard cut from the upper room as the link's
        // corridor on the deck above, the lower room's gate onto its first tile opening a deck up
        // onto `entrance`, and the upper room's doorway onto its last.
        private void ClimbKeep(MapConnection connection, LevelRoom lower, LevelRoom upper, Vector2Int gate, Gallery entrance,
                               List<Vector2Int> yard, Vector2Int inside, int levels)
        {
            Layout.CutFromRoom(upper, yard);
            // Nothing of the deck above is laid over the stair, and no other doorway opens onto it.
            HashSet<Vector2Int> blockedUp = _plan.BlockedOn(upper.Deck);
            foreach (Vector2Int tile in ThroughRoomEntrance.TilesOf(entrance)) blockedUp.Add(tile);
            foreach (Vector2Int tile in ThroughRoomEntrance.TilesOf(entrance))
                foreach (Vector2Int step in GridNeighbours.Four)
                    if (!lower.Footprint.Contains(tile + step)) _plan.UseDoor(lower, tile + step);
            // Nor onto the yard: it is the keep's top, walled but at its gate and the room's doorway.
            foreach (Vector2Int tile in yard) _plan.UseDoor(upper, tile);
            _plan.Reserve(yard, upper.Deck);
            Layout.AddCorridor(connection, upper.Deck, yard);
            _plan.AddDoorways(connection, lower, gate, yard[0], upper, inside, yard[yard.Count - 1]);
            LevelDoorway high = Layout.Doorways.FindLast(d => d.Connection == connection && d.Room == lower);
            high.OpenOnDeckAbove(upper.Deck, levels, entrance);
        }

        // Whether nothing of `deck` stands over a gallery: it rises in the open.
        private bool OpenAbove(Gallery gallery, int deck, HashSet<Vector2Int> reserved)
        {
            foreach (Vector2Int tile in ThroughRoomEntrance.TilesOf(gallery))
                if (Layout.IsWalkable(deck, tile) || reserved.Contains(tile)) return false;
            return true;
        }

        private static string Describe(LevelRoom room) => CorridorPlan.Describe(room);
    }
}
