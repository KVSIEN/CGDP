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
    internal sealed partial class DeckLinkBuilder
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

    }
}
