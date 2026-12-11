using UnityEngine;

namespace CGD.Level
{
    // One chunk's mesh from a chunked builder (BoxMeshBuilder, MeshChunks), and the room it belongs
    // to (ChunkKey.NoRoom for a shared one).
    public readonly struct ChunkMesh
    {
        public ChunkMesh(Mesh mesh, int room)
        {
            Mesh = mesh;
            Room = room;
        }

        public Mesh Mesh { get; }
        public int  Room { get; }
    }
}
