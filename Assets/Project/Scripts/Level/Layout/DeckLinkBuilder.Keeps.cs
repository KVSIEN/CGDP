using System.Collections.Generic;
using UnityEngine;
using CGD.Algorithms;
using CGD.Map;

namespace CGD.Level
{
    // Links up a keep's wall: courtyards and gatehouse porches.
    internal sealed partial class DeckLinkBuilder
    {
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
