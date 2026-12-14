using System;
using UnityEngine;

namespace CGD.Level
{
    // How a level's chunked surfaces are split into meshes: into square chunks of the floor plan
    // (x and z), so the camera culls the ones behind it or behind a wall, and, when built by room,
    // apart per room too, so a room's whole shell can be hidden while it can't be seen (RoomCuller).
    //
    // Builders sharing one grid (a deck's solids, its ceilings, ground and overgrowth) share its
    // owner: whatever is added inside `using (grid.OwnedBy(room))` goes to that room's meshes, and
    // anything else to the shared ones. Built by room or not, every piece lands where it would
    // have anyway; only which mesh holds it changes.
    public sealed class ChunkGrid
    {
        private readonly float _chunkSize;
        private readonly bool _byRoom;

        // `chunkSize` in metres; 0 keeps everything in one chunk. `byRoom`: keep rooms' pieces
        // apart (only worth it when something hides rooms; it costs a few more meshes).
        public ChunkGrid(float chunkSize, bool byRoom = false)
        {
            _chunkSize = Mathf.Max(0f, chunkSize);
            _byRoom    = byRoom;
        }

        // The room pieces added now belong to (ChunkKey.NoRoom: shared).
        public int Room { get; private set; } = ChunkKey.NoRoom;

        // The mesh a piece standing at `point` (metres, in the level's space) goes into.
        public ChunkKey KeyOf(Vector3 point)
        {
            Vector2Int cell = _chunkSize > 0f
                ? new Vector2Int(Mathf.FloorToInt(point.x / _chunkSize), Mathf.FloorToInt(point.z / _chunkSize))
                : Vector2Int.zero;
            return new ChunkKey(Room, cell);
        }

        // Until disposed, pieces belong to `room` (null: shared); nests, putting the outer owner back.
        public Scope OwnedBy(LevelRoom room) => OwnedBy(room != null ? room.Node.Id : ChunkKey.NoRoom);

        public Scope OwnedBy(int room)
        {
            var scope = new Scope(this, Room);
            if (_byRoom) Room = room;
            return scope;
        }

        public readonly struct Scope : IDisposable
        {
            private readonly ChunkGrid _grid;
            private readonly int _previous;

            public Scope(ChunkGrid grid, int previous)
            {
                _grid     = grid;
                _previous = previous;
            }

            public void Dispose()
            {
                if (_grid != null) _grid.Room = _previous;
            }
        }
    }
}
