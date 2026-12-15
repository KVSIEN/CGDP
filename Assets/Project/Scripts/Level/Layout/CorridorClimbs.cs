using System.Collections.Generic;
using UnityEngine;

namespace CGD.Level
{
    // How far each corridor can climb between its two ends (CorridorSteps.MostClimb), so a room's
    // structure may raise the floor in front of a doorway (RaisableEntrance) no higher than the
    // corridor can meet; and, once every room is planned, the corridors laid to meet their
    // doorways' levels. A corridor's ends are its two doorways, or a doorway and a stairwell's
    // entry, which stays on its deck's floor. Rooms are planned one after another: the first end
    // planned may be raised as far as the corridor climbs, the second as far as that from the first,
    // so the two never end up further apart than the corridor can climb. A corridor that crosses
    // another stays flat: the tile they share can't stand at two levels; so does a keep's yard.
    internal sealed class CorridorClimbs
    {
        private readonly Dictionary<LevelDoorway, (LevelCorridor corridor, LevelDoorway other, int climb)> _ends = new();
        private readonly List<(LevelCorridor corridor, LevelDoorway start, LevelDoorway end)> _corridors = new();
        private readonly Dictionary<LevelCorridor, int> _climbs = new();

        public CorridorClimbs(LevelLayout layout)
        {
            var crossed = Crossings(layout);
            foreach (LevelCorridor corridor in layout.Corridors)
            {
                IReadOnlyList<Vector2Int> tiles = corridor.Tiles;
                if (tiles.Count == 0) continue;
                LevelDoorway start = DoorwayAt(layout, corridor, tiles[0], null);
                LevelDoorway end = DoorwayAt(layout, corridor, tiles[tiles.Count - 1], start);
                _corridors.Add((corridor, start, end));

                // Rooms that touch share their one tile: nothing to climb on. A keep's yard is its flat top.
                bool crosses = crossed.TryGetValue(corridor.Deck, out HashSet<Vector2Int> shared) && Overlaps(tiles, shared);
                bool onKeep = layout.KeepAt(corridor.Deck - 1, tiles[0]) != null;
                int climb = tiles.Count < 3 || crosses || onKeep ? 0 : CorridorSteps.MostClimb(tiles);
                _climbs[corridor] = climb;
                if (start != null) _ends[start] = (corridor, end, climb);
                if (end != null) _ends[end] = (corridor, start, climb);
            }
        }

        // The highest level the floor in front of a doorway may be raised to: as far as its
        // corridor climbs from its other end's level (a stairwell's entry, or a doorway whose room
        // isn't planned yet, is on level 0). A slanted doorway's corridor leaves on the diagonal, so
        // its doorway stays on level 0.
        public int HighestFor(LevelDoorway doorway)
        {
            if (doorway.Slanted || doorway.OpensOnDeckAbove || !_ends.TryGetValue(doorway, out var end) || end.climb == 0) return 0;
            return (end.other != null ? end.other.CorridorLevel : 0) + end.climb;
        }

        // The most levels a corridor's floor may end up over its deck's, before its rooms are planned:
        // its first end raised as far as it climbs, its second as far again from there.
        public int MostRiseOf(LevelCorridor corridor) => _climbs.TryGetValue(corridor, out int climb) ? climb * 2 : 0;

        // Each of a room's doorways takes the level of the floor just inside it, once the room's
        // structure is planned.
        public void Settle(LevelRoom room, LevelLayout layout)
        {
            if (room.Structure == null) return;
            foreach (LevelDoorway doorway in layout.Doorways)
                // One onto the deck above keeps its level: it opens onto a gallery, not the floor.
                if (doorway.Room == room && !doorway.OpensOnDeckAbove) doorway.SetLevel(room.Structure.LevelOf(doorway.RoomTile));
        }

        // Every corridor with an end off its deck's floor climbs between its ends' levels.
        public void LayAll(LevelLayout layout)
        {
            foreach (var (corridor, start, end) in _corridors)
            {
                int from = start != null ? start.CorridorLevel : 0, to = end != null ? end.CorridorLevel : 0;
                if (from == 0 && to == 0) continue;

                CorridorSteps steps = CorridorSteps.Plan(corridor.Tiles, from, to);
                if (steps == null)
                {
                    layout.Warnings.Add($"A corridor can't climb from level {from} to {to}: its doorways stay out of reach of each other.");
                    continue;
                }
                layout.SetCorridorSteps(corridor, steps);
            }
        }

        // The doorway of the corridor's connection opening onto `tile` on its deck, other than `not`.
        private static LevelDoorway DoorwayAt(LevelLayout layout, LevelCorridor corridor, Vector2Int tile, LevelDoorway not)
        {
            foreach (LevelDoorway doorway in layout.Doorways)
                if (doorway != not && doorway.Connection == corridor.Connection && doorway.CorridorDeck == corridor.Deck && doorway.OutsideTile == tile)
                    return doorway;
            return null;
        }

        private static bool Overlaps(IReadOnlyList<Vector2Int> tiles, HashSet<Vector2Int> shared)
        {
            foreach (Vector2Int tile in tiles)
                if (shared.Contains(tile)) return true;
            return false;
        }

        // Per deck, the tiles more than one corridor runs over (crossing corridors).
        private static Dictionary<int, HashSet<Vector2Int>> Crossings(LevelLayout layout)
        {
            var seen = new Dictionary<int, HashSet<Vector2Int>>();
            var crossed = new Dictionary<int, HashSet<Vector2Int>>();
            foreach (LevelCorridor corridor in layout.Corridors)
            {
                if (!seen.TryGetValue(corridor.Deck, out HashSet<Vector2Int> onDeck)) seen[corridor.Deck] = onDeck = new HashSet<Vector2Int>();
                foreach (Vector2Int tile in corridor.Tiles)
                {
                    if (onDeck.Add(tile)) continue;
                    if (!crossed.TryGetValue(corridor.Deck, out HashSet<Vector2Int> both)) crossed[corridor.Deck] = both = new HashSet<Vector2Int>();
                    both.Add(tile);
                }
            }
            return crossed;
        }
    }
}
