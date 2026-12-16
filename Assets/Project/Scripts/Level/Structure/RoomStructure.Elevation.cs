using System.Collections.Generic;
using CGD.Algorithms;
using UnityEngine;

namespace CGD.Level
{
    // Parts of the floor a level up or down: elevations, overpasses, galleries, skybridges, ladders and lifts.
    public partial class RoomStructure
    {
        // Lets the floor take levels from `lowest` to `highest` (clamped to RoomElevation's), so
        // elevation rules may raise or sink parts of it. Level 0 is always allowed.
        public void AllowLevels(int lowest, int highest) => _levels.Allow(lowest, highest);

        // Whether the room's floor can stand at `level`: one the room allows, with Headroom under
        // the ceiling. Every rule that raises or sinks floor goes through it.
        public bool AllowsFloor(int level) => _levels.AllowsFloor(level);

        // Whether a deck can stand at `level`: anywhere the ceiling leaves Headroom over it. Decks
        // are a layer of their own over the floor (footbridges, and later balconies and upper
        // decks), so a room whose floor keeps within a level of its doorways can still have them
        // higher up, as high as the room is tall.
        public bool AllowsDeck(int level) => _levels.AllowsDeck(level);

        // The most tiers a feature stepping `direction` (+1 up, -1 down) from the doorways' level
        // can have here, up to `wanted`, each `rise` levels over the one before it; 0 when not even one stands.
        public int TiersAllowed(int direction, int wanted, int rise = 1) => _levels.TiersAllowed(direction, wanted, rise);

        // The tile's floor level (0 off the floor).
        public int LevelOf(Vector2Int tile) => _levels.LevelOf(tile);

        // The flight of stairs on a tile, if there is one.
        public bool TryGetStairs(Vector2Int tile, out StairFlight stairs) => _levels.TryGetStairs(tile, out stairs);

        // The elevated area a tile is part of; null on the doorways' level.
        public ElevatedArea AreaOf(Vector2Int tile) => _levels.AreaOf(tile);

        // Whether someone can walk between two neighbouring floor tiles, both ways: no wall
        // between them, and the same level, or a flight of stairs leading from one to the other.
        // What stands on the tiles is not looked at.
        public bool CanStep(Vector2Int a, Vector2Int b) =>
            AreNeighbours(a, b) && Contains(a) && Contains(b) && !IsPartitioned(a, b) && _levels.Join(a, b);

        // Whether someone can drop from `from` to the floor a level below it: an open ledge with
        // no wall or guard on it. A way down only: climbing back up needs the stairs.
        public bool CanDropDown(Vector2Int from, Vector2Int to)
        {
            if (!AreNeighbours(from, to) || !Contains(from) || !Contains(to) || IsPartitioned(from, to)) return false;
            return _levels.IsOpenDrop(from, to);
        }

        // Whether the floor changes level between two neighbouring tiles where no stairs lead:
        // the edge of a platform or the rim of a sunken floor.
        public bool IsLedge(Vector2Int a, Vector2Int b) =>
            AreNeighbours(a, b) && Contains(a) && Contains(b) && LevelOf(a) != LevelOf(b) && !_levels.Join(a, b);

        // What stands along the ledge between two neighbouring tiles (LedgeGuard): None where they
        // are no ledge, or an open one.
        public LedgeGuard GuardOn(Vector2Int a, Vector2Int b) => IsLedge(a, b) ? _levels.GuardBetween(a, b) : LedgeGuard.None;

        // Lays the whole floor as rolling ground, each tile at `levelOf`'s level: hills where
        // neighbours a level apart meet in a walkable slope (CanStep crosses it both ways, with no
        // stairs), and cliffs where they are further apart (ledges: a drop one way, cover from
        // below). All or nothing, and only on a floor not yet raised or sunk anywhere: every level
        // one the room allows, every doorway on level 0, and the room as whole as it was, so every
        // cliff has a way round it. `relief`: its detail finer than the levels, or null for none.
        public bool TrySetGround(System.Func<Vector2Int, int> levelOf, GroundRelief relief = null)
        {
            if (HasElevation) return false;
            foreach (Vector2Int tile in Footprint.Tiles)
                if (!AllowsFloor(levelOf(tile))) return false;
            foreach (Vector2Int entrance in _entrances)
                if (levelOf(entrance) != 0) return false;

            foreach (Vector2Int tile in Footprint.Tiles) _levels.SetGround(tile, levelOf(tile));
            _reach.Forget();
            if (!StaysConnected(System.Array.Empty<Vector2Int>()))
            {
                _levels.ClearGround();
                _reach.Forget();
                return false;
            }
            Relief = relief;
            return true;
        }

        // Raises or sinks `area`'s tiles to its level with its stairs, if the room stays sound
        // (see TryAddElevations).
        public bool TryAddElevation(ElevatedArea area) => area != null && TryAddElevations(new[] { area });

        // As TryAddElevations, for areas built to lift a raisable entrance (a landing at a doorway
        // whose corridor climbs): they may take the floor in front of it, as far as its corridor climbs.
        public bool TryRaiseEntrance(IReadOnlyList<ElevatedArea> areas) => TryAddElevations(areas, liftsEntrance: true, anyFloor: false);

        // Raises or sinks every area together, or none of them, if the room stays sound:
        //   - each level is one the room allows (AllowsFloor), and the tiles are flat, free floor
        //     (a Section also takes what pillars and cut-off floor stand on, and lifts it with
        //     the rest), none of it in front of a doorway (so everyone arrives on the doorways' level;
        //     TryRaiseEntrance alone may lift a raisable one, RaisableEntrances, with the floor in front
        //     of it, no higher than its corridor climbs), no tile in two areas; areas added together may be tiers of one feature, each standing on the
        //     one below it (the lower tier's tiles carrying the upper tier's stairs);
        //   - no tile of an area ends up more levels from its neighbour than the area's flights climb
        //     (ElevatedArea.Rise: one, but for an area reached by long flights);
        //   - each flight climbs a level a step from its foot to its head over flat floor, with
        //     nothing on either landing and no wall across it, stands clear of a doorway's front and
        //     the centre spot, and leads onto or off its own area; a long flight's steps all stand
        //     on the same area as its first (or on none);
        //   - every free tile is still reachable from every doorway, both ways.
        // Routes and the centre spot may be raised or sunk: the stairs carry a route on, and
        // the rules choose whether to (a sunken court round the centrepiece, a lane the route
        // runs along). Adding them together lets terraces lean on each other's stairs.
        public bool TryAddElevations(IReadOnlyList<ElevatedArea> areas) => TryAddElevations(areas, liftsEntrance: false, anyFloor: false);

        // As TryAddElevation, for an area laid on flat floor of any one level rather than only
        // level 0: a tower on a hill's plateau or a terrace (RaisedFeature). Its Level is where its
        // top ends up; its tiles all stand on one level, a different one. On rolling ground its
        // tiles and its flights' become built floor (no longer ground).
        public bool TryAddElevationOn(ElevatedArea area) => area != null && TryAddElevations(new[] { area }, liftsEntrance: false, anyFloor: true);

        private bool TryAddElevations(IReadOnlyList<ElevatedArea> areas, bool liftsEntrance, bool anyFloor = false)
        {
            if (areas == null || areas.Count == 0) return false;

            var claimed = new HashSet<Vector2Int>();
            foreach (ElevatedArea area in areas)
            {
                if (area == null || area.Tiles.Count == 0) return false;
                int floor = anyFloor ? LevelOf(area.Tiles[0]) : 0;
                if (area.Level == floor || !AllowsFloor(area.Level)) return false;
                foreach (Vector2Int tile in area.Tiles)
                    if (!CanChangeLevel(area.Kind, tile) || LevelOf(tile) != floor || !claimed.Add(tile)) return false;
            }
            if (!EntrancesStaySound(areas, claimed, liftsEntrance)) return false;

            // Each flight and corner piece takes a tile of its own; landings may be shared (two
            // slopes side by side onto one mound), but nothing stands on another's landing.
            var flights = new HashSet<Vector2Int>();
            var landings = new HashSet<Vector2Int>();
            foreach (ElevatedArea area in areas)
            {
                foreach (StairFlight stairs in area.Stairs)
                {
                    if (Mathf.Abs(stairs.Up.x) + Mathf.Abs(stairs.Up.y) != 1) return false;
                    if (!IsFree(stairs.Foot) || !IsFree(stairs.Head) || !CanLayFlight(stairs, areas, claimed, liftsEntrance, flights)) return false;
                    landings.Add(stairs.Foot);
                    landings.Add(stairs.Head);
                }
                foreach (GroundCorner corner in area.Corners)
                    if (Mathf.Abs(corner.Up.x) != 1 || Mathf.Abs(corner.Up.y) != 1 || !IsFree(corner.Tile) || !flights.Add(corner.Tile)
                        || (Has(corner.Tile, RoomTileTags.NearDoor) && !(liftsEntrance && InFrontOfRaisedOnly(corner.Tile, claimed, FlightKeepsOff)))) return false;
            }
            foreach (Vector2Int tile in flights)
                if (landings.Contains(tile)) return false;

            _levels.Add(areas);
            _reach.Forget();
            foreach (ElevatedArea area in areas) TagStairs(area, true);
            if (StepsAreSound(areas) && StaysConnected(System.Array.Empty<Vector2Int>()))
            {
                _levels.Keep();
                return true;
            }

            for (int i = areas.Count - 1; i >= 0; i--) TagStairs(areas[i], false);
            _levels.Remove(areas);
            _reach.Forget();
            return false;
        }

        // Lays a deck across the room above its floor (Overpass), if it fits:
        //   - its level has headroom under the ceiling (AllowsDeck), whatever the floor's range;
        //   - the deck runs straight over floor at least OverpassClearance levels below it, free,
        //     not in front of a doorway or over the centre spot, under no other deck and with no
        //     wall along it;
        //   - each flight stands on free, flat floor one level below the deck, clear of a doorway's
        //     front and the centre, with its landing behind it on the same level and no wall across;
        //   - the room stays whole with the flights' tiles taken, so the deck is never the only way.
        // The flights' tiles become solid (no one walks the floor under a flight), their landings
        // Landing, and the floor under the deck Overpass: walked under, but nothing is put there.
        public bool TryAddOverpass(Overpass overpass)
        {
            if (overpass == null || overpass.Deck.Count == 0 || !AllowsDeck(overpass.Level)) return false;

            const RoomTileTags NotUnder = RoomTileTags.NearDoor | RoomTileTags.Centre | RoomTileTags.Overpass;
            Vector2Int previous = overpass.Stairs[0].Tile;
            foreach (Vector2Int tile in overpass.Deck)
            {
                if (!IsFree(tile) || Has(tile, NotUnder) || IsPartitioned(previous, tile)) return false;
                if (overpass.Level - LevelOf(tile) < RoomElevation.OverpassClearance) return false;
                previous = tile;
            }
            if (IsPartitioned(previous, overpass.Stairs[1].Tile)) return false;

            const RoomTileTags NotOnStairs = RoomTileTags.NearDoor | RoomTileTags.Centre;
            var flights = new Vector2Int[overpass.Stairs.Count];
            for (int i = 0; i < overpass.Stairs.Count; i++)
            {
                StairFlight stairs = overpass.Stairs[i];
                int below = overpass.Level - 1;
                if (!IsFree(stairs.Tile) || Has(stairs.Tile, NotOnStairs) || _levels.HasStairs(stairs.Tile)) return false;
                if (LevelOf(stairs.Tile) != below || !Contains(stairs.Foot) || LevelOf(stairs.Foot) != below) return false;
                if (Has(stairs.Foot, RoomTileTags.Structure | RoomTileTags.Prop | RoomTileTags.Stairs) || IsPartitioned(stairs.Foot, stairs.Tile)) return false;
                flights[i] = stairs.Tile;
            }
            if (!StaysConnected(flights)) return false;

            foreach (Vector2Int tile in overpass.Deck) Tag(tile, RoomTileTags.Overpass);
            foreach (StairFlight stairs in overpass.Stairs)
            {
                Tag(stairs.Tile, RoomTileTags.Structure);
                Tag(stairs.Foot, RoomTileTags.Landing);
            }
            _levels.AddOverpass(overpass);
            return true;
        }

        // Lays a balcony along a wall (Gallery), if it fits:
        //   - its level leaves standing room under it (GalleryClearance) and headroom over it (AllowsDeck);
        //   - every tile of its run is free, flat floor against the wall (the tile toward Wall off the
        //     floor plan), not in front of a doorway, over the centre spot or under another deck, and
        //     nothing partitions the run;
        //   - the floor at each stair's foot is flat and open to it;
        //   - a turning gallery's lower flight and landing off the wall are free, flat floor too;
        //   - the room stays whole with the stairs' tiles and a lift's shaft taken, so it is never the only way.
        // The stairs' tiles, a landing's and the shaft become solid, the stairs' feet Landing, and the floor under
        // the deck Overpass: walked under (the lift is boarded there), but nothing is put there.
        // `entrance`: the gallery a doorway onto the deck above opens onto (LevelDoorway.EntranceGallery: a tall
        // hall's, or a keep's outside stair), laid before any rule: it may stand near the floor's doorways and
        // the centre, never on a doorway's tile. It meets the deck above's floor, so the room's own ceiling is no
        // limit (a hall's is lifted over it; a keep's stair stands in the open, with nothing of that deck over it).
        public bool TryAddGallery(Gallery gallery, bool entrance = false)
        {
            if (gallery == null || gallery.Deck.Count == 0 || gallery.Level < RoomElevation.GalleryClearance) return false;
            if (!entrance && !AllowsDeck(gallery.Level)) return false;

            RoomTileTags notOnRun = entrance ? RoomTileTags.Overpass : RoomTileTags.NearDoor | RoomTileTags.Centre | RoomTileTags.Overpass;
            for (int i = 0; i < gallery.Run.Count; i++)
            {
                Vector2Int tile = gallery.Run[i];
                if (!IsFree(tile) || Has(tile, notOnRun) || LevelOf(tile) != 0 || Contains(tile + gallery.Wall)) return false;
                if (entrance && _entrances.Contains(tile)) return false;
                if (i > 0 && IsPartitioned(gallery.Run[i - 1], tile)) return false;
            }
            var stairs = new List<Vector2Int>(gallery.Solid);
            var onRun = new HashSet<Vector2Int>(gallery.Run);
            foreach (GalleryFlight flight in gallery.Stairs)
            {
                if (flight.Step != 0) continue;
                Vector2Int foot = flight.Tile - flight.Up;
                if (!Contains(foot) || LevelOf(foot) != 0 || Has(foot, RoomTileTags.Structure | RoomTileTags.Prop | RoomTileTags.Stairs)) return false;
                if (IsPartitioned(foot, flight.Tile)) return false;
            }
            // A turning gallery's lower flight and landing, and an approach's flights, stand off the
            // wall, on the floor as its run does. The lift's shaft, at the run's end, is solid
            // floor-to-deck as the stairs are: the cab stands in it.
            foreach (Vector2Int tile in stairs)
            {
                if (onRun.Contains(tile)) continue;
                if (!IsFree(tile) || Has(tile, notOnRun) || LevelOf(tile) != 0) return false;
                if (entrance && _entrances.Contains(tile)) return false;
            }
            if (!StaysConnected(stairs)) return false;

            // An approach's deck is solid to the top: nothing walks under it.
            if (!gallery.Approaches)
                foreach (Vector2Int tile in gallery.Deck) Tag(tile, RoomTileTags.Overpass);
            foreach (Vector2Int tile in stairs) Tag(tile, RoomTileTags.Structure);
            foreach (Vector2Int foot in gallery.Feet) Tag(foot, RoomTileTags.Landing);
            _levels.AddGallery(gallery);
            return true;
        }

        // Balconies along the room's walls (TryAddGallery).
        public IReadOnlyList<Gallery> Galleries => _levels.Galleries;

        // Lays a deck from one gallery to another facing it (Skybridge), if it fits:
        //   - both ends are deck tiles of galleries at its level, the first's open side toward the
        //     second and the second's back toward the first, no ladder onto either end from that side;
        //   - every tile between is floor at least GalleryClearance under it, not built on (a
        //     pillar, a tower core, a stair's or lift's shaft) and under no other deck; nothing on the
        //     floor is taken, so the room stays as whole as it was;
        //   - it leaves headroom over it (AllowsDeck).
        // The floor under it becomes Overpass: walked under, but nothing more is put there.
        public bool TryAddSkybridge(Skybridge bridge)
        {
            if (bridge == null || bridge.Deck.Count == 0 || !AllowsDeck(bridge.Level)) return false;
            if (!GalleryEnd(bridge.Start, bridge.Along, bridge.Level) || !GalleryEnd(bridge.End, -bridge.Along, bridge.Level)) return false;

            foreach (Vector2Int tile in bridge.Deck)
            {
                if (!Contains(tile) || Has(tile, RoomTileTags.Structure | RoomTileTags.Overpass) || _levels.HasStairs(tile)) return false;
                if (bridge.Level - LevelOf(tile) < RoomElevation.GalleryClearance) return false;
                foreach (LiftShaft lift in _levels.Lifts)
                    if (lift.Tile == tile) return false;
            }

            foreach (Vector2Int tile in bridge.Deck) Tag(tile, RoomTileTags.Overpass);
            _levels.AddSkybridge(bridge);
            return true;
        }

        // A gallery's deck tile at `level` whose open side is toward `open`, no ladder onto it from there.
        private bool GalleryEnd(Vector2Int tile, Vector2Int open, int level)
        {
            Gallery gallery = GalleryAbove(tile);
            return gallery != null && gallery.Level == level && gallery.Wall == -open && LedgeLadderOnto(tile, open) == null;
        }

        // Decks from one gallery to another (TryAddSkybridge).
        public IReadOnlyList<Skybridge> Skybridges => _levels.Skybridges;

        // The skybridge meeting the gallery deck tile `tile` from side `side`, if one does.
        public Skybridge SkybridgeOnto(Vector2Int tile, Vector2Int side)
        {
            foreach (Skybridge bridge in _levels.Skybridges)
                if (bridge.Meets(tile, side)) return bridge;
            return null;
        }

        // The gallery whose deck stands above a tile, if one does (an approach's is solid to it).
        public Gallery GalleryAbove(Vector2Int tile) => Has(tile, RoomTileTags.Overpass | RoomTileTags.Structure) ? _levels.GalleryAbove(tile) : null;

        // Sets a ladder up the side of a deck or a tall ledge (LedgeLadder), if it fits: its top is
        // a gallery's or an overpass's deck tile at its level, or free floor at its level, no
        // flight on it (a long-flight platform's top, a deep pit's rim); at least LeastRise over its foot; its foot,
        // beside the top, is free floor (not under a deck, on stairs or kept clear for them) with
        // no wall between the two; and that side of the top has no ladder yet. The foot is kept
        // clear (Landing), and on raised floor the top too. It takes no floor, so the room stays as
        // whole as it was: a way up besides the stairs, never instead of them.
        public bool TryAddLedgeLadder(LedgeLadder ladder)
        {
            if (ladder == null || !IsFree(ladder.Foot) || Mathf.Abs(ladder.Back.x) + Mathf.Abs(ladder.Back.y) != 1) return false;
            if (ladder.Level - LevelOf(ladder.Foot) < LedgeLadder.LeastRise || IsPartitioned(ladder.Foot, ladder.Top)) return false;
            int deck = GalleryAbove(ladder.Top)?.Level ?? OverpassAbove(ladder.Top)?.Level ?? int.MinValue;
            bool onFloor = deck == int.MinValue && IsFree(ladder.Top) && !_levels.HasStairs(ladder.Top);
            if (onFloor) deck = LevelOf(ladder.Top);
            if (deck != ladder.Level) return false;
            foreach (LedgeLadder other in _levels.LedgeLadders)
                if (other.Top == ladder.Top && other.Back == ladder.Back) return false;

            Tag(ladder.Foot, RoomTileTags.Landing);
            if (onFloor) Tag(ladder.Top, RoomTileTags.Landing);
            _levels.AddLedgeLadder(ladder);
            return true;
        }

        // Ladders up the sides of decks (TryAddLedgeLadder).
        public IReadOnlyList<LedgeLadder> LedgeLadders => _levels.LedgeLadders;

        // Stands a lift on its own (LiftShaft: a tower core's; a gallery's comes with it,
        // TryAddGallery), if it fits: its shaft free floor at its bottom level, against something
        // solid (the room's wall, a wall or a block) on its panels' side; the floor it is boarded
        // from at the bottom free, at that level and open to it; the floor at the top free raised
        // floor at its top level, at least LeastRise over the bottom; and the room whole with the
        // shaft taken. The shaft becomes solid and both boarding tiles Landing, kept clear.
        public bool TryAddLift(LiftShaft lift)
        {
            if (lift == null || lift.Top - lift.Bottom < LedgeLadder.LeastRise) return false;
            bool backed = IsWall(lift.Tile, lift.Wall) || Has(lift.Tile + lift.Wall, RoomTileTags.Structure);
            if (!backed || !IsFree(lift.Tile) || LevelOf(lift.Tile) != lift.Bottom) return false;
            if (!IsFree(lift.BottomFloor) || LevelOf(lift.BottomFloor) != lift.Bottom || IsPartitioned(lift.Tile, lift.BottomFloor)) return false;
            if (!IsFree(lift.TopFloor) || LevelOf(lift.TopFloor) != lift.Top || _levels.HasStairs(lift.TopFloor) || IsPartitioned(lift.Tile, lift.TopFloor)) return false;
            if (!TryClaim(new[] { lift.Tile }, RoomTileTags.Structure)) return false;

            Tag(lift.BottomFloor, RoomTileTags.Landing);
            Tag(lift.TopFloor, RoomTileTags.Landing);
            _levels.AddLift(lift);
            return true;
        }

        // Lifts standing on their own (TryAddLift); a gallery's is its own (Gallery.Lift).
        public IReadOnlyList<LiftShaft> Lifts => _levels.Lifts;

        // The ladder climbing onto this deck tile from the side toward `from`, if one does.
        public LedgeLadder LedgeLadderOnto(Vector2Int top, Vector2Int from)
        {
            foreach (LedgeLadder ladder in _levels.LedgeLadders)
                if (ladder.Top == top && ladder.Back == -from) return ladder;
            return null;
        }

        // The overpass whose deck crosses above a tile, if one does.
        public Overpass OverpassAbove(Vector2Int tile)
        {
            return Has(tile, RoomTileTags.Overpass) ? _levels.OverpassAbove(tile) : null;
        }

        // How near a doorway's front tile (TagNearDoor's reach) counts as in front of it, and how far
        // from a raised one's a flight or corner piece keeps: its landing stays flat floor.
        private const int NearDoorReach = 2;
        private const int FlightKeepsOff = 2;

        // Floor in front of a doorway changes level only lifting a raisable entrance: every tile of
        // it in front of raisable entrances only, each of them raised with it (in `claimed`); each
        // entrance raised no higher than its corridor climbs, and never sunk.
        private bool EntrancesStaySound(IReadOnlyList<ElevatedArea> areas, HashSet<Vector2Int> claimed, bool liftsEntrance)
        {
            foreach (ElevatedArea area in areas)
                foreach (Vector2Int tile in area.Tiles)
                {
                    if (Has(tile, RoomTileTags.NearDoor) && !(liftsEntrance && InFrontOfRaisedOnly(tile, claimed, 0))) return false;
                    if (!_entrances.Contains(tile)) continue;
                    int at = RaisableAt(tile);
                    if (at < 0 || area.Level <= 0 || area.Level > _raisable[at].Highest) return false;
                }
            return true;
        }

        // Whether every entrance a tile in front of a doorway is in front of is a raisable one
        // being raised (in `claimed`), at least `keepOff` steps from it. Always false in a room
        // with no raisable entrance, which keeps its doorways' fronts on level 0 as it always has.
        private bool InFrontOfRaisedOnly(Vector2Int tile, HashSet<Vector2Int> claimed, int keepOff)
        {
            if (_raisable.Count == 0) return false;
            foreach (Vector2Int entrance in _entrances)
            {
                int distance = Mathf.Abs(tile.x - entrance.x) + Mathf.Abs(tile.y - entrance.y);
                if (distance > NearDoorReach) continue;
                if (distance < keepOff || !claimed.Contains(entrance) || RaisableAt(entrance) < 0) return false;
            }
            return true;
        }

        // Whether a flight's steps can be laid: each on free floor, clear of the centre spot and of
        // a doorway's front (but lifting a raisable entrance), on a tile no other flight takes, no
        // wall across the climb from its foot to its head; and a long flight's steps flat, on
        // the level and the area (of `areas`, or none) its first step is on, so each step can
        // stand a level over the one before it and go back to that level if the areas are taken back.
        private bool CanLayFlight(StairFlight stairs, IReadOnlyList<ElevatedArea> areas, HashSet<Vector2Int> claimed, bool liftsEntrance,
                                  HashSet<Vector2Int> flights)
        {
            int bottom = LevelOf(stairs.Tile);
            int bottomArea = AreaIndexOf(areas, stairs.Tile);
            Vector2Int previous = stairs.Foot;
            for (int step = 0; step < stairs.Rise; step++)
            {
                Vector2Int tile = stairs.StepAt(step);
                if (Has(tile, RoomTileTags.Centre) || !IsFree(tile) || !flights.Add(tile) || IsPartitioned(previous, tile)) return false;
                if (Has(tile, RoomTileTags.NearDoor) && !(liftsEntrance && InFrontOfRaisedOnly(tile, claimed, FlightKeepsOff))) return false;
                if (step > 0 && (LevelOf(tile) != bottom || AreaIndexOf(areas, tile) != bottomArea)) return false;
                previous = tile;
            }
            return !IsPartitioned(previous, stairs.Head);
        }

        // The index of the raisable entrance on a tile, -1 for none. A plain loop: this runs for every
        // tile of every elevation tried, and a lambda capturing the tile allocates.
        private int RaisableAt(Vector2Int tile)
        {
            for (int i = 0; i < _raisable.Count; i++)
                if (_raisable[i].Tile == tile) return i;
            return -1;
        }

        // Which of `areas` a tile is in, -1 for none.
        private static int AreaIndexOf(IReadOnlyList<ElevatedArea> areas, Vector2Int tile)
        {
            for (int i = 0; i < areas.Count; i++)
                foreach (Vector2Int t in areas[i].Tiles)
                    if (t == tile) return i;
            return -1;
        }

        // Once raised: no tile of an area more levels from a neighbour than its flights climb, and
        // every flight climbing a level a step onto or off its area.
        // Free floor; for a section also floor only structure stands on, which rises with it.
        private bool CanChangeLevel(ElevationKind kind, Vector2Int tile) =>
            IsFree(tile) || (kind == ElevationKind.Section && Contains(tile) && (TagsAt(tile) & Taken) == RoomTileTags.Structure);

        private bool StepsAreSound(IReadOnlyList<ElevatedArea> areas)
        {
            foreach (ElevatedArea area in areas)
            {
                int rise = area.Rise;
                foreach (Vector2Int tile in area.Tiles)
                    foreach (Vector2Int side in GridNeighbours.Four)
                        if (Contains(tile + side) && Mathf.Abs(area.Level - LevelOf(tile + side)) > rise) return false;

                foreach (StairFlight stairs in area.Stairs)
                {
                    int low = LevelOf(stairs.Tile);
                    if (LevelOf(stairs.Foot) != low || LevelOf(stairs.Head) != low + stairs.Rise) return false;
                    for (int step = 1; step < stairs.Rise; step++)
                        if (LevelOf(stairs.StepAt(step)) != low + step) return false;
                    if (AreaOf(stairs.Tile) != area && AreaOf(stairs.Head) != area) return false;
                }

                foreach (GroundCorner corner in area.Corners)
                    if (LevelOf(corner.Tile + corner.Up) != LevelOf(corner.Tile) + 1) return false;
            }
            return true;
        }

        // Tags (or takes back) an area's stairs, their landings and its corner pieces; its levels
        // are set in RoomLevels.
        private void TagStairs(ElevatedArea area, bool adding)
        {
            foreach (StairFlight stairs in area.Stairs)
            {
                SetTag(stairs.Foot, RoomTileTags.Landing, adding);
                SetTag(stairs.Head, RoomTileTags.Landing, adding);
                for (int step = 0; step < stairs.Rise; step++)
                    SetTag(stairs.StepAt(step), RoomTileTags.Stairs, adding);
            }

            // A corner piece is solid ground, like a pillar.
            foreach (GroundCorner corner in area.Corners)
            {
                if (adding) Tag(corner.Tile, RoomTileTags.Structure);
                else Release(new[] { corner.Tile }, RoomTileTags.Structure);
            }
        }

        // Stairs and landings are never solid, so they can be untagged without the solid count.
        private void SetTag(Vector2Int tile, RoomTileTags tag, bool on)
        {
            if (on) Tag(tile, tag);
            else _tags[IndexOf(tile)] &= ~tag;
        }

        private static bool AreNeighbours(Vector2Int a, Vector2Int b) => Mathf.Abs(a.x - b.x) + Mathf.Abs(a.y - b.y) == 1;
    }
}
