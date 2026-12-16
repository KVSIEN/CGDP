using System.Collections.Generic;
using UnityEngine;
using CGD.Map;

namespace CGD.Level
{
    // What joins rooms: thresholds, corridors and their steps, stairwells and ladders.
    public partial class LevelLayout
    {
        public void AddThreshold(int deck, Vector2Int tile, LevelThreshold threshold) => TilesOrNew(deck).Thresholds[tile] = threshold;

        public bool TryGetThreshold(Vector2Int tile, out LevelThreshold threshold) => TryGetThreshold(PlanDeck, tile, out threshold);

        public bool TryGetThreshold(int deck, Vector2Int tile, out LevelThreshold threshold)
        {
            threshold = default;
            return Tiles(deck) is { } tiles && tiles.Thresholds.TryGetValue(tile, out threshold);
        }

        // Metres a corridor tile's walls and ceiling stand over its deck's floor: `corridorHeight`
        // over its rise (CorridorRise), or a threshold's own height.
        public float CorridorTop(Vector2Int tile, float corridorHeight) =>
            TryGetThreshold(tile, out LevelThreshold threshold) ? threshold.Height : corridorHeight + CorridorRise(tile);

        // Every corridor's tiles, from one doorway to the other (or to its stairwell).
        public IEnumerable<LevelCorridor> Corridors => _corridors;

        // The tiles of a connection's corridor on the plan deck (see CorridorsOf for every deck).
        public IReadOnlyList<Vector2Int> CorridorOf(MapConnection connection)
        {
            foreach (LevelCorridor corridor in _corridors)
                if (corridor.Connection == connection && corridor.Deck == PlanDeck) return corridor.Tiles;
            return System.Array.Empty<Vector2Int>();
        }

        // A connection's corridors, on whichever decks they run.
        public IEnumerable<LevelCorridor> CorridorsOf(MapConnection connection)
        {
            foreach (LevelCorridor corridor in _corridors)
                if (corridor.Connection == connection) yield return corridor;
        }

        public void AddCorridor(MapConnection connection, IReadOnlyList<Vector2Int> tiles) => AddCorridor(connection, PlanDeck, tiles);

        public void AddCorridor(MapConnection connection, int deck, IReadOnlyList<Vector2Int> tiles)
        {
            _corridors.Add(new LevelCorridor(connection, deck, tiles));
            DeckTiles onDeck = TilesOrNew(deck);
            foreach (Vector2Int tile in tiles)
            {
                onDeck.Walkable.Add(tile);
                onDeck.Corridor.Add(tile);
            }
        }

        // A stairwell's shaft is floor on both of its decks, part of neither deck's rooms.
        public void AddStairwell(LevelStairwell stairwell)
        {
            Stairwells.Add(stairwell);
            AddShaft(stairwell.Shaft, stairwell.LowerDeck);
            AddShaft(stairwell.Shaft, stairwell.UpperDeck);
        }

        private void AddShaft(RectInt shaft, int deck)
        {
            DeckTiles onDeck = TilesOrNew(deck);
            foreach (Vector2Int tile in shaft.allPositionsWithin)
            {
                onDeck.Walkable.Add(tile);
                onDeck.Corridor.Add(tile);
            }
        }

        // Sets how a corridor climbs between its doorways' levels (CorridorSteps, one per tile).
        internal void SetCorridorSteps(LevelCorridor corridor, CorridorSteps steps)
        {
            if (steps != null && steps.Count != corridor.Tiles.Count)
                throw new System.ArgumentException("One step per corridor tile.", nameof(steps));
            corridor.SetSteps(steps);
            if (steps == null) return;

            DeckTiles onDeck = TilesOrNew(corridor.Deck);
            for (int i = 0; i < steps.Count; i++)
                if (steps.LevelAt(i) != 0 || steps.HasFlight(i))
                    onDeck.Steps[corridor.Tiles[i]] = (steps.LevelAt(i), steps.UpAt(i));
        }

        // A corridor tile's floor level (a flight's lower one); 0 for a flat corridor and off the corridors.
        public int CorridorLevelOf(int deck, Vector2Int tile) =>
            Tiles(deck) is { } tiles && tiles.Steps.TryGetValue(tile, out var step) ? step.level : 0;

        // The way the flight on a corridor tile climbs, if one stands there.
        public bool TryGetCorridorFlight(int deck, Vector2Int tile, out Vector2Int up)
        {
            up = Tiles(deck) is { } tiles && tiles.Steps.TryGetValue(tile, out var step) ? step.up : Vector2Int.zero;
            return up != Vector2Int.zero;
        }

        public bool TryGetCorridorFlight(Vector2Int tile, out Vector2Int up) => TryGetCorridorFlight(PlanDeck, tile, out up);

        // Metres a corridor tile's floor reaches over its deck's at its top: a flight's head end,
        // which its walls and ceiling stand over; 0 off the corridors.
        public float CorridorRise(Vector2Int tile)
        {
            if (!IsCorridor(tile)) return 0f;
            int level = CorridorLevelOf(PlanDeck, tile);
            return RoomElevation.HeightOf(TryGetCorridorFlight(tile, out _) ? level + 1 : level);
        }

        // The highest corridor rise among the tiles touching a point on the floor plan (tile units):
        // for the floor and ceiling a diagonal corridor's notch fills (LevelWallPlan.Fills).
        public float CorridorRiseNear(Vector2 point)
        {
            float rise = 0f;
            for (int dx = -1; dx <= 1; dx += 2)
                for (int dy = -1; dy <= 1; dy += 2)
                    rise = Mathf.Max(rise, CorridorRise(new Vector2Int(Mathf.FloorToInt(point.x + dx * 0.49f), Mathf.FloorToInt(point.y + dy * 0.49f))));
            return rise;
        }

        // The stairwell whose shaft takes `tile` on `deck`, either of its ends; null for any other tile.
        public LevelStairwell StairwellAt(int deck, Vector2Int tile)
        {
            foreach (LevelStairwell stairwell in Stairwells)
                if (stairwell.Joins(deck) && stairwell.Shaft.Contains(tile)) return stairwell;
            return null;
        }

        public void AddLadder(LevelLadder ladder) => Ladders.Add(ladder);

        // The hatch ladder on `tile` of `deck`, either end: the lower deck builds no ceiling there,
        // the upper deck no floor. Null for any other tile.
        public LevelLadder LadderAt(int deck, Vector2Int tile)
        {
            foreach (LevelLadder ladder in Ladders)
                if (ladder.Tile == tile && ladder.Joins(deck)) return ladder;
            return null;
        }

        // The stairwell a connection between decks climbs (its own, or one it shares); null for a
        // connection on one deck or through a hall.
        public LevelStairwell StairwellOf(MapConnection connection)
        {
            foreach (LevelStairwell stairwell in Stairwells)
                if (stairwell.Serves(connection)) return stairwell;
            return null;
        }

        public LevelStairwell StairwellAt(Vector2Int tile) => StairwellAt(PlanDeck, tile);
    }
}
