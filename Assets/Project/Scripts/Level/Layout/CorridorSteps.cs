using System.Collections.Generic;
using UnityEngine;

namespace CGD.Level
{
    // How a corridor climbs between doorways on different floor levels (LevelDoorway.Level): a
    // level per tile at each flight (one level, RoomElevation.StepHeight, as in a room), the rest
    // flat. A flight stands only on a straight run (the tiles before and after it in line with
    // it, so it is walked onto from its foot and off at its head, never across a bend or a
    // diagonal step), never on the corridor's first or last tile (each doorway keeps a flat tile
    // in front of it, where its door stands). The flights go as near the higher doorway as they fit, so most of the corridor stays on the
    // lower one's floor.
    public sealed class CorridorSteps
    {
        private readonly int[] _levels;
        private readonly Vector2Int[] _up;

        private CorridorSteps(int[] levels, Vector2Int[] up)
        {
            _levels = levels;
            _up     = up;
        }

        public int Count => _levels.Length;

        // The floor level of the corridor's tile at `index` (a flight's lower one).
        public int LevelAt(int index) => _levels[index];

        // The way the flight on tile `index` climbs; zero on flat floor.
        public Vector2Int UpAt(int index) => _up[index];

        public bool HasFlight(int index) => _up[index] != Vector2Int.zero;

        // How many levels a corridor along `tiles` can climb at most: one per tile a flight may stand on.
        public static int MostClimb(IReadOnlyList<Vector2Int> tiles)
        {
            int count = 0;
            for (int i = 1; i < tiles.Count - 1; i++)
                if (CanCarryFlight(tiles, i)) count++;
            return count;
        }

        // The levels along `tiles` from `startLevel` at the first tile to `endLevel` at the last;
        // null when the corridor can't climb that far (MostClimb).
        public static CorridorSteps Plan(IReadOnlyList<Vector2Int> tiles, int startLevel, int endLevel)
        {
            int count = tiles.Count;
            var levels = new int[count];
            var up = new Vector2Int[count];
            int climb = Mathf.Abs(endLevel - startLevel);
            if (climb == 0)
            {
                System.Array.Fill(levels, startLevel);
                return new CorridorSteps(levels, up);
            }

            // Walked from the lower end, the flights nearest the higher end are taken first.
            bool climbsForward = endLevel > startLevel;
            var flights = new bool[count];
            int placed = 0;
            for (int step = 0; step < count && placed < climb; step++)
            {
                int i = climbsForward ? count - 1 - step : step;
                if (i <= 0 || i >= count - 1 || !CanCarryFlight(tiles, i)) continue;
                flights[i] = true;
                placed++;
            }
            if (placed < climb) return null;

            int lowEnd = climbsForward ? 0 : count - 1, toward = climbsForward ? 1 : -1;
            int level = Mathf.Min(startLevel, endLevel);
            for (int i = lowEnd; i >= 0 && i < count; i += toward)
            {
                levels[i] = level;
                if (!flights[i]) continue;
                up[i] = tiles[i + toward] - tiles[i];
                level++;
            }
            return new CorridorSteps(levels, up);
        }

        // A tile in the middle of a straight run: the step onto it and the step off it the same,
        // along a side (not diagonal).
        private static bool CanCarryFlight(IReadOnlyList<Vector2Int> tiles, int i)
        {
            Vector2Int onto = tiles[i] - tiles[i - 1], off = tiles[i + 1] - tiles[i];
            return onto == off && Mathf.Abs(onto.x) + Mathf.Abs(onto.y) == 1;
        }
    }
}
