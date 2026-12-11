using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace CGD.Level
{
    // Vertex and triangle lists kept per square chunk of the level, a mesh each, for surfaces
    // built vertex by vertex (rolling ground, overgrowth) as BoxMeshBuilder keeps boxes: a single
    // mesh spanning the level is always in view, so it is never culled, while chunks behind the
    // camera or a wall are skipped. Chunks are split as their ChunkGrid says, as BoxMeshBuilder's
    // are: squares of the level's floor plan (x and z), and per room on a grid built by room.
    public sealed class MeshChunks
    {
        public sealed class Chunk
        {
            public readonly List<Vector3> Vertices  = new();
            public readonly List<Vector3> Normals   = new();
            public readonly List<Vector2> Uvs       = new();
            // Empty unless every vertex was given one.
            public readonly List<Color>   Colors    = new();
            public readonly List<int>     Triangles = new();

            public void Add(Vector3 vertex, Vector3 normal, Vector2 uv)
            {
                Vertices.Add(vertex);
                Normals.Add(normal);
                Uvs.Add(uv);
            }

            public void Add(Vector3 vertex, Vector3 normal, Vector2 uv, Color color)
            {
                Add(vertex, normal, uv);
                Colors.Add(color);
            }
        }

        private readonly ChunkGrid _grid;
        private readonly Dictionary<ChunkKey, Chunk> _chunks = new();

        public MeshChunks(ChunkGrid grid) => _grid = grid;

        // Whether any triangle was added.
        public bool IsEmpty
        {
            get
            {
                foreach (Chunk chunk in _chunks.Values)
                    if (chunk.Triangles.Count > 0) return false;
                return true;
            }
        }

        // The chunk a point (metres, in the level's space) falls in, for the grid's current owner.
        public Chunk At(Vector3 point)
        {
            ChunkKey key = _grid.KeyOf(point);
            if (!_chunks.TryGetValue(key, out Chunk chunk)) _chunks[key] = chunk = new Chunk();
            return chunk;
        }

        // A mesh for each chunk with triangles, named after `name` and its ChunkKey.
        public IEnumerable<ChunkMesh> ToMeshes(string name)
        {
            foreach (KeyValuePair<ChunkKey, Chunk> entry in _chunks)
            {
                Chunk chunk = entry.Value;
                if (chunk.Triangles.Count == 0) continue;
                var mesh = new Mesh { name = $"{name} {entry.Key}" };
                if (chunk.Vertices.Count > 65535) mesh.indexFormat = IndexFormat.UInt32;
                mesh.SetVertices(chunk.Vertices);
                mesh.SetNormals(chunk.Normals);
                mesh.SetUVs(0, chunk.Uvs);
                if (chunk.Colors.Count == chunk.Vertices.Count) mesh.SetColors(chunk.Colors);
                mesh.SetTriangles(chunk.Triangles, 0);
                mesh.RecalculateBounds();
                yield return new ChunkMesh(mesh, entry.Key.Room);
            }
        }
    }
}
