using System.Collections.Generic;
using UnityEngine;
using CGD.Core;

namespace CGD.Level
{
    // Plans what a room is furnished with, most important first, as each placement takes floor
    // the next can't have: what a player comes for (offerings and fixtures, and the supplies the map director
    // puts down for the room's beat), the function's furniture (its
    // layout's set pieces first), then
    // its side's dressing (a crew room's staff door), a fight room's foothold just inside the way
    // in, the room type's cover and clutter (and its
    // extra dressing), then the faction's own pieces — in a Breach room split into zones, each
    // side by its own faction — the gaps' fill, and last a fight room's stealth dressing on the
    // open stretches its sneak route still has (RoomStealthRoute). The side's design scales the faction's
    // fill share and prop counts. A pavilion standing in the room (an annex: a restroom hut, a
    // kiosk) is furnished by its own place alone; everything else goes on the floor round it.
    // A hand-built landmark keeps its own interior. A fight room a faction design holds is
    // furnished the way that design's priorities ask (RoomTraitFit): from several seeds, each
    // refined by moving its loose cover about (RoomPlanRefiner), keeping the closest fit; a lost
    // flank or a sneak route with a long open stretch counts against a try. In every fight room
    // the way round its structure left (RoomFlank.Reserve) is kept clear of props.
    //
    // Pure planning — nothing is spawned — so the level (RoomPopulator) and the editor's room
    // previews get exactly the same props from the same seed. Planning claims the room's floor
    // (RoomTileTags.Prop), so each room is furnished once.
    public class RoomFurnisher
    {
        // However crowded a faction and a side make a room, props leave most of it walkable.
        private const float MaxFillShare = 0.8f;

        private readonly LevelBuildSettings _settings;
        private readonly Seed _seed;

        // `seed`: the level's contents seed; each room furnishes from its own layer of it, so
        // what one room gets doesn't depend on the others.
        public RoomFurnisher(LevelBuildSettings settings, Seed seed)
        {
            _settings = settings;
            _seed     = seed;
        }

        // The pieces a room can't do without, in the order they are furnished: its offerings and
        // the required placements of its function and its side. The structure planner keeps floor
        // levels from crowding them out.
        public static List<RoomPropPlacement> AnchorsOf(LevelBuildSettings settings, LevelRoom room)
        {
            var anchors = new List<RoomPropPlacement>();
            RoomContentRule rule = settings.RuleFor(room.Node.Type);
            if (rule != null && rule.Offerings.Length > 0) anchors.Add(RoomPropPlacement.Nook(rule.Offerings));
            foreach (GameObject[] fixture in FixturesOf(rule)) anchors.Add(RoomPropPlacement.Nook(fixture));
            BeatTuning beat = settings.TuningFor(room);
            if (beat.HasSupplies) anchors.Add(RoomPropPlacement.Nook(Supplies(beat)));
            if (room.Landmark != null) return anchors;

            AddRequired(anchors, room.FunctionProps);
            ShipSideDesign side = settings.DesignFor(room.Side);
            if (side != null && side.Dressing != null) AddRequired(anchors, side.Dressing.Props);
            return anchors;
        }

        // Each of a room type's fixtures as a nook of its own, so every one is placed.
        private static IEnumerable<GameObject[]> FixturesOf(RoomContentRule rule)
        {
            if (rule == null) yield break;
            foreach (GameObject fixture in rule.Fixtures)
                if (fixture != null) yield return new[] { fixture };
        }

        private static GameObject[] Supplies(BeatTuning beat) => new List<GameObject>(beat.Supplies).FindAll(s => s != null).ToArray();

        private static void AddRequired(List<RoomPropPlacement> anchors, IEnumerable<RoomPropPlacement> placements)
        {
            if (placements == null) return;
            foreach (RoomPropPlacement placement in placements)
                if (placement != null && placement.Required) anchors.Add(placement);
        }

        public RoomFurnishing Furnish(LevelRoom room)
        {
            if (room.Structure == null) return RoomFurnishing.Empty;

            RoomContentRule rule = _settings.RuleFor(room.Node.Type);
            FactionStyle style = _settings.StyleFor(room);
            Seed seed = _seed.Derive("props").Derive(room.Node.Id);
            // Decided once for the room, so every try dresses it the same way; a core room draws nothing.
            bool swaps = style.IsFull || style.Shows(seed.Derive("territory").Stream());
            if (RoomTraitFit.IsFightRoom(rule) && room.Landmark == null) RoomFlank.Reserve(room.Structure);
            int tries = RoomTraitFit.TriesFor(room, rule, style.Design, _settings);
            if (tries <= 1)
            {
                RoomPropPlanner only = Plan(room, room.Structure, rule, style, swaps, seed);
                return new RoomFurnishing(only.Planned, only.Outcomes);
            }

            // Each try furnishes its own copy of the room, then moves its loose cover about for as
            // long as that brings it closer; the best one's floor becomes the room's, so the
            // winner is never furnished twice. A try that fits straight away is left as it is.
            RoomStructure bestFloor = null;
            RoomPropPlanner best = null;
            int bestAttempt = 0, bestMoves = 0;
            float bestCost = float.MaxValue;
            for (int attempt = 0; attempt < tries && bestCost > 0f; attempt++)
            {
                Seed attemptSeed = RoomTraitFit.Try(seed, attempt);
                RoomStructure trial = room.Structure.Copy();
                RoomPropPlanner planner = Plan(room, trial, rule, style, swaps, attemptSeed);
                RefineResult refined = RoomPlanRefiner.Refine(planner, () => Cost(planner, trial, style.Design),
                                                              RoomTraitFit.Refinement(attemptSeed), _settings.RefineSteps);
                if (refined.Cost >= bestCost) continue;
                bestFloor   = trial;
                best        = planner;
                bestAttempt = attempt;
                bestMoves   = refined.Moves;
                bestCost    = refined.Cost;
            }

            room.Structure.TakeFloorFrom(bestFloor);
            return new RoomFurnishing(best.Planned, best.Outcomes, bestAttempt, tries, bestMoves);
        }

        // How far a furnished room is from its faction's priorities (0 = fits). Furniture can
        // close a flank the structure left open, so a lost flank counts as one level off, and so
        // does a sneak route with an open stretch too long to dash across.
        private static float Cost(RoomPropPlanner planner, RoomStructure furnished, FactionDesign design) =>
            RoomTraitFit.Gap(planner.Traits, design.Priorities, countHazards: design.Hazards != null) + RoomFlank.Miss(furnished)
            + RoomStealthRoute.Miss(furnished, RoomTraitMeasure.ConcealedFloor(furnished, planner.Planned));

        // `style`: the holder's design at the room's strength. `swaps`: whether the room type's
        // cover comes in the holder's own pieces.
        private RoomPropPlanner Plan(LevelRoom room, RoomStructure structure, RoomContentRule rule, FactionStyle style, bool swaps, Seed seed)
        {
            float concealment = RoomTraitFit.Steers(rule, style.Design)
                ? style.ConcealmentScale(style.Design.Priorities.Of(RoomTrait.Concealment)) : 1f;
            ShipSideDesign side = _settings.DesignFor(room.Side);
            float fillShare = style.FillShare * (side != null ? side.FillShareScale : 1f);
            float propScale = style.PropScale * (side != null ? side.PropScale : 1f);
            var planner = new RoomPropPlanner(structure, room.Anchor, seed.Stream(), Mathf.Min(fillShare, MaxFillShare), propScale, concealment,
                                              _settings.IsovistFor);
            // Huts and kiosks standing in the room hold only their own furniture.
            ICollection<int> floor = structure.ZonesOutsideAnnexes();
            if (rule != null && rule.Offerings.Length > 0) planner.Add(RoomPropPlacement.Nook(rule.Offerings), zones: floor);
            foreach (GameObject[] fixture in FixturesOf(rule)) planner.Add(RoomPropPlacement.Nook(fixture), zones: floor);
            BeatTuning beat = _settings.TuningFor(room);
            if (beat.HasSupplies) planner.Add(RoomPropPlacement.Nook(Supplies(beat)), zones: floor);
            if (room.Landmark == null)
            {
                // A building's or a town's rooms are furnished by their own places; the place's own
                // props would land in a hall or a street. Round annexes the room is still its place.
                // Out in its world's outside the place has a site of its own (a building, a shopfront),
                // furnished there; where no site could hold it, it is furnished over the open floor.
                if (room.Outdoors)
                {
                    if (!HasSiteFor(structure, room.Function)) planner.Add(room.FunctionProps, zones: OpenAirZones(structure, OutsidePockets(structure, floor)));
                }
                else if (structure.Spaces.Count == 0 || floor != null) planner.Add(room.FunctionProps, zones: floor);
                AddSpaces(planner, structure);
                if (side != null && side.Dressing != null) planner.Add(side.Dressing.Props, zones: floor);
                AddFoothold(planner, room, structure, rule, style, swaps, floor);
                AddRoomTypeDressing(planner, room, structure, rule, style, swaps, floor);
                AddHazards(planner, room, structure, rule, style, floor);
                if (_settings.GapDressing != null) planner.Add(_settings.GapDressing.Props, zones: floor);
                AddStealth(planner, room, structure, rule, style, swaps, floor);
            }
            return planner;
        }

        // The rooms of a building and the streets round it each get their own place's furniture,
        // in their own zone only: a hospital's ward gets beds, its storeroom shelves. A room with
        // a layout gets that arrangement's set pieces too (a surgery's tables).
        private static void AddSpaces(RoomPropPlanner planner, RoomStructure structure)
        {
            foreach (StructureSpace space in structure.Spaces)
            {
                if (space.Function == null) continue;

                var zone = new[] { structure.ZoneOf(space.Tile) };
                foreach (RoomPropPlacement placement in space.Function.PropsWith(space.Layout))
                    planner.Add(placement?.ForSingleZone(), zones: zone);
            }
        }

        // A fight room's threshold gets a piece of cover before the room type's cover takes the
        // floor, so the way in is a foothold to read the room from, not open ground. It comes in
        // the pieces of whoever holds that side: in a Breach room split into zones whose way in
        // is on the breach side, the breaching faction's, as the rest of that side's cover is.
        private void AddFoothold(RoomPropPlanner planner, LevelRoom room, RoomStructure structure, RoomContentRule rule,
                                 FactionStyle style, bool swaps, ICollection<int> floor)
        {
            RoomDressing foothold = _settings.FootholdDressing;
            if (foothold == null || !structure.Arrival.HasValue || !RoomTraitFit.IsFightRoom(rule)) return;

            BreachSplit split = room.BreachFaction != null ? BreachSplit.Of(structure, room.BreachEntrances) : null;
            if (split != null && split.IsBreachZone(structure.ZoneOf(structure.Arrival.Value)))
            {
                planner.Add(Dressed(_settings.DesignFor(room.BreachFaction), foothold).Props, zones: Within(split.Zones(breachSide: true), floor));
                return;
            }
            planner.Add(Dressed(swaps ? style.Design : null, foothold).Props, zones: Within(split?.Zones(breachSide: false), floor));
        }

        // A fight room's hazards: the holder's on its side, scaled by its Hazards priority and the
        // room's strength, and in a split Breach room the breaching faction's on its side, at full.
        private void AddHazards(RoomPropPlanner planner, LevelRoom room, RoomStructure structure, RoomContentRule rule,
                                FactionStyle style, ICollection<int> floor)
        {
            if (!RoomTraitFit.IsFightRoom(rule)) return;

            BreachSplit split = room.BreachFaction != null ? BreachSplit.Of(structure, room.BreachEntrances) : null;
            if (style.Design != null && style.Design.Hazards != null)
                planner.Add(style.Design.Hazards.Props, zones: Within(split?.Zones(breachSide: false), floor), countScale: style.HazardScale);
            if (split == null) return;

            var breach = new FactionStyle(_settings.DesignFor(room.BreachFaction));
            if (breach.Design != null && breach.Design.Hazards != null)
                planner.Add(breach.Design.Hazards.Props, zones: Within(split.Zones(breachSide: true), floor), countScale: breach.HazardScale);
        }

        // A fight room's last pieces bridge the open stretches its sneak route has left, in the
        // pieces of whoever holds the floor they go on: in a Breach room split into zones, each
        // side its own faction's, as the room type's cover is.
        private void AddStealth(RoomPropPlanner planner, LevelRoom room, RoomStructure structure, RoomContentRule rule,
                                FactionStyle style, bool swaps, ICollection<int> floor)
        {
            RoomDressing stealth = _settings.StealthDressing;
            if (stealth == null || !RoomStealthRoute.Applies(structure) || !RoomTraitFit.IsFightRoom(rule)) return;

            BreachSplit split = room.BreachFaction != null ? BreachSplit.Of(structure, room.BreachEntrances) : null;
            planner.Add(Dressed(swaps ? style.Design : null, stealth).Props, zones: Within(split?.Zones(breachSide: false), floor));
            if (split != null) planner.Add(Dressed(_settings.DesignFor(room.BreachFaction), stealth).Props, zones: Within(split.Zones(breachSide: true), floor));
        }

        // The room type's cover and clutter, then the factions' own props and the holder's world's. A Breach room split
        // into zones (BreachSplit) has each side dressed by its own faction: the cover in that
        // faction's pieces, then its props. Otherwise the holder's version covers the room and
        // both factions' props go anywhere. The holder's props come in at its strength; the
        // breaching faction's always at full. `floor`: the zones outside annexes (null = all).
        private void AddRoomTypeDressing(RoomPropPlanner planner, LevelRoom room, RoomStructure structure, RoomContentRule rule,
                                         FactionStyle style, bool swaps, ICollection<int> floor)
        {
            FactionDesign design = style.Design;
            FactionDesign breachDesign = room.BreachFaction != null ? _settings.DesignFor(room.BreachFaction) : null;
            BreachSplit split = room.BreachFaction != null ? BreachSplit.Of(structure, room.BreachEntrances) : null;
            ICollection<int> holderZones = Within(split?.Zones(breachSide: false), floor);
            ICollection<int> breachZones = Within(split?.Zones(breachSide: true), floor);

            if (rule != null && rule.Dressing != null)
            {
                planner.Add(Dressed(swaps ? design : null, rule.Dressing).Props, zones: holderZones, refinable: true);
                if (split != null) planner.Add(Dressed(breachDesign, rule.Dressing).Props, zones: breachZones, refinable: true);
            }
            if (rule != null && rule.ExtraDressing != null) planner.Add(rule.ExtraDressing.Props, exactConcealment: true, zones: floor);

            AddFactionProps(planner, design, holderZones, style.Strength);
            AddWorldDressing(planner, room, structure, holderZones);
            if (room.BreachFaction != null) AddFactionProps(planner, breachDesign, breachZones, 1f);
        }

        // The holder's world's own props (VOID's street lamps and fires), on its side of the room;
        // outdoors, on the streets, not inside the buildings or its pockets. Each pocket of another
        // world gets that world's props (a cave mouth's torches), out in it.
        private static void AddWorldDressing(RoomPropPlanner planner, LevelRoom room, RoomStructure structure, ICollection<int> holderZones)
        {
            if (room.Form != null && room.Form.Dressing != null)
                planner.Add(room.Form.Dressing.Props, zones: room.Outdoors ? OpenAirZones(structure, OutsidePockets(structure, holderZones)) : holderZones,
                            refinable: true);
            foreach (StructurePocket pocket in structure.Pockets)
                if (pocket.Form.Dressing != null)
                    planner.Add(pocket.Form.Dressing.Props, zones: OpenAirZones(structure, ZonesOf(structure, pocket)), refinable: true);
        }

        // Of `zones` (null = every zone), those outside every pocket; `zones` itself without pockets.
        private static ICollection<int> OutsidePockets(RoomStructure structure, ICollection<int> zones)
        {
            if (structure.Pockets.Count == 0) return zones;

            var inPockets = new HashSet<int>();
            foreach (StructurePocket pocket in structure.Pockets) inPockets.UnionWith(ZonesOf(structure, pocket));
            var outside = new HashSet<int>();
            for (int zone = 0; zone < structure.ZoneCount; zone++)
                if (!inPockets.Contains(zone) && (zones == null || zones.Contains(zone))) outside.Add(zone);
            return outside;
        }

        private static HashSet<int> ZonesOf(RoomStructure structure, StructurePocket pocket)
        {
            var zones = new HashSet<int>();
            foreach (Vector2Int tile in pocket.Area.allPositionsWithin)
                if (structure.Contains(tile)) zones.Add(structure.ZoneOf(tile));
            return zones;
        }

        private static bool HasSiteFor(RoomStructure structure, RoomFunction place)
        {
            foreach (StructureSpace space in structure.Spaces)
                if (space.Function == place) return true;
            return false;
        }

        // Of `zones` (null = every zone), those not inside a roofed building: an outdoor room's streets.
        private static ICollection<int> OpenAirZones(RoomStructure structure, ICollection<int> zones)
        {
            var roofed = new HashSet<int>();
            foreach (StructureSpace space in structure.Spaces)
                if (space.Roofed) roofed.Add(structure.ZoneOf(space.Tile));
            if (roofed.Count == 0) return zones;

            var open = new HashSet<int>();
            for (int zone = 0; zone < structure.ZoneCount; zone++)
                if (!roofed.Contains(zone) && (zones == null || zones.Contains(zone))) open.Add(zone);
            return open;
        }

        // The zones in both sets, where null means every zone.
        private static ICollection<int> Within(ICollection<int> zones, ICollection<int> floor)
        {
            if (zones == null) return floor;
            if (floor == null) return zones;

            var both = new HashSet<int>();
            foreach (int zone in zones)
                if (floor.Contains(zone)) both.Add(zone);
            return both;
        }

        private static RoomDressing Dressed(FactionDesign design, RoomDressing dressing) => design != null ? design.Dress(dressing) : dressing;

        // A faction's own props: its furnishing of the room, after everything the room needs.
        private static void AddFactionProps(RoomPropPlanner planner, FactionDesign design, ICollection<int> zones, float countScale)
        {
            if (design != null && design.Dressing != null) planner.Add(design.Dressing.Props, zones: zones, countScale: countScale, refinable: true);
        }
    }
}
