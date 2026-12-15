using UnityEngine;

namespace CGD.Level
{
    // An inner wall on the edge between Tile and Tile + Side. Side is always up or right,
    // so each edge has exactly one representation. A doorway through a wall is one too: its
    // Height is how tall the opening is. A wall may have a window or a crawlspace cut through
    // it (Gap): still a wall to walk round, but not to every eye. A low wall may be drawn as a
    // piece of its own (Look: a field's wooden fence) rather than a plain box.
    public readonly struct PartitionEdge
    {
        public PartitionEdge(Vector2Int a, Vector2Int b, float height, bool dividesZones = true, bool hasDoor = false,
                             WallGap gap = WallGap.None, GameObject look = null)
        {
            bool aFirst = a.x < b.x || a.y < b.y;
            Tile         = aFirst ? a : b;
            Side         = aFirst ? b - a : a - b;
            Height       = height;
            DividesZones = dividesZones;
            HasDoor      = hasDoor;
            Gap          = gap;
            Look         = look;
        }

        // The same wall with `gap` cut through it.
        public PartitionEdge WithGap(WallGap gap) => new(Tile, Other, Height, DividesZones, HasDoor, gap, Look);

        public Vector2Int Tile   { get; }
        public Vector2Int Side   { get; }
        public Vector2Int Other  => Tile + Side;
        public float      Height { get; }    // metres; 0 = the room's full wall height
        // Whether the wall's line across the room cuts it into zones (a kitchen wall does; a
        // crumbled wall stub or an office partition inside a maze doesn't).
        public bool       DividesZones { get; }
        // Whether a door is hung in the doorway (an office's own), or it is left a bare gap.
        public bool       HasDoor { get; }
        public WallGap    Gap { get; }
        // What the wall is drawn as, a kit piece a tile long scaled to the edge (a fence); null = a box.
        public GameObject Look { get; }
    }
}
