using System.Collections.Generic;
using UnityEngine;
using CGD.Algorithms;
using CGD.Core;
using CGD.Map;

namespace CGD.Level
{
    // Turns a MapGraph into a LevelLayout:
    //   1. RoomPlacer gives each node a room: cells, function, size and floor plan.
    //   2. Each connection becomes a corridor from a door socket facing one room to one
    //      facing the other, routed around every room. One between decks climbs a stairwell:
    //      a stair core inside its two rooms where they stand one over the other, up through
    //      a tall hall, or a shaft of its own beside them with a corridor to each.
    //   3. With the doorways fixed, each room's structure (walkways, pillars, dividers) is
    //      planned by RoomStructurePlanner — for a faction's fight room, the best of a few
    //      tries at its priorities (RoomTraitFit) and its flank (RoomFlank), built up as far as
    //      the map director asks for the room's beat (MapDirector, BeatTuning).
    // Corridors keep a wall's width apart so two connections never merge into one — the
    // level has exactly the routes the graph has. When that's impossible (crossing
    // shortcuts) the corridors cross and a warning says so.
    public class LevelLayoutBuilder
    {
        // Doorways on one side of a room sit this many tiles apart, so neighbouring
        // corridors still have a wall between them.
        private const int DoorSpacing = 2;

        private readonly LevelBuildSettings _settings;
        private readonly int _lowestLevel;
        private readonly int _highestLevel;

        public LevelLayoutBuilder(LevelBuildSettings settings) : this(settings, settings.LowestLevel, settings.HighestLevel) { }

        // Rooms take floor levels from `lowestLevel` to `highestLevel` only, within the settings'
        // own (which the walls' footing is sized for): a narrower range for one room on its own.
        public LevelLayoutBuilder(LevelBuildSettings settings, int lowestLevel, int highestLevel)
        {
            _settings = settings;
            _lowestLevel  = Mathf.Clamp(lowestLevel, settings.LowestLevel, 0);
            _highestLevel = Mathf.Clamp(highestLevel, 0, settings.HighestLevel);
        }

        // `seed` varies the room shapes; the same seed and graph give the same layout.
        // `content` resolves the graph's faction indices; without it rooms have no faction.
        public LevelLayout Build(MapGraph graph, Vector2 nodeSpacing, Seed seed, MapContentSettings content = null)
        {
            LevelLayout layout = PlaceRooms(graph, nodeSpacing, seed, content);
            if (graph == null || graph.Nodes.Count == 0) return layout;

            var directLinks = new DirectRoomAligner(_settings.CellTiles).Align(graph, layout);
            DeckClearance.LiftCeilings(layout, _settings);
            BuildCorridors(graph, layout, directLinks, seed.Derive("stairwells"));
            PlanOutlines(layout);
            var climbs = new CorridorClimbs(layout);
            PlanStructures(seed.Derive("structure"), graph, layout, climbs, new DeckClearance(layout, _settings, climbs, _highestLevel));
            LadderPlanner.Plan(layout, _settings.LadderChance, seed.Derive("ladders"));
            climbs.LayAll(layout);
            TagOutlineCorners(layout);
            BeatReview.ReviewStructures(graph, layout, _settings);
            layout.Windows.AddRange(RoomWindowPlanner.Plan(layout, _settings.WallGaps.RoomWindowChance, seed.Derive("room windows").Stream()));
            return layout;
        }

        // Step 1 alone: the room (function, cells, floor plan) each node gets, exactly as Build
        // gives it — cheap enough for the map editor to label nodes with after every edit.
        public LevelLayout PlaceRooms(MapGraph graph, Vector2 nodeSpacing, Seed seed, MapContentSettings content = null)
        {
            var layout = new LevelLayout(_settings.TileSize, _settings.DeckHeight);
            if (graph == null || graph.Nodes.Count == 0)
            {
                layout.Warnings.Add("The map graph is empty.");
                return layout;
            }

            layout.AttachDirection(MapDirector.Plan(graph, content != null ? content.Pacing : null, _settings.Director));
            new RoomPlacer(_settings).Place(graph, nodeSpacing, seed.Derive("rooms"), layout, content);
            return layout;
        }

        // Peaks and the boss room go last, once the fights beside them are built, and are planned to
        // hold more cover for their size than any of them (BeatReview.CoverBar as the structure
        // target's CoverAbove). Only one whose additions ran out first is built again from the
        // director's seeds (MapDirectorSettings.CoverRetries), keeping the try closest to its beat.
        // Seeds are per room, so the order moves no draw.
        private void PlanStructures(Seed seed, MapGraph graph, LevelLayout layout, CorridorClimbs climbs, DeckClearance clearance)
        {
            var planner = new RoomStructurePlanner(_settings.WallGaps);
            var rooms = new List<LevelRoom>(layout.Rooms.Values);
            rooms.Sort((a, b) => MapDirector.IsSetPiece(a.Beat).CompareTo(MapDirector.IsSetPiece(b.Beat)));
            int retries = _settings.Director != null ? _settings.Director.CoverRetries : 0;
            foreach (LevelRoom room in rooms)
            {
                Seed roomSeed = seed.Derive(room.Node.Id);
                StructureTarget target = _settings.TuningFor(room).Structure;
                if (MapDirector.IsSetPiece(room.Beat))
                    target = target.WithCoverAbove(BeatReview.CoverBar(graph, layout, room, _settings.StructureBudget));
                RoomStructure structure = PlanRoom(planner, room, layout, roomSeed, target, climbs, clearance);
                if (MapDirector.IsSetPiece(room.Beat) && retries > 0)
                    structure = BeatReview.BestSetPiece(graph, layout, room, structure, _settings.StructureBudget, retries,
                                                        attempt => PlanRoom(planner, room, layout, roomSeed.Derive("director").Derive(attempt), target, climbs, clearance));
                room.AttachStructure(structure);
                WarnOfUnreachedDoorways(room, layout);
                climbs.Settle(room, layout);
                if (room.Beat != RoomBeat.None) room.AddTag($"{room.Beat} beat");
                if (room.BreachFaction != null) room.AttachBreachEntrances(BreachEntrances(room, layout));
            }
        }

        // A doorway a deck up a hall's wall whose gallery didn't fit leads nowhere: said, so it is seen.
        private static void WarnOfUnreachedDoorways(LevelRoom room, LevelLayout layout)
        {
            foreach (LevelDoorway doorway in layout.Doorways)
                if (doorway.Room == room && doorway.OpensOnDeckAbove && room.Structure.GalleryAbove(doorway.RoomTile) == null)
                    layout.Warnings.Add($"The doorway a deck up {Describe(room)}'s wall has no gallery to open onto.");
        }

        private RoomStructure PlanRoom(RoomStructurePlanner planner, LevelRoom room, LevelLayout layout, Seed seed, StructureTarget target,
                                       CorridorClimbs climbs, DeckClearance clearance)
        {
            FactionDesign design = _settings.DesignFor(room.Faction);
            RoomStructureRule divider = room.BreachFaction != null ? _settings.DesignFor(room.BreachFaction)?.BreachDivider : null;
            int tries = RoomTraitFit.TriesFor(room, _settings.RuleFor(room.Node.Type), design, _settings);
            // Over the deck below, a sunken floor may only go as deep as the ceilings under it leave room for.
            int lowest = Mathf.Max(_lowestLevel, clearance.LowestLevelOver(room));
            return BestStructure(planner, room, layout, seed, design, divider, room.DesignStrength, tries,
                                 _settings.UsesIsovist(IsovistUse.Traits), lowest, _highestLevel, _settings.StructureBudget,
                                 _settings.ElevationBudget, RoomFurnisher.AnchorsOf(_settings, room), target, climbs.HighestFor);
        }

        // The doorways of a Breach room whose corridors come from a room the breach faction holds.
        private static List<Vector2Int> BreachEntrances(LevelRoom room, LevelLayout layout)
        {
            var entrances = new List<Vector2Int>();
            foreach (LevelDoorway doorway in layout.Doorways)
            {
                if (doorway.Room != room || doorway.Connection == null) continue;
                if (layout.Rooms.TryGetValue(doorway.Connection.Other(room.Node.Id), out LevelRoom other)
                    && other.Node.Faction == room.Node.BreachFaction)
                    entrances.Add(doorway.RoomTile);
            }
            return entrances;
        }

        // A fight room a faction design holds keeps the try whose walls and lines of fire come
        // closest to the faction's priorities (RoomTraitFit), and that leaves a flank (RoomFlank);
        // any other room has one try.
        private static RoomStructure BestStructure(RoomStructurePlanner planner, LevelRoom room, LevelLayout layout, Seed seed,
                                                   FactionDesign design, RoomStructureRule breachDivider, float strength, int tries, bool isovist,
                                                   int lowestLevel, int highestLevel, StructureBudget budget, ElevationBudget elevation,
                                                   IReadOnlyList<RoomPropPlacement> anchors, StructureTarget target,
                                                   System.Func<LevelDoorway, int> entranceClimb)
        {
            RoomStructure best = null;
            int bestMiss = int.MaxValue;
            for (int attempt = 0; attempt < tries && bestMiss > 0; attempt++)
            {
                RoomStructure structure = planner.Plan(room, layout.Doorways, RoomTraitFit.Try(seed, attempt).Stream(), design?.Structure, design?.Additions,
                                                      breachDivider, strength, lowestLevel, highestLevel, budget, elevation, anchors, target, entranceClimb);
                if (tries == 1) return structure;

                int miss = RoomTraitFit.Miss(RoomTraitMeasure.Measure(structure, System.Array.Empty<PlannedProp>(), isovist), design.Priorities,
                                             countConcealment: false) + RoomFlank.Miss(structure);
                if (miss >= bestMiss) continue;
                best     = structure;
                bestMiss = miss;
            }
            return best;
        }

        // Curved and chamfered rooms get their wall line now the doorways are fixed. The structure
        // planner marks the tiles a chamfer cuts into as structure, so nothing is built, put or
        // spawned on them.
        private void PlanOutlines(LevelLayout layout)
        {
            foreach (LevelRoom room in layout.Rooms.Values)
            {
                if (!room.Footprint.CurvedWalls && room.Chamfer <= 0) continue;

                // Only its doorways open the wall: a slanted doorway's corridor also touches the step
                // beside it, which stays walled.
                var doorways = new HashSet<(Vector2Int, Vector2Int)>();
                foreach (LevelDoorway doorway in layout.Doorways)
                    if (doorway.Room == room) doorways.Add((doorway.RoomTile, doorway.Outward));
                RoomOutlinePlan outline = RoomOutline.Plan(room.Footprint, (tile, side) => doorways.Contains((tile, side)),
                                                            room.Chamfer, RoomOutline.SmoothingFor(room.Footprint.Bounds, _settings.CurveSmoothing));
                room.AttachOutline(outline);
            }
        }

        // The tiles beside each cut become the room's corners for corner props.
        private static void TagOutlineCorners(LevelLayout layout)
        {
            foreach (LevelRoom room in layout.Rooms.Values)
            {
                if (room.Outline == null) continue;
                foreach (Vector2Int tile in room.Outline.CornerTiles)
                    if (!room.Outline.CutTiles.Contains(tile)) room.Structure?.Tag(tile, RoomTileTags.Corner);
            }
        }

        // --- Corridors -------------------------------------------------------------------

        private void BuildCorridors(MapGraph graph, LevelLayout layout, Dictionary<MapConnection, DirectLink> directLinks, Seed stairwellSeed)
        {
            var analysis = new MapGraphAnalysis(graph);
            // Per deck: rooms plus a one-tile ring around each, and corridors plus a one-tile ring around each.
            var blockedOn  = new DeckTileSets();
            var reservedOn = new DeckTileSets();
            var usedDoors = new Dictionary<int, HashSet<Vector2Int>>();

            foreach (LevelRoom room in layout.Rooms.Values)
            {
                usedDoors[room.Node.Id] = new HashSet<Vector2Int>();
                HashSet<Vector2Int> blockedHere = blockedOn.On(room.Deck);
                // A room taller than the deck over it is kept clear on that deck too (DeckClearance).
                HashSet<Vector2Int> blockedAbove = DeckClearance.ReachesIntoDeckAbove(layout, room, _settings) ? blockedOn.On(room.Deck + 1) : null;
                foreach (Vector2Int tile in room.Footprint.Tiles)
                    for (int dx = -1; dx <= 1; dx++)
                        for (int dy = -1; dy <= 1; dy++)
                        {
                            blockedHere.Add(tile + new Vector2Int(dx, dy));
                            blockedAbove?.Add(tile + new Vector2Int(dx, dy));
                        }
            }

            var router = new CorridorRouter(Expand(Bounds(layout), _settings.GapTiles));

            // Direct doors first: they claim their doorways before any hallway is routed past.
            foreach (var (connection, link) in directLinks)
            {
                LevelRoom a = layout.Rooms[connection.A], b = layout.Rooms[connection.B];
                usedDoors[a.Node.Id].Add(link.OutsideA);
                usedDoors[b.Node.Id].Add(link.OutsideB);

                Reserve(link.Tiles, reservedOn.On(a.Deck));
                layout.AddCorridor(connection, a.Deck, link.Tiles);
                AddDoorways(layout, analysis, connection, a, link.InsideA, link.OutsideA, b, link.InsideB, link.OutsideB);
            }

            // Short connections first: they have the fewest ways around each other.
            var connections = new List<MapConnection>(graph.Connections);
            connections.Sort((x, y) => Distance(layout, x).CompareTo(Distance(layout, y)));

            foreach (MapConnection connection in connections)
            {
                if (directLinks.ContainsKey(connection)) continue;
                if (!layout.Rooms.TryGetValue(connection.A, out LevelRoom a) ||
                    !layout.Rooms.TryGetValue(connection.B, out LevelRoom b)) continue;

                if (a.Deck != b.Deck)
                {
                    if (TryBuildStairCore(layout, analysis, connection, a, b, stairwellSeed)) continue;
                    if (TryBuildThroughHall(router, layout, analysis, connection, a, b, usedDoors, blockedOn, reservedOn, stairwellSeed)) continue;
                    BuildStairwell(router, layout, analysis, connection, a, b, usedDoors, blockedOn, reservedOn, stairwellSeed);
                    continue;
                }

                HashSet<Vector2Int> blocked = blockedOn.On(a.Deck), reserved = reservedOn.On(a.Deck);
                List<Door> doorsA = DoorCandidates(a, b, usedDoors[a.Node.Id]);
                List<Door> doorsB = DoorCandidates(b, a, usedDoors[b.Node.Id]);
                if (doorsA.Count == 0 || doorsB.Count == 0)
                {
                    layout.Warnings.Add($"No free doorway for the connection {Describe(a)} – {Describe(b)}.");
                    continue;
                }

                System.Func<Vector2Int, bool> clear    = t => !blocked.Contains(t) && !reserved.Contains(t);
                System.Func<Vector2Int, bool> crossing = t => !blocked.Contains(t);
                // A slanted doorway's throat (Door.Throat) passes inside the ring kept round its own
                // room, so it is let through there, but only clear of every other room and corridor.
                // Without bend chamfers a throat would be walled as a staircase, so slanted doorways go unused.
                System.Func<Vector2Int, LevelRoom, bool> throatFree = (t, own) =>
                    _settings.ChamferCorridorBends && !reserved.Contains(t) && ClearOfRooms(layout, t, own);
                // A pair meant to touch that couldn't be put together takes the shortest route
                // from any of its doorways; other links keep to the sides facing each other.
                if (!(connection.Direct && TryRouteAround(router, a, b, usedDoors, clear, throatFree, out Route route, NearestDoors))
                    && !TryRoute(router, doorsA, doorsB, clear, throatFree, out route)
                    && !TryRouteAround(router, a, b, usedDoors, clear, throatFree, out route))
                {
                    if (!TryRoute(router, doorsA, doorsB, crossing, throatFree, out route) && !TryRouteAround(router, a, b, usedDoors, crossing, throatFree, out route))
                    {
                        layout.Warnings.Add($"No corridor route between {Describe(a)} and {Describe(b)}.");
                        continue;
                    }
                    layout.Warnings.Add($"The corridor {Describe(a)} – {Describe(b)} crosses another corridor.");
                }

                usedDoors[a.Node.Id].Add(route.A.Outside);
                usedDoors[b.Node.Id].Add(route.B.Outside);
                // A cut never crosses another corridor, even on a route that had to.
                List<Vector2Int> path = CorridorCorners.Cut(route.Path, _settings.DiagonalCorridorSteps, clear);
                Reserve(path, reserved);
                layout.AddCorridor(connection, a.Deck, path);

                AddDoorways(layout, analysis, connection, route.A, route.B);
            }
        }

        // --- Stairwells ------------------------------------------------------------------

        // Doorways tried on each room toward a shaft.
        private const int StairwellDoors = 4;
        // Shafts whose corridors are routed, the best ranked first (StairwellSites), before the
        // shortest is kept; fewer once no place left could beat it. And places tried at all, routed
        // or not: a place whose corridors can't be routed costs a whole search each.
        private const int MostRoutedShafts = 6;
        private const int MostTriedShafts = 48;

        // A connection between neighbouring decks: a shaft free on both decks whose stairs climb a
        // deck (LevelStairwell: a switchback where the settings ask and one fits, else a straight
        // flight), the lower room's corridor running to its lower entry and the upper room's from its
        // upper entry. Of the places round the two rooms (StairwellSites), the one whose corridors come
        // out shortest, so the shaft stands beside the rooms with its entries facing them rather than
        // making a corridor wind round it.
        private void BuildStairwell(CorridorRouter router, LevelLayout layout, MapGraphAnalysis analysis, MapConnection connection,
                                    LevelRoom a, LevelRoom b, Dictionary<int, HashSet<Vector2Int>> usedDoors,
                                    DeckTileSets blockedOn, DeckTileSets reservedOn, Seed seed)
        {
            LevelRoom lower = a.Deck < b.Deck ? a : b, upper = lower == a ? b : a;
            if (upper.Deck - lower.Deck != 1)
            {
                layout.Warnings.Add($"{Describe(a)} and {Describe(b)} are more than a deck apart: no stairwell joins them.");
                return;
            }

            HashSet<Vector2Int> blockedLow = blockedOn.On(lower.Deck), reservedLow = reservedOn.On(lower.Deck);
            HashSet<Vector2Int> blockedUp  = blockedOn.On(upper.Deck), reservedUp  = reservedOn.On(upper.Deck);
            System.Func<Vector2Int, bool> freeLow = t => !blockedLow.Contains(t) && !reservedLow.Contains(t);
            System.Func<Vector2Int, bool> freeUp  = t => !blockedUp.Contains(t) && !reservedUp.Contains(t);

            List<StairwellShape> shapes = StairwellPlaces.ShapesFor(_settings.SwitchbackStairwells, OpenWellDrawn(seed, connection));
            int length = StairwellPlaces.LengthFor(_settings.DeckHeight);
            ShaftRoute best = default;
            int bestCost = int.MaxValue, routed = 0, tried = 0;
            foreach (StairwellSites.Site site in StairwellSites.Ranked(lower.Footprint.Bounds, upper.Footprint.Bounds, shapes,
                                                                        _settings.StairwellWidth, length, freeLow, freeUp))
            {
                if (site.Rank >= bestCost || routed >= MostRoutedShafts || ++tried > MostTriedShafts) break;
                if (!TryRouteShaft(router, site.Place, lower, upper, usedDoors, freeLow, freeUp, out ShaftRoute route)) continue;

                routed++;
                int cost = site.CostWith(route.LowPath.Count + route.UpPath.Count);
                if (cost >= bestCost) continue;
                best = route;
                bestCost = cost;
            }
            if (routed == 0)
            {
                layout.Warnings.Add($"No room for a stairwell between {Describe(a)} and {Describe(b)}.");
                return;
            }

            StairwellPlaces.Place place = best.Place;
            var shaft = new List<Vector2Int>();
            foreach (Vector2Int tile in place.Shaft.allPositionsWithin) shaft.Add(tile);
            usedDoors[lower.Node.Id].Add(best.LowDoor.Outside);
            usedDoors[upper.Node.Id].Add(best.UpDoor.Outside);
            Reserve(best.LowPath, reservedLow);
            Reserve(best.UpPath, reservedUp);
            Reserve(shaft, reservedLow);
            Reserve(shaft, reservedUp);
            layout.AddCorridor(connection, lower.Deck, best.LowPath);
            layout.AddCorridor(connection, upper.Deck, best.UpPath);
            layout.AddStairwell(new LevelStairwell(connection, lower.Deck, place.Shaft, place.LowerEntry, place.UpperEntry, place.Shape));
            AddDoorways(layout, analysis, connection, best.LowDoor, best.UpDoor);
        }

        // The corridors from each room to its entry of a shaft at `place`. Each touches the shaft only at
        // its own entry: shaft tiles are open floor on both decks, so a corridor running beside it would
        // open onto the flights (on the upper deck, a drop down the shaft).
        private static bool TryRouteShaft(CorridorRouter router, StairwellPlaces.Place place, LevelRoom lower, LevelRoom upper,
                                          Dictionary<int, HashSet<Vector2Int>> usedDoors,
                                          System.Func<Vector2Int, bool> freeLow, System.Func<Vector2Int, bool> freeUp, out ShaftRoute route)
        {
            route = default;
            RectInt shaft = place.Shaft;
            Vector2Int lowEntry = place.LowerEntry, upEntry = place.UpperEntry;
            System.Func<Vector2Int, bool> passLow = t => freeLow(t) && !shaft.Contains(t) && (t == lowEntry || !Touches(shaft, t));
            System.Func<Vector2Int, bool> passUp  = t => freeUp(t) && !shaft.Contains(t) && (t == upEntry || !Touches(shaft, t));
            if (!TryRouteTo(router, lower, lowEntry, usedDoors[lower.Node.Id], passLow, out Door lowDoor, out List<Vector2Int> lowPath)) return false;
            if (!TryRouteTo(router, upper, upEntry, usedDoors[upper.Node.Id], passUp, out Door upDoor, out List<Vector2Int> upPath)) return false;
            // The router doesn't hold a route's first tile, just outside its room, to the same rule.
            if (lowPath[0] != lowEntry && Touches(shaft, lowPath[0])) return false;
            if (upPath[0] != upEntry && Touches(shaft, upPath[0])) return false;

            route = new ShaftRoute(place, lowDoor, lowPath, upDoor, upPath);
            return true;
        }

        private readonly struct ShaftRoute
        {
            public ShaftRoute(StairwellPlaces.Place place, Door lowDoor, List<Vector2Int> lowPath, Door upDoor, List<Vector2Int> upPath)
            {
                Place   = place;
                LowDoor = lowDoor;
                LowPath = lowPath;
                UpDoor  = upDoor;
                UpPath  = upPath;
            }

            public StairwellPlaces.Place Place   { get; }
            public Door                  LowDoor { get; }
            public List<Vector2Int>      LowPath { get; }
            public Door                  UpDoor  { get; }
            public List<Vector2Int>      UpPath  { get; }
        }

        // Its own draw, by its two rooms, so whether one stairwell has a well never moves another's.
        private bool OpenWellDrawn(Seed seed, MapConnection connection) =>
            seed.Derive(connection.A).Derive(connection.B).Stream().Chance(_settings.OpenWellChance);

        // --- Stair cores -------------------------------------------------------------------

        // A connection between neighbouring decks whose rooms stand one over the other, built inside
        // them when its placement asks (MapConnection.Stairwell) or the settings' chance falls: a stair
        // core (StairCorePlaces) cut out of both rooms' floors. The shaft and each deck's lobby are the
        // connection's own tiles, like an outside stairwell's shaft and corridors, so the walls, doors,
        // signs, culling and everything else that follows a connection treat it as one; its doorways
        // open from each room onto its lobby. Rooms with a landmark or a wall line of their own
        // (curved or chamfered: their outline would follow the cut) don't take one.
        private bool TryBuildStairCore(LevelLayout layout, MapGraphAnalysis analysis, MapConnection connection, LevelRoom a, LevelRoom b, Seed seed)
        {
            LevelRoom lower = a.Deck < b.Deck ? a : b, upper = lower == a ? b : a;
            if (upper.Deck - lower.Deck != 1 || !WantsStairCore(connection, seed)) return false;

            List<StairwellShape> shapes = StairwellPlaces.ShapesFor(_settings.SwitchbackStairwells, OpenWellDrawn(seed, connection));
            int length = StairwellPlaces.LengthFor(_settings.DeckHeight);
            if (!HoldsStairCore(lower) || !HoldsStairCore(upper)
                || !StairCorePlaces.TryFind(lower.Footprint, upper.Footprint, shapes, _settings.StairwellWidth, length, out StairCorePlaces.Core core))
            {
                if (connection.Stairwell == StairwellPlacement.InsideRooms)
                    layout.Warnings.Add($"No room for stairs inside {Describe(lower)} and {Describe(upper)}: a stairwell beside them instead.");
                return false;
            }

            StairwellPlaces.Place place = core.Place;
            layout.CutFromRoom(lower, core.LowerCut);
            layout.CutFromRoom(upper, core.UpperCut);
            layout.AddCorridor(connection, lower.Deck, new[] { place.LowerEntry });
            layout.AddCorridor(connection, upper.Deck, new[] { place.UpperEntry });
            layout.AddStairwell(new LevelStairwell(connection, lower.Deck, place.Shaft, place.LowerEntry, place.UpperEntry, place.Shape, insideRooms: true));
            AddDoorways(layout, analysis, connection, lower, core.LowerDoor, place.LowerEntry, upper, core.UpperDoor, place.UpperEntry);
            return true;
        }

        private bool WantsStairCore(MapConnection connection, Seed seed) => connection.Stairwell switch
        {
            StairwellPlacement.InsideRooms => true,
            StairwellPlacement.Outside     => false,
            _ => seed.Derive("stair core").Derive(connection.A).Derive(connection.B).Stream().Chance(_settings.StairCoreChance),
        };

        private static bool HoldsStairCore(LevelRoom room) =>
            room.Landmark == null && !room.Footprint.CurvedWalls && room.Chamfer <= 0;

        // --- Through a tall hall ------------------------------------------------------------

        // A connection between neighbouring decks run through its lower room instead of a stairwell,
        // when that room is a hall that may span decks (LevelBuildSettings.SpansDecks), the chance
        // falls, its floor plan and the ring round it are clear on the deck above, and a doorway
        // on its wall has room for the gallery it opens onto (ThroughRoomEntrance): the hall's
        // ceiling rises a deck, its tiles are kept clear on the deck above, and the upper room's
        // corridor is routed on that deck to the doorway, which stands a deck up the wall
        // (LevelDoorway.OpenOnDeckAbove). Its structure lays the gallery first (RoomStructurePlanner).
        private bool TryBuildThroughHall(CorridorRouter router, LevelLayout layout, MapGraphAnalysis analysis, MapConnection connection,
                                         LevelRoom a, LevelRoom b, Dictionary<int, HashSet<Vector2Int>> usedDoors,
                                         DeckTileSets blockedOn, DeckTileSets reservedOn, Seed seed)
        {
            LevelRoom hall = a.Deck < b.Deck ? a : b, upper = hall == a ? b : a;
            if (upper.Deck - hall.Deck != 1 || !_settings.SpansDecks(hall.Function)) return false;
            // Outlines are planned after the corridors and would cut into the gallery's wall.
            if (hall.Footprint.CurvedWalls || hall.Chamfer > 0 || hall.Landmark != null) return false;
            if (!seed.Derive("through hall").Derive(connection.A).Derive(connection.B).Stream().Chance(_settings.ThroughHallChance)) return false;

            HashSet<Vector2Int> blockedUp = blockedOn.On(upper.Deck), reservedUp = reservedOn.On(upper.Deck);
            var above = new HashSet<Vector2Int>();
            foreach (Vector2Int tile in hall.Footprint.Tiles)
                foreach (Vector2Int step in GridNeighbours.Eight)
                {
                    above.Add(tile);
                    above.Add(tile + step);
                }
            // No room, corridor or shaft of the deck above over it (a tall hall keeps those off already).
            foreach (Vector2Int tile in above)
                if (layout.RoomAt(upper.Deck, tile) != null || reservedUp.Contains(tile)) return false;

            int levels = Mathf.RoundToInt(layout.DeckHeight / RoomElevation.StepHeight);
            System.Func<Vector2Int, bool> passUp = t => !blockedUp.Contains(t) && !reservedUp.Contains(t) && !above.Contains(t);
            int tried = 0;
            foreach (Door door in EveryDoor(hall, upper.Center, usedDoors[hall.Node.Id], MaxDoorsAround))
            {
                if (door.Throat.Count != 1) continue;
                List<Vector2Int> run = ThroughRoomEntrance.RunFor(hall.Footprint, door.Inside, door.Outside - door.Inside, levels, hall.Center);
                if (run == null) continue;
                if (++tried > StairwellDoors) break;
                if (!TryRouteTo(router, upper, door.Outside, usedDoors[upper.Node.Id], passUp, out Door upDoor, out List<Vector2Int> path)) continue;

                hall.LiftCeilingTo(Mathf.Min(layout.DeckHeight + _settings.WallHeightOf(hall.Function), layout.DeckHeight + _settings.MostHeightUnderADeck));
                foreach (Vector2Int tile in above) blockedUp.Add(tile);
                // No other doorway along the gallery's wall: its stair and deck stand against it.
                Vector2Int outward = door.Outside - door.Inside;
                foreach (Vector2Int tile in run) usedDoors[hall.Node.Id].Add(tile + outward);
                usedDoors[upper.Node.Id].Add(upDoor.Outside);
                Reserve(path, reservedUp);
                layout.AddCorridor(connection, upper.Deck, path);
                AddDoorways(layout, analysis, connection, door, upDoor);
                LevelDoorway high = layout.Doorways.FindLast(d => d.Connection == connection && d.Room == hall);
                high.OpenOnDeckAbove(upper.Deck, levels, run);
                return true;
            }
            return false;
        }

        // Whether a tile shares an edge with the area.
        private static bool Touches(RectInt area, Vector2Int tile) =>
            area.Contains(tile + Vector2Int.up) || area.Contains(tile + Vector2Int.down) || area.Contains(tile + Vector2Int.left) || area.Contains(tile + Vector2Int.right);

        // The shortest route from one of the room's free doorways (straight ones; a slanted
        // doorway's throat is left to room-to-room corridors) to `goal`.
        private static bool TryRouteTo(CorridorRouter router, LevelRoom room, Vector2Int goal, HashSet<Vector2Int> used,
                                       System.Func<Vector2Int, bool> isPassable, out Door door, out List<Vector2Int> path)
        {
            door = default;
            path = null;
            int tried = 0;
            foreach (Door candidate in EveryDoor(room, goal, used, MaxDoorsAround))
            {
                if (candidate.Throat.Count != 1) continue;
                if (++tried > StairwellDoors) break;
                List<Vector2Int> route = router.FindPath(candidate.Outside, goal, isPassable);
                if (route == null || (path != null && route.Count >= path.Count)) continue;
                door = candidate;
                path = route;
            }
            return path != null;
        }

        // Whether a throat tile beyond a doorway's own (Outside) is off every room and touches
        // none but its own, and that only corner to corner.
        private static bool ClearOfRooms(LevelLayout layout, Vector2Int tile, LevelRoom own)
        {
            if (layout.RoomAt(own.Deck, tile) != null) return false;
            foreach (Vector2Int step in GridNeighbours.Eight)
            {
                LevelRoom beside = layout.RoomAt(own.Deck, tile + step);
                if (beside != null && (beside != own || !GridNeighbours.IsDiagonal(step))) return false;
            }
            return true;
        }

        // A connection's doorways: the gate (or door) goes on the end nearer Start, and each end
        // knows whether it leads back toward Start or onward.
        private static void AddDoorways(LevelLayout layout, MapGraphAnalysis analysis, MapConnection connection,
            LevelRoom a, Vector2Int insideA, Vector2Int outsideA, LevelRoom b, Vector2Int insideB, Vector2Int outsideB,
            Vector2Int slantA = default, Vector2Int slantB = default)
        {
            bool gateAtA = analysis.Progress(a.Node.Id) <= analysis.Progress(b.Node.Id);
            int depthA = analysis.Depth(a.Node.Id), depthB = analysis.Depth(b.Node.Id);
            layout.Doorways.Add(new LevelDoorway(a, connection, insideA, outsideA, gateAtA, DirectionOf(depthA, depthB), slantA));
            layout.Doorways.Add(new LevelDoorway(b, connection, insideB, outsideB, !gateAtA, DirectionOf(depthB, depthA), slantB));
        }

        private static void AddDoorways(LevelLayout layout, MapGraphAnalysis analysis, MapConnection connection, Door a, Door b) =>
            AddDoorways(layout, analysis, connection, a.Room, a.Inside, a.Outside, b.Room, b.Inside, b.Outside, a.Slant, b.Slant);

        private static DoorwayDirection DirectionOf(int ownDepth, int otherDepth)
        {
            if (ownDepth == MapGraphAnalysis.Unreachable || otherDepth == MapGraphAnalysis.Unreachable) return DoorwayDirection.Level;
            if (otherDepth < ownDepth) return DoorwayDirection.Back;
            return otherDepth > ownDepth ? DoorwayDirection.Onward : DoorwayDirection.Level;
        }

        private readonly struct Door
        {
            public Door(LevelRoom room, DoorSocket socket)
            {
                Room    = room;
                Inside  = socket.Inside;
                Outside = socket.Outside;
                Slant   = socket.Slant;
                Throat  = socket.Throat(ThroatSteps);
            }
            public LevelRoom  Room    { get; }
            public Vector2Int Inside  { get; }
            public Vector2Int Outside { get; }
            public Vector2Int Slant   { get; }
            // The corridor's first tiles from Outside: just Outside on a straight wall; on a slanted
            // one a staircase out along the diagonal (DoorSocket.Throat), the route going on from its end.
            public List<Vector2Int> Throat { get; }
            public Vector2Int ThroatEnd => Throat[Throat.Count - 1];
        }

        private readonly struct Route
        {
            public Route(Door a, Door b, List<Vector2Int> path) { A = a; B = b; Path = path; }
            public Door A { get; }
            public Door B { get; }
            public List<Vector2Int> Path { get; }
        }

        // Tries the doorway pairs from the facing sides first and keeps the shortest route;
        // only when none of those connect are the rooms' other sides tried. Picking a
        // doorway blindly can send a corridor the long way round the whole map, walling in
        // rooms that later corridors then have to cross into.
        private static bool TryRoute(CorridorRouter router, List<Door> doorsA, List<Door> doorsB,
            System.Func<Vector2Int, bool> isPassable, System.Func<Vector2Int, LevelRoom, bool> throatFree, out Route best)
        {
            best = default;
            for (int limit = 2; limit <= 4; limit += 2)
            {
                bool found = false;
                for (int i = 0; i < Mathf.Min(limit, doorsA.Count); i++)
                    for (int j = 0; j < Mathf.Min(limit, doorsB.Count); j++)
                    {
                        if (limit > 2 && i < 2 && j < 2) continue;   // already tried

                        List<Vector2Int> path = FindPath(router, doorsA[i], doorsB[j], isPassable, throatFree);
                        if (path == null || (found && path.Count >= best.Path.Count)) continue;

                        best  = new Route(doorsA[i], doorsB[j], path);
                        found = true;
                    }
                if (found) return true;
            }
            return false;
        }

        // A slanted doorway's corridor leaves on the diagonal this many steps before it is routed.
        private const int ThroatSteps = 2;

        // A route between two doorways' outside tiles: each one's throat (Door.Throat), routed
        // between the throats' ends, which stays off the throats' other tiles. A throat that isn't
        // `throatFree` gives no route.
        private static List<Vector2Int> FindPath(CorridorRouter router, Door a, Door b,
            System.Func<Vector2Int, bool> isPassable, System.Func<Vector2Int, LevelRoom, bool> throatFree)
        {
            if (a.Throat.Count == 1 && b.Throat.Count == 1) return router.FindPath(a.Outside, b.Outside, isPassable);

            var throats = new HashSet<Vector2Int>();
            foreach (Door door in new[] { a, b })
                for (int i = 1; i < door.Throat.Count; i++)
                {
                    if (!throatFree(door.Throat[i], door.Room)) return null;
                    if (i < door.Throat.Count - 1) throats.Add(door.Throat[i]);
                }
            if (throats.Contains(a.ThroatEnd) || throats.Contains(b.ThroatEnd) || a.ThroatEnd == b.ThroatEnd) return null;

            List<Vector2Int> middle = router.FindPath(a.ThroatEnd, b.ThroatEnd, tile => isPassable(tile) && !throats.Contains(tile));
            if (middle == null) return null;
            var path = new List<Vector2Int>(a.Throat.Count + middle.Count + b.Throat.Count);
            for (int i = 0; i < a.Throat.Count - 1; i++) path.Add(a.Throat[i]);
            path.AddRange(middle);
            for (int i = b.Throat.Count - 2; i >= 0; i--) path.Add(b.Throat[i]);
            return path;
        }

        // The shortest route from any doorway, for a pair meant to touch, and the fallback when no
        // doorway on a side the rooms face can be joined: rooms packed together by direct
        // doors can wall in pockets of floor, and the doorway picked for a side may open into one
        // while another on the same side, or round the back, opens onto floor that goes round. Every
        // free doorway of each room is tried, the nearest to the other room first.
        private const int MaxDoorsAround = 12;
        // A pair meant to touch tries only its doorways nearest each other: the shortest route
        // leaves from among them, and every pair tried is a whole search.
        private const int NearestDoors = 4;

        private static bool TryRouteAround(CorridorRouter router, LevelRoom a, LevelRoom b, Dictionary<int, HashSet<Vector2Int>> usedDoors,
            System.Func<Vector2Int, bool> isPassable, System.Func<Vector2Int, LevelRoom, bool> throatFree, out Route best,
            int doorsEach = MaxDoorsAround)
        {
            best = default;
            bool found = false;
            foreach (Door doorA in EveryDoor(a, b, usedDoors[a.Node.Id], doorsEach))
                foreach (Door doorB in EveryDoor(b, a, usedDoors[b.Node.Id], doorsEach))
                {
                    List<Vector2Int> path = FindPath(router, doorA, doorB, isPassable, throatFree);
                    if (path == null || (found && path.Count >= best.Path.Count)) continue;

                    best  = new Route(doorA, doorB, path);
                    found = true;
                }
            return found;
        }

        private static List<Door> EveryDoor(LevelRoom room, LevelRoom other, HashSet<Vector2Int> used, int most) =>
            EveryDoor(room, other.Center, used, most);

        // The room's free doorways, nearest `toward` first.
        private static List<Door> EveryDoor(LevelRoom room, Vector2 toward, HashSet<Vector2Int> used, int most)
        {
            var doors = new List<Door>();
            foreach (DoorSocket socket in room.Footprint.Sockets)
                if (!IsNearUsed(socket.Outside, used))
                    doors.Add(new Door(room, socket));
            // Sockets come in a fixed order and the sort is deterministic, so a seed lays out the same.
            doors.Sort((x, y) => Vector2.Distance(x.Outside, toward).CompareTo(Vector2.Distance(y.Outside, toward)));
            if (doors.Count > most) doors.RemoveRange(most, doors.Count - most);
            return doors;
        }

        // One free doorway per side of `room`, the side facing `other` first.
        private static List<Door> DoorCandidates(LevelRoom room, LevelRoom other, HashSet<Vector2Int> used)
        {
            Vector2 toOther = other.Center - room.Center;
            Vector2Int primary = Mathf.Abs(toOther.x) >= Mathf.Abs(toOther.y)
                ? new Vector2Int(toOther.x >= 0f ? 1 : -1, 0)
                : new Vector2Int(0, toOther.y >= 0f ? 1 : -1);
            Vector2Int secondary = primary.x != 0
                ? new Vector2Int(0, toOther.y >= 0f ? 1 : -1)
                : new Vector2Int(toOther.x >= 0f ? 1 : -1, 0);

            var doors = new List<Door>(4);
            foreach (Vector2Int side in new[] { primary, secondary, -secondary, -primary })
                if (TryPickSocket(room, side, toOther, used, out Door door))
                    doors.Add(door);
            return doors;
        }

        // Of the free sockets facing `side`: the outermost first (the end of a T's arm, not
        // the notch beside it), then the one nearest the middle of that side, leaning toward
        // the other room.
        private static bool TryPickSocket(LevelRoom room, Vector2Int side, Vector2 toOther, HashSet<Vector2Int> used, out Door door)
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
                door = new Door(room, socket);
            }
            return bestScore > float.MinValue;
        }

        private static bool IsNearUsed(Vector2Int tile, HashSet<Vector2Int> used)
        {
            foreach (Vector2Int door in used)
                if (Mathf.Abs(door.x - tile.x) + Mathf.Abs(door.y - tile.y) < DoorSpacing) return true;
            return false;
        }

        private static void Reserve(IReadOnlyList<Vector2Int> path, HashSet<Vector2Int> reserved)
        {
            foreach (Vector2Int tile in path)
            {
                reserved.Add(tile);
                reserved.Add(tile + Vector2Int.up);
                reserved.Add(tile + Vector2Int.down);
                reserved.Add(tile + Vector2Int.left);
                reserved.Add(tile + Vector2Int.right);
            }
        }

        private static float Distance(LevelLayout layout, MapConnection connection) =>
            layout.Rooms.TryGetValue(connection.A, out LevelRoom a) && layout.Rooms.TryGetValue(connection.B, out LevelRoom b)
                ? Vector2.Distance(a.Center, b.Center)
                : float.MaxValue;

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

        private static string Describe(LevelRoom room) => $"{room.Node.Type} #{room.Node.Id}";
    }
}
