using UnityEngine;

namespace CGD.Level
{
    // A straight flight of stairs climbing toward Up, a level a tile: Rise tiles of steps from Tile
    // on, so a long flight climbs several levels at once (onto floor three levels up, a storey).
    // Each step tile stands a level over the one before it, the first on its foot's level; the
    // flight is walked onto from its foot (the tile behind its first step) and leads to its head
    // (the tile past its last step, Rise levels up). Its sides are closed, except onto a flight
    // beside it climbing the same way from the same level: a wide flight is walked across.
    // `Slope`: a smooth ramp of ground (a mound's side, a crater's) rather than built steps.
    public readonly struct StairFlight
    {
        // Rise - 1, so a default flight climbs one level.
        private readonly int _extraSteps;

        public StairFlight(Vector2Int tile, Vector2Int up, bool slope = false, int rise = 1)
        {
            Tile  = tile;
            Up    = up;
            Slope = slope;
            _extraSteps = Mathf.Max(1, rise) - 1;
        }

        // The first (lowest) step.
        public Vector2Int Tile  { get; }
        public Vector2Int Up    { get; }
        public bool       Slope { get; }
        // Levels climbed, a step tile each.
        public int        Rise  => _extraSteps + 1;
        // The landing at the bottom and the one at the top, both kept clear.
        public Vector2Int Foot => Tile - Up;
        public Vector2Int Head => Tile + Up * Rise;

        // The tile of step `step` (0 = the first), `step` levels over the foot.
        public Vector2Int StepAt(int step) => Tile + Up * step;

        // Step `step` on its own: the one-level flight on its tile.
        public StairFlight Step(int step) => new(StepAt(step), Up, Slope);
    }
}
