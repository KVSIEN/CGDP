using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace CGD.Level
{
    // Vertex and triangle lists kept per square chunk of the level, a mesh each, for surfaces
    // built vertex by vertex (rolling ground, overgrowth) as BoxMeshBuilder keeps boxes: a single
    // mesh spanning the level is always in view, so it is never culled, while chunks behind the
    // camera or a wall are skipped. Chunks are squares of the level's floor plan (x and z), as
    // BoxMeshBuilder's are.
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

        private readonly float _chunkSize;
        private readonly Dictionary<Vector2Int, Chunk> _chunks = new();

        // `chunkSize` in metres; 0 keeps everything in one chunk.
        public MeshChunks(float chunkSize) => _chunkSize = Mathf.Max(0f, chunkSize);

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

        // The chunk a point (metres, in the level's space) falls in.
        public Chunk At(Vector3 point)
        {
            Vector2Int key = _chunkSize > 0f
                ? new Vector2Int(Mathf.FloorToInt(point.x / _chunkSize), Mathf.FloorToInt(point.z / _chunkSize))
                : Vector2Int.zero;
            if (!_chunks.TryGetValue(key, out Chunk chunk)) _chunks[key] = chunk = new Chunk();
            return chunk;
        }

        // A mesh for each chunk with triangles, named `name` and the chunk.
        public IEnumerable<Mesh> ToMeshes(string name)
        {
            foreach (KeyValuePair<Vector2Int, Chunk> entry in _chunks)
            {
                Chunk chunk = entry.Value;
                if (chunk.Triangles.Count == 0) continue;
                var mesh = new Mesh { name = $"{name}_{entry.Key.x}_{entry.Key.y}" };
                if (chunk.Vertices.Count > 65535) mesh.indexFormat = IndexFormat.UInt32;
                mesh.SetVertices(chunk.Vertices);
                mesh.SetNormals(chunk.Normals);
                mesh.SetUVs(0, chunk.Uvs);
                if (chunk.Colors.Count == chunk.Vertices.Count) mesh.SetColors(chunk.Colors);
                mesh.SetTriangles(chunk.Triangles, 0);
                mesh.RecalculateBounds();
                yield return mesh;
            }
        }
    }
}
