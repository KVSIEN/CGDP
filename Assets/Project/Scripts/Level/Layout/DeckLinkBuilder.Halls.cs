using System.Collections.Generic;
using UnityEngine;
using CGD.Algorithms;
using CGD.Map;

namespace CGD.Level
{
    // Stair cores built inside the two rooms, and links that run through a tall hall.
    internal sealed partial class DeckLinkBuilder
    {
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
    }
}
