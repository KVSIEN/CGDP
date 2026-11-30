using UnityEngine;

namespace CGD.Level
{
    // One tile of a gallery's stair (Gallery): a flight climbing a level toward Up, its foot Step
    // levels above the floor, on a solid block that high.
    public readonly struct GalleryFlight
    {
        public GalleryFlight(Vector2Int tile, Vector2Int up, int step)
        {
            Tile = tile;
            Up   = up;
            Step = step;
        }

        public Vector2Int Tile { get; }
        public Vector2Int Up   { get; }
        public int        Step { get; }
    }
}
