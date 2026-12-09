using UnityEngine;

namespace CGD.Level
{
    // A prop a structure rule stands at a set spot, rather than one the furnisher places: a gate
    // over a shrine's path. It takes no floor itself; the rule keeps the floor it needs clear.
    // Position is in tile units (tile corners are whole numbers), on the floor of the tile it is in.
    public readonly struct StructureFixture
    {
        public StructureFixture(Vector2 position, Vector2Int facing, GameObject prefab)
        {
            Position = position;
            Facing   = facing;
            Prefab   = prefab;
        }

        public Vector2    Position { get; }
        // The way the prefab's +Z turns: along a path, the way it runs.
        public Vector2Int Facing   { get; }
        public GameObject Prefab   { get; }
    }
}
