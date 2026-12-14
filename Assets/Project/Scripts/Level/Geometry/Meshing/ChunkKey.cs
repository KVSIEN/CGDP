using UnityEngine;

namespace CGD.Level
{
    // Which mesh a piece of the level goes into: the square chunk of the floor plan it stands in,
    // and the room it belongs to (NoRoom for what every room shares: corridors, stairwells,
    // lintels). Pieces of two rooms never share a mesh, so a room's shell can be hidden on its own
    // (RoomCuller); see ChunkGrid.
    public readonly struct ChunkKey : System.IEquatable<ChunkKey>
    {
        public const int NoRoom = -1;

        public ChunkKey(int room, Vector2Int cell)
        {
            Room = room;
            Cell = cell;
        }

        // The room's map node id, or NoRoom.
        public int        Room { get; }
        public Vector2Int Cell { get; }

        public bool Equals(ChunkKey other) => Room == other.Room && Cell == other.Cell;
        public override bool Equals(object obj) => obj is ChunkKey other && Equals(other);
        public override int GetHashCode() => (Room * 397) ^ Cell.GetHashCode();

        // "3,4", or "#12 3,4" for a room's: how its mesh is named.
        public override string ToString() => Room == NoRoom ? $"{Cell.x},{Cell.y}" : $"#{Room} {Cell.x},{Cell.y}";
    }
}
