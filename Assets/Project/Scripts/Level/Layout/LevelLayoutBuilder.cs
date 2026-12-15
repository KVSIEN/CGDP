using System.Collections.Generic;
using UnityEngine;
using CGD.Algorithms;
using CGD.Core;
using CGD.Map;

namespace CGD.Level
{
    // Turns a MapGraph into a LevelLayout:
    //   1. RoomPlacer gives each node a room: cells, function, size and floor plan. Rooms joined
    //      by a direct door are fitted door to door (DirectRoomAligner), the links between decks
    //      that will climb through their lower room are chosen (ThroughHalls), then rooms joined by
    //      a hallway or stairs are drawn together so it is short (RoomCompactor), each upper room
    //      of a hall beside it.
    //   2. Each connection becomes a corridor from a door socket facing one room to one
    //      facing the other, routed around every room (CorridorPlan holds what they are routed
    //      against). One between decks climbs a stairwell (DeckLinkBuilder): up through a tall
    //      hall, a stair core inside its two rooms where they stand one over the other, or a shaft
    //      beside them with a corridor to each, its own or one it shares.
    //   3. With the doorways fixed, each room's structure (walkways, pillars, dividers) is
    //      planned by RoomStructurePlanner — for a faction's fight room, the best of a few
    //      tries at its priorities (RoomTraitFit) and its flank (RoomFlank), built up as far as
    //      the map director asks for the room's beat (MapDirector, BeatTuning).
    // Corridors keep a wall's width apart so two connections never merge into one — the
    // level has exactly the routes the graph has — but for links that share a stairwell,
    // between rooms no gate stands between. When that's impossible (crossing shortcuts)
    // the corridors cross and a warning says so.
    public class LevelLayoutBuilder
    {
        private readonly LevelBuildSettings _settings;
        private readonly int _lowestLevel;
        private readonly int _highestLevel;

        public LevelLayoutBuilder(LevelBuildSettings settings) : this(settings, settings.LowestLevel, settings.HighestLevel) { }

        // Rooms take floor levels from `lowestLevel` to `highestLevel`, however deep or high (one
        // room on its own, from the room generator); Any (RoomElevation.AnyLowest/AnyHighest) takes
        // the settings' own range.
        public LevelLayoutBuilder(LevelBuildSettings settings, int lowestLevel, int highestLevel)
        {
            _settings = settings;
            _lowestLevel  = RoomElevation.ResolveLowest(lowestLevel, settings.LowestLevel);
            _highestLevel = RoomElevation.ResolveHighest(highestLevel, settings.HighestLevel);
        }

        // `seed` varies the room shapes; the same seed and graph give the same layout.
        // `content` resolves the graph's faction indices; without it rooms have no faction.
        public LevelLayout Build(MapGraph graph, Vector2 nodeSpacing, Seed seed, MapContentSettings content = null)
        {
            LevelLayout layout = PlaceRooms(graph, nodeSpacing, seed, content);
            if (graph == null || graph.Nodes.Count == 0) return layout;

            var directLinks = new DirectRoomAligner(_settings.CellTiles).Align(graph, layout);
            ThroughHalls halls = ThroughHalls.Plan(graph, layout, _settings, seed.Derive("stairwells"));
            RoomCompactor.Compact(graph, layout, directLinks, halls);
            DeckClearance.LiftCeilings(layout, _settings);
            CastleKeeps.Plan(layout, directLinks, _settings.CurveSmoothing);
            BuildCorridors(graph, layout, directLinks, seed.Derive("stairwells"), halls);
            CastleKeeps.MarkTowers(layout);
            PlanOutlines(layout);
            var climbs = new CorridorClimbs(layout);
            PlanStructures(seed.Derive("structure"), graph, layout, climbs, new DeckClearance(layout, _settings, climbs, _highestLevel));
            LadderPlanner.Plan(layout, _settings.LadderChance, seed.Derive("ladders"));
            climbs.LayAll(layout);
            TagOutlineCorners(layout);
            BeatReview.ReviewStructures(graph, layout, _settings);
            layout.Windows.AddRange(RoomWindowPlanner.Plan(layout, _settings.WallGaps.RoomWindowChance, seed.Derive("room windows").Stream()));
            MarkHulls(layout);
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
                CastleKeeps.MarkFeet(room, layout);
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
                // Out in the streets a faction's additions (VOID's folds of corridor) belong indoors.
                IReadOnlyList<RoomStructureRule> additions = room.Outdoors ? null : design?.Additions;
                RoomStructure structure = planner.Plan(room, layout.Doorways, RoomTraitFit.Try(seed, attempt).Stream(), design?.Structure, additions,
                                                      breachDivider, strength, lowestLevel, highestLevel, budget, elevation, anchors, target, entranceClimb,
                                                      new FactionStyle(design, strength, room.Form));
                if (tries == 1) return structure;

                int miss = RoomTraitFit.Miss(RoomTraitMeasure.Measure(structure, System.Array.Empty<PlannedProp>(), isovist), design.Priorities,
                                             countProps: false) + RoomFlank.Miss(structure);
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

        // Marks each room's walls that have no floor behind them on its deck (no room, corridor or
        // stairwell, nor a window through to the next room), so what implies a way beyond (a
        // service door) goes where nothing is seen past it; and the walls a room shares with another
        // standing wall to wall, which stand half on its floor (RoomStructure.IsSharedWall).
        private static void MarkHulls(LevelLayout layout)
        {
            var windows = new HashSet<(int deck, Vector2Int slot)>();
            foreach (RoomWindow window in layout.Windows) windows.Add((window.A.Deck, window.Slot));

            foreach (LevelRoom room in layout.Rooms.Values)
            {
                RoomStructure structure = room.Structure;
                if (structure == null) continue;
                foreach (Vector2Int tile in structure.Footprint.Tiles)
                    foreach (Vector2Int side in GridNeighbours.Four)
                    {
                        Vector2Int beyond = tile + side;
                        if (!layout.IsWalkable(room.Deck, beyond) && !windows.Contains((room.Deck, beyond)))
                            structure.MarkHull(tile, side);
                        else if (layout.RoomAt(room.Deck, beyond) is { } other && other != room)
                            structure.MarkSharedWall(tile, side);
                    }
            }
        }

        // --- Corridors -------------------------------------------------------------------

        // Direct doors first, then every other connection, shortest first: on one deck a routed
        // hallway, between decks whatever DeckLinkBuilder finds fits.
        private void BuildCorridors(MapGraph graph, LevelLayout layout, Dictionary<MapConnection, DirectLink> directLinks, Seed stairwellSeed,
                                    ThroughHalls halls)
        {
            var plan = new CorridorPlan(graph, layout, _settings);
            var deckLinks = new DeckLinkBuilder(_settings, plan, graph, stairwellSeed, halls);

            // Direct doors first: they claim their doorways before any hallway is routed past.
            foreach (var (connection, link) in directLinks)
            {
                LevelRoom a = layout.Rooms[connection.A], b = layout.Rooms[connection.B];
                plan.UseDoor(a, link.OutsideA);
                plan.UseDoor(b, link.OutsideB);

                // Rooms wall to wall have no corridor: the doorway opens straight into the other room.
                if (!link.SharesWall)
                {
                    plan.Reserve(link.Tiles, a.Deck);
                    layout.AddCorridor(connection, a.Deck, link.Tiles);
                }
                bool threshold = layout.AreaJoinedBy(connection) != null;
                plan.AddDoorways(connection, a, link.InsideA, link.OutsideA, b, link.InsideB, link.OutsideB,
                                 threshold: threshold, sharedWall: link.SharesWall);
                // Inside an area the link opens along the rooms' shared wall (AreaThresholds).
                if (threshold) AreaThresholds.Open(plan, connection, link, a, b, _settings.Areas.ThresholdTiles);
            }

            // Short connections first: they have the fewest ways around each other.
            var connections = new List<MapConnection>(graph.Connections);
            connections.Sort((x, y) => Distance(layout, x).CompareTo(Distance(layout, y)));

            foreach (MapConnection connection in connections)
            {
                if (directLinks.ContainsKey(connection)) continue;
                if (!layout.Rooms.TryGetValue(connection.A, out LevelRoom a) ||
                    !layout.Rooms.TryGetValue(connection.B, out LevelRoom b)) continue;

                if (a.Deck != b.Deck) deckLinks.Build(connection, a, b);
                else BuildHallway(plan, connection, a, b);
            }
        }

        // A corridor between two rooms on one deck, from a door socket facing one to one facing the
        // other, routed around every room and kept off every other corridor where it can be.
        private void BuildHallway(CorridorPlan plan, MapConnection connection, LevelRoom a, LevelRoom b)
        {
            LevelLayout layout = plan.Layout;
            HashSet<Vector2Int> blocked = plan.BlockedOn(a.Deck), reserved = plan.ReservedOn(a.Deck);
            List<CorridorDoor> doorsA = plan.DoorCandidates(a, b);
            List<CorridorDoor> doorsB = plan.DoorCandidates(b, a);
            if (doorsA.Count == 0 || doorsB.Count == 0)
            {
                layout.Warnings.Add($"No free doorway for the connection {Describe(a)} – {Describe(b)}.");
                return;
            }

            System.Func<Vector2Int, bool> clear    = t => !blocked.Contains(t) && !reserved.Contains(t);
            System.Func<Vector2Int, bool> crossing = t => !blocked.Contains(t);
            // A slanted doorway's throat (CorridorDoor.Throat) passes inside the ring kept round its own
            // room, so it is let through there, but only clear of every other room and corridor.
            // Without bend chamfers a throat would be walled as a staircase, so slanted doorways go unused.
            System.Func<Vector2Int, LevelRoom, bool> throatFree = (t, own) =>
                _settings.ChamferCorridorBends && !reserved.Contains(t) && ClearOfRooms(layout, t, own);
            CorridorRouter router = plan.Router;
            // A pair meant to touch that couldn't be put together takes the shortest route
            // from any of its doorways; other links keep to the sides facing each other.
            if (!(layout.JoinsDirectly(connection) && TryRouteAround(plan, a, b, clear, throatFree, out Route route, NearestDoors))
                && !TryRoute(router, doorsA, doorsB, clear, throatFree, out route)
                && !TryRouteAround(plan, a, b, clear, throatFree, out route))
            {
                if (!TryRoute(router, doorsA, doorsB, crossing, throatFree, out route) && !TryRouteAround(plan, a, b, crossing, throatFree, out route))
                {
                    layout.Warnings.Add($"No corridor route between {Describe(a)} and {Describe(b)}.");
                    return;
                }
                layout.Warnings.Add($"The corridor {Describe(a)} – {Describe(b)} crosses another corridor.");
            }

            plan.UseDoor(a, route.A.Outside);
            plan.UseDoor(b, route.B.Outside);
            // A cut never crosses another corridor, even on a route that had to.
            List<Vector2Int> path = CorridorCorners.Cut(route.Path, _settings.DiagonalCorridorSteps, clear);
            plan.Reserve(path, a.Deck);
            layout.AddCorridor(connection, a.Deck, path);
            plan.AddDoorways(connection, route.A, route.B);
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

        private readonly struct Route
        {
            public Route(CorridorDoor a, CorridorDoor b, List<Vector2Int> path) { A = a; B = b; Path = path; }
            public CorridorDoor A { get; }
            public CorridorDoor B { get; }
            public List<Vector2Int> Path { get; }
        }

        // Tries the doorway pairs from the facing sides first and keeps the shortest route;
        // only when none of those connect are the rooms' other sides tried. Picking a
        // doorway blindly can send a corridor the long way round the whole map, walling in
        // rooms that later corridors then have to cross into.
        private static bool TryRoute(CorridorRouter router, List<CorridorDoor> doorsA, List<CorridorDoor> doorsB,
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

        // A route between two doorways' outside tiles: each one's throat (CorridorDoor.Throat), routed
        // between the throats' ends, which stays off the throats' other tiles. A throat that isn't
        // `throatFree` gives no route.
        private static List<Vector2Int> FindPath(CorridorRouter router, CorridorDoor a, CorridorDoor b,
            System.Func<Vector2Int, bool> isPassable, System.Func<Vector2Int, LevelRoom, bool> throatFree)
        {
            if (a.Straight && b.Straight) return router.FindPath(a.Outside, b.Outside, isPassable);

            var throats = new HashSet<Vector2Int>();
            foreach (CorridorDoor door in new[] { a, b })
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
        // A pair meant to touch tries only its doorways nearest each other: the shortest route
        // leaves from among them, and every pair tried is a whole search.
        private const int NearestDoors = 4;

        private static bool TryRouteAround(CorridorPlan plan, LevelRoom a, LevelRoom b,
            System.Func<Vector2Int, bool> isPassable, System.Func<Vector2Int, LevelRoom, bool> throatFree, out Route best,
            int doorsEach = CorridorPlan.MaxDoorsAround)
        {
            best = default;
            bool found = false;
            foreach (CorridorDoor doorA in plan.EveryDoor(a, b, doorsEach))
                foreach (CorridorDoor doorB in plan.EveryDoor(b, a, doorsEach))
                {
                    List<Vector2Int> path = FindPath(plan.Router, doorA, doorB, isPassable, throatFree);
                    if (path == null || (found && path.Count >= best.Path.Count)) continue;

                    best  = new Route(doorA, doorB, path);
                    found = true;
                }
            return found;
        }

        private static float Distance(LevelLayout layout, MapConnection connection) =>
            layout.Rooms.TryGetValue(connection.A, out LevelRoom a) && layout.Rooms.TryGetValue(connection.B, out LevelRoom b)
                ? Vector2.Distance(a.Center, b.Center)
                : float.MaxValue;

        private static string Describe(LevelRoom room) => CorridorPlan.Describe(room);
    }
}
