using System.Collections.Generic;
using UnityEngine;

namespace CGD.Level
{
    // The room a floor has between stacked decks, so floor levels follow the space each room really
    // has rather than a blanket rule, whatever range the build settings allow (LevelBuildSettings
    // Lowest and Highest Level only say how far rooms may go, not how far they fit):
    //   - over the deck below, a room's floor may sink until its slab would meet the highest
    //     ceiling under it (a room's, a corridor's as high as it may climb, a stairwell's shaft);
    //   - under the deck above, a room keeps its own height when nothing of that deck stands over
    //     it, and that deck's corridors and stairwells are then kept off it.
    // A layout of one deck has nothing over or under any room, so nothing changes there.
    internal sealed class DeckClearance
    {
        private readonly LevelLayout _layout;
        private readonly LevelBuildSettings _settings;
        // Per deck: the tiles with something standing on that deck's floor, and how high its top
        // reaches over that floor, in metres.
        private readonly Dictionary<int, Dictionary<Vector2Int, float>> _ceilings = new();

        // `highestLevel`: the most any room's floor may rise (LevelLayoutBuilder's range), which
        // bounds how far a corridor may climb to meet one.
        public DeckClearance(LevelLayout layout, LevelBuildSettings settings, CorridorClimbs climbs, int highestLevel)
        {
            _layout   = layout;
            _settings = settings;
            if (!layout.HasSeveralDecks) return;

            foreach (LevelRoom room in layout.Rooms.Values)
                foreach (Vector2Int tile in room.Footprint.Tiles)
                    Raise(room.Deck, tile, room.WallHeight);
            foreach (LevelCorridor corridor in layout.Corridors)
            {
                int rise = Mathf.Min(climbs.MostRiseOf(corridor), Mathf.Min(highestLevel, HighestEnd(corridor)));
                float top = settings.WallHeight + RoomElevation.HeightOf(Mathf.Max(0, rise));
                foreach (Vector2Int tile in corridor.Tiles) Raise(corridor.Deck, tile, top);
            }
            // A shaft's walls stand its lower deck's whole storey, up to the upper floor.
            foreach (LevelStairwell stairwell in layout.Stairwells)
                foreach (Vector2Int tile in stairwell.Shaft.allPositionsWithin)
                    Raise(stairwell.LowerDeck, tile, layout.DeckHeight);
        }

        // The lowest level a room's floor may sink to without its slab meeting a ceiling of the deck
        // below, under its floor or the ring its walls stand on; AnyLowest with nothing under it.
        public int LowestLevelOver(LevelRoom room)
        {
            if (!_ceilings.TryGetValue(room.Deck - 1, out Dictionary<Vector2Int, float> below)) return RoomElevation.AnyLowest;

            float highest = float.NegativeInfinity;
            foreach (Vector2Int tile in room.Footprint.Tiles)
                for (int dx = -1; dx <= 1; dx++)
                    for (int dy = -1; dy <= 1; dy++)
                        if (below.TryGetValue(tile + new Vector2Int(dx, dy), out float top)) highest = Mathf.Max(highest, top);
            if (float.IsNegativeInfinity(highest)) return RoomElevation.AnyLowest;

            float space = _layout.DeckHeight - highest - _settings.FloorThickness * 2f;
            return -Mathf.Max(0, Mathf.FloorToInt(space / RoomElevation.StepHeight + 1e-4f));
        }

        // Every room placed capped under a deck (RoomPlacer) with nothing of that deck over its floor
        // or the ring round it gets its own height back. Run once every room is in its final place
        // (after DirectRoomAligner) and before corridors are routed, which keep off it (ReachesIntoDeckAbove).
        public static void LiftCeilings(LevelLayout layout, LevelBuildSettings settings)
        {
            if (!layout.HasSeveralDecks) return;
            foreach (LevelRoom room in layout.Rooms.Values)
            {
                float own = settings.WallHeightOf(room.Function);
                if (own <= room.WallHeight || !layout.HasDeck(room.Deck + 1)) continue;
                if (!HasFloorOver(layout, room)) room.LiftCeilingTo(own);
            }
        }

        // A room whose walls rise past the floor of the deck above: nothing may be laid over it there.
        public static bool ReachesIntoDeckAbove(LevelLayout layout, LevelRoom room, LevelBuildSettings settings) =>
            layout.HasDeck(room.Deck + 1) && room.WallHeight > settings.MostHeightUnderADeck;

        private static bool HasFloorOver(LevelLayout layout, LevelRoom room)
        {
            foreach (Vector2Int tile in room.Footprint.Tiles)
                for (int dx = -1; dx <= 1; dx++)
                    for (int dy = -1; dy <= 1; dy++)
                        if (layout.IsWalkable(room.Deck + 1, tile + new Vector2Int(dx, dy))) return true;
            return false;
        }

        // The highest level either room of a corridor's connection could raise a doorway to, under its ceiling.
        private int HighestEnd(LevelCorridor corridor)
        {
            int highest = 0;
            if (corridor.Connection == null) return highest;
            if (_layout.Rooms.TryGetValue(corridor.Connection.A, out LevelRoom a)) highest = Mathf.Max(highest, RoomElevation.HighestUnder(a.WallHeight));
            if (_layout.Rooms.TryGetValue(corridor.Connection.B, out LevelRoom b)) highest = Mathf.Max(highest, RoomElevation.HighestUnder(b.WallHeight));
            return highest;
        }

        private void Raise(int deck, Vector2Int tile, float top)
        {
            if (!_ceilings.TryGetValue(deck, out Dictionary<Vector2Int, float> tiles)) _ceilings[deck] = tiles = new Dictionary<Vector2Int, float>();
            tiles[tile] = tiles.TryGetValue(tile, out float existing) ? Mathf.Max(existing, top) : top;
        }
    }
}
