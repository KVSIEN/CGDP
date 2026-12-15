using System.Collections.Generic;
using CGD.Algorithms;
using UnityEngine;
using CGD.Core;

namespace CGD.Level
{
    // Lays out one room's structure once its doorways are known: tags the edge, corner,
    // centre and doorway tiles, notes where the entrances are, reserves a walkway from every
    // doorway to the centre, runs the room function's structure rules (its layout's, where the
    // layout brings some; the faction's where neither has any) and then the faction's
    // additions, its entrance barriers, dead ends and loop, tops up a room that is still mostly flat
    // (ElevationBudget, leaning as the faction does), then works out the zones their inner
    // walls make. A Breach room left in one piece gets the breach faction's divider. A room built
    // outdoors in its world (LevelRoom.Outdoors) runs its world's streets instead, which give its
    // place a building of its own (IPlaceHost), round a pocket of the sibling world when it has one
    // (LevelRoom.Pocket, WorldPocketBuilder), and then the one spot where the ship shows through
    // (WorldForm › Ship Moment).
    // Then the room's flow from the doorway a player arrives by (RoomFlowPlanner), and last the
    // windows and crawlspaces cut through its full-height inner walls (WallGapPlanner).
    // A landmark room brings its own interior: its furniture tiles are marked instead.
    public class RoomStructurePlanner
    {
        private readonly WallGapSettings _wallGaps;

        // `wallGaps`: how many windows and crawlspaces to cut (null = none).
        public RoomStructurePlanner(WallGapSettings wallGaps = null) => _wallGaps = wallGaps;

        // `factionRules`: the building style of the room's faction, applied only where the room's
        // function brings no structure of its own, so a restaurant keeps its kitchen wall.
        // `factionAdditions`: applied to every room the faction holds, after either.
        // `breachDivider`: a Breach room's dividing wall, built only when nothing else has
        // already split the room into zones, so the two factions each get a side.
        // `additionChance`: how likely each addition is to be built (a frontier room's thinner
        // style, TerritoryDepth); at 1 every one is, with no random draw.
        // `lowestLevel`, `highestLevel`: the floor levels elevation rules may raise or sink the
        // room to (RoomElevation); both 0 keeps every room flat.
        // `budget`: structure added to a room still short of its weighted structure score after all of that (StructureBudget),
        // asked for as `target` says (the map director's, by the room's beat), never closing the
        // way round a room that had one (RoomFlank).
        // `elevation`: floor levels added after that to a room with too little of them (ElevationBudget),
        // as long as `anchors`, the room's required pieces, still fit (RoomAnchorFit).
        // Neither budget touches a room whose layout is one open floor (RoomLayout.OpenFloor).
        // `entranceClimb`: how many levels the floor in front of each of the room's doorways may be
        // raised by (RaisableEntrance), as far as its corridor climbs; null or 0 keeps it on level 0.
        // `style`: the holding faction's leanings at the room's strength (FactionLeanings): a barrier
        // inside its doorways, dead ends against its walls and a loop by its main lane after the
        // additions, and which way the elevation budget leans the floor. The default (no design)
        // leans nowhere and builds none of them.
        public RoomStructure Plan(LevelRoom room, IReadOnlyList<LevelDoorway> doorways, RandomStream random,
                                  IReadOnlyList<RoomStructureRule> factionRules = null,
                                  IReadOnlyList<RoomStructureRule> factionAdditions = null,
                                  RoomStructureRule breachDivider = null, float additionChance = 1f,
                                  int lowestLevel = 0, int highestLevel = 0, StructureBudget budget = null,
                                  ElevationBudget elevation = null, IReadOnlyList<RoomPropPlacement> anchors = null,
                                  StructureTarget target = default, System.Func<LevelDoorway, int> entranceClimb = null,
                                  FactionStyle style = default)
        {
            var entrances = new List<Vector2Int>();
            foreach (LevelDoorway doorway in doorways)
                if (doorway.Room == room && !doorway.OpensOnDeckAbove) entrances.Add(doorway.RoomTile);

            RoomStructure structure = Prepare(room.Footprint, room.WallHeight, entrances);
            Vector2Int? arrival = RoomFlowPlanner.ArrivalOf(room, doorways);
            // Known before the rules run: a stage turns to face the way in, a chevron points at it
            // and the first flight onto raised floor is one seen from it. The bands come after (Mark).
            if (arrival.HasValue) structure.SetArrival(arrival.Value);
            structure.AllowLevels(lowestLevel, highestLevel);
            if (entranceClimb != null)
                foreach (LevelDoorway doorway in doorways)
                    if (doorway.Room == room && !doorway.OpensOnDeckAbove) structure.AllowRaisedEntrance(doorway.RoomTile, doorway.Outward, entranceClimb(doorway));
            // A doorway a deck up the wall opens onto its gallery, laid before anything can stand in its way.
            foreach (LevelDoorway doorway in doorways)
                if (doorway.Room == room && doorway.OpensOnDeckAbove && doorway.EntranceGallery != null)
                    structure.TryAddGallery(doorway.EntranceGallery, entrance: true);
            // The floor a chamfered or curved wall cuts off, before anything is planned on it.
            if (room.Outline != null)
            {
                foreach (Vector2Int tile in room.Outline.CutTiles) structure.Tag(tile, RoomTileTags.Structure);
                structure.SetOutline(room.Outline.Segments);
            }
            if (room.Landmark != null)
                TagLandmark(structure, room);
            else
            {
                IReadOnlyList<RoomStructureRule> rules = HasRules(room.StructureRules) ? room.StructureRules : factionRules;
                // A room built outdoors in its world: the world's rules give its place a site of its own
                // (a town square is already streets, not a building in them).
                bool hosts = room.Outdoors && room.Function != null && !room.Function.IsTown;
                HostedPlace? host = hosts ? new HostedPlace(room.Function, room.RoomLayout) : null;
                // With a pocket of its world's sibling standing in it, built round that (WorldPocketBuilder).
                if (room.Outdoors && room.Pocket != null)
                    structure = WorldPocketBuilder.Build(structure, room.Pocket, random, (outside, draws) => Apply(rules, outside, draws, host: host));
                else Apply(rules, structure, random, host: host);
                // Its world's ship moment against its outer wall, before anything else takes that wall,
                // from a stream of its own so the rest of the room draws as it would without it.
                if (room.Outdoors) room.Form?.ShipMoment?.TryPlace(structure, random.Fork("ship moment"));
                Apply(factionAdditions, structure, random, additionChance);
                FortifyEntrances(structure, random, style);
                CarveDeadEnds(structure, random, style);
                // Last of the leanings, so the way round it is judged with the rest standing.
                AddLoop(structure, random, style);
                // Columns crowded by a wall step away (or go) before the budget judges the room, so
                // it makes up for any that went, and again after, for walls the budget put up.
                structure.MovePillarsOffWalls();
                bool openFloor = room.RoomLayout != null && room.RoomLayout.OpenFloor;
                if (!openFloor && budget != null && budget.Needs(structure, target))
                    structure = budget.Apply(structure, random, target, KeepsFlank(structure, arrival));
                structure.MovePillarsOffWalls();
                if (!openFloor && elevation != null && elevation.Needs(structure))
                    structure = AddLevels(elevation, structure, room, random, anchors, style.ElevationLean);
            }

            structure.AssignZones();
            if (room.Landmark == null && breachDivider != null && structure.ZoneCount < 2)
            {
                breachDivider.Apply(structure, random);
                structure.AssignZones();
            }

            if (arrival.HasValue) RoomFlowPlanner.Mark(structure, arrival.Value);
            if (room.Landmark == null) WallGapPlanner.Apply(structure, _wallGaps, random);
            TagBetweenPillars(structure);
            return structure;
        }

        // Most tiles of open floor between two columns standing in a row or a column of the room.
        private const int MaxPillarGap = 3;

        // Tags BetweenPillars the open floor on one level running straight from one free-standing
        // column to the next, at most MaxPillarGap tiles apart: the gaps of a colonnade, where a
        // planter makes cover without closing the way through. No draws.
        private static void TagBetweenPillars(RoomStructure structure)
        {
            var columns = new HashSet<Vector2Int>();
            foreach (StructurePillar pillar in structure.Pillars)
                if (pillar.FreeStanding && !pillar.Block)
                    columns.Add(new Vector2Int(Mathf.FloorToInt(pillar.Position.x), Mathf.FloorToInt(pillar.Position.y)));

            foreach (Vector2Int column in columns)
                foreach (Vector2Int way in new[] { Vector2Int.right, Vector2Int.up })
                {
                    int gap = 0;
                    for (Vector2Int tile = column + way; gap <= MaxPillarGap; tile += way, gap++)
                    {
                        if (columns.Contains(tile))
                        {
                            if (gap > 0)
                                for (int i = 1; i <= gap; i++) structure.Tag(column + way * i, RoomTileTags.BetweenPillars);
                            break;
                        }
                        if (!structure.IsOpen(tile) || structure.LevelOf(tile) != structure.LevelOf(column)) break;
                    }
                }
        }

        // A budget addition may not close the way round a room that has one; a room without a
        // way in, or already without a way round, takes any.
        private static System.Predicate<RoomStructure> KeepsFlank(RoomStructure structure, Vector2Int? arrival)
        {
            if (!arrival.HasValue || structure.Footprint.Count < RoomFlank.MinFloorTiles) return null;
            Vector2Int from = arrival.Value;
            return RoomFlowPlanner.KeepsFlank(structure, from) ? trial => RoomFlowPlanner.KeepsFlank(trial, from) : null;
        }

        // The faction's barrier inside as many of the doorways as its fortification asks, drawn
        // from a stream of its own so nothing else in the room moves.
        private static void FortifyEntrances(RoomStructure structure, RandomStream random, FactionStyle style)
        {
            EntranceBarrierStructureRule barrier = style.EntranceBarrier;
            float share = style.FortifiedShare;
            if (barrier != null && share > 0f) barrier.Fortify(structure, random.Fork("entrance barriers"), share);
        }

        // The faction's dead ends, as many as its dead-ends leaning asks, from their own stream.
        private static void CarveDeadEnds(RoomStructure structure, RandomStream random, FactionStyle style)
        {
            DeadEndStructureRule deadEnd = style.DeadEnd;
            float share = style.DeadEndShare;
            if (deadEnd != null && share > 0f) deadEnd.Carve(structure, random.Fork("dead ends"), share);
        }

        // The faction's loop, in as many rooms as its loops leaning asks, from its own stream.
        private static void AddLoop(RoomStructure structure, RandomStream random, FactionStyle style)
        {
            LoopStructureRule loop = style.Loop;
            if (loop == null || style.LoopShare <= 0f) return;
            RandomStream loops = random.Fork("loops");
            if (loops.Chance(style.LoopShare)) loop.TryLoop(structure, loops);
        }

        private static RoomStructure AddLevels(ElevationBudget elevation, RoomStructure structure, LevelRoom room, RandomStream random,
                                               IReadOnlyList<RoomPropPlacement> anchors, ElevationLean lean)
        {
            if (anchors == null || anchors.Count == 0) return elevation.Apply(structure, random, lean: lean);

            int fit = RoomAnchorFit.Of(structure, room.Anchor, anchors);
            return elevation.Apply(structure, random, trial => RoomAnchorFit.Of(trial, room.Anchor, anchors) >= fit, lean);
        }

        // `host`: a place to build as a site of the first rule that can host it (IPlaceHost.CanHost).
        private static void Apply(IReadOnlyList<RoomStructureRule> rules, RoomStructure structure, RandomStream random, float chance = 1f,
                                  HostedPlace? host = null)
        {
            if (rules == null) return;
            foreach (RoomStructureRule rule in rules)
            {
                if (rule == null || (chance < 1f && !random.Chance(chance))) continue;
                if (host.HasValue && rule is IPlaceHost { CanHost: true } hosting)
                {
                    hosting.Apply(structure, random, host.Value);
                    host = null;
                }
                else rule.Apply(structure, random);
            }
        }

        private static bool HasRules(IReadOnlyList<RoomStructureRule> rules)
        {
            foreach (RoomStructureRule rule in rules)
                if (rule != null) return true;
            return false;
        }

        // A bare room: its walls, centre, entrances and the walkways between them tagged, before
        // any structure rule has run. `entrances` are the floor tiles inside the doorways.
        public RoomStructure Prepare(RoomFootprint footprint, float wallHeight, IReadOnlyList<Vector2Int> entrances)
        {
            var structure = new RoomStructure(footprint, wallHeight);
            PrepareTags(structure, entrances);
            return structure;
        }

        // Tags a bare structure's walls, centre, entrances and the walkways between them, as
        // Prepare does: also for a part of a room built on its own (WorldPocketBuilder).
        public static void PrepareTags(RoomStructure structure, IReadOnlyList<Vector2Int> entrances)
        {
            RoomFootprint footprint = structure.Footprint;
            Vector2Int centre = new(Mathf.FloorToInt(footprint.Anchor.x), Mathf.FloorToInt(footprint.Anchor.y));

            TagWalls(structure);
            TagCentre(structure, footprint.Anchor);
            foreach (Vector2Int entrance in entrances)
            {
                structure.AddEntrance(entrance);
                TagNearDoor(structure, entrance);
                TagWalkway(structure, entrance, centre);
            }
        }

        private static void TagLandmark(RoomStructure structure, LevelRoom room)
        {
            Vector2Int origin = room.Footprint.Bounds.min;
            foreach (Vector2Int local in room.Landmark.OccupiedTiles)
            {
                Vector2Int tile = origin + LandmarkTurn.Tile(local, room.Landmark.SizeTiles, room.LandmarkTurns);
                if (room.Footprint.Contains(tile)) structure.Tag(tile, RoomTileTags.Structure);
            }
        }

        private static void TagWalls(RoomStructure structure)
        {
            RoomFootprint footprint = structure.Footprint;
            foreach (Vector2Int tile in footprint.Tiles)
            {
                bool horizontalWall = !footprint.Contains(tile + Vector2Int.left) || !footprint.Contains(tile + Vector2Int.right);
                bool verticalWall   = !footprint.Contains(tile + Vector2Int.up)   || !footprint.Contains(tile + Vector2Int.down);
                if (!footprint.IsInterior(tile, 1)) structure.Tag(tile, RoomTileTags.Edge);
                if (horizontalWall && verticalWall) structure.Tag(tile, RoomTileTags.Corner);
            }
        }

        // Same reach as the populator always kept clear around the centrepiece.
        private static void TagCentre(RoomStructure structure, Vector2 anchor)
        {
            foreach (Vector2Int tile in structure.Footprint.Tiles)
                if (Vector2.Distance(tile + Vector2.one * 0.5f, anchor) < 1.5f)
                    structure.Tag(tile, RoomTileTags.Centre);
        }

        private static void TagNearDoor(RoomStructure structure, Vector2Int doorTile)
        {
            foreach (Vector2Int tile in structure.Footprint.Tiles)
                if (Mathf.Abs(tile.x - doorTile.x) + Mathf.Abs(tile.y - doorTile.y) <= 2)
                    structure.Tag(tile, RoomTileTags.NearDoor);
        }

        // Shortest route over the floor (breadth-first), preferring to keep going straight.
        private static void TagWalkway(RoomStructure structure, Vector2Int from, Vector2Int to)
        {
            RoomFootprint footprint = structure.Footprint;
            if (!footprint.Contains(to)) return;

            var cameFrom = new Dictionary<Vector2Int, Vector2Int> { [from] = from };
            var open = new Queue<Vector2Int>();
            open.Enqueue(from);
            while (open.Count > 0 && !cameFrom.ContainsKey(to))
            {
                Vector2Int tile = open.Dequeue();
                Vector2Int heading = tile - cameFrom[tile];
                if (heading != Vector2Int.zero) TryStep(tile, heading);
                foreach (Vector2Int side in GridNeighbours.Four) TryStep(tile, side);

                void TryStep(Vector2Int current, Vector2Int dir)
                {
                    Vector2Int next = current + dir;
                    if (!footprint.Contains(next) || cameFrom.ContainsKey(next)) return;
                    cameFrom[next] = current;
                    open.Enqueue(next);
                }
            }

            if (!cameFrom.ContainsKey(to)) return;
            for (Vector2Int tile = to; ; tile = cameFrom[tile])
            {
                structure.Tag(tile, RoomTileTags.Walkway);
                if (tile == from) break;
            }
        }
    }
}
