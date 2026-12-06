using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace CGD.Level
{
    // Accumulates boxes (and the odd triangular prism, where a floor or a ledge follows a 45°
    // line) into meshes, so a whole level's walls are a handful of renderers and colliders instead
    // of thousands of cube GameObjects. UVs are in metres, which keeps grid/prototype textures
    // the same scale on every face.
    //
    // Given a chunk size, the pieces are split by where their middle stands into square chunks of
    // that size on the floor plan, one mesh each (ToMeshes): a single mesh spanning the level is
    // always in view, so it is never frustum- or occlusion-culled, while chunks behind the camera
    // or behind a wall are skipped.
    public class BoxMeshBuilder
    {
        private sealed class Chunk
        {
            public readonly List<Vector3> Vertices  = new();
            public readonly List<Vector3> Normals   = new();
            public readonly List<Vector2> Uvs       = new();
            public readonly List<int>     Triangles = new();
        }

        private readonly float _chunkSize;
        // In the order first used, so a build's meshes always come out in the same order.
        private readonly List<(Vector2Int Cell, Chunk Chunk)> _chunks = new();
        private readonly Dictionary<Vector2Int, Chunk> _byCell = new();
        private Chunk _current;

        // `chunkSize` in metres; 0 keeps everything in one mesh.
        public BoxMeshBuilder(float chunkSize = 0f) => _chunkSize = Mathf.Max(0f, chunkSize);

        public bool IsEmpty => _chunks.Count == 0;

        public void AddBox(Vector3 center, Vector3 size) => AddBox(center, size, Quaternion.identity);

        // A box turned about its centre (diagonal walls).
        public void AddBox(Vector3 center, Vector3 size, Quaternion rotation)
        {
            _current = ChunkAt(center);
            Vector3 h = size * 0.5f;
            Vector3 up = rotation * Vector3.up, right = rotation * Vector3.right, forward = rotation * Vector3.forward;
            AddFace(center,  up,      right,    forward, h.y, h.x, h.z);
            AddFace(center, -up,      right,   -forward, h.y, h.x, h.z);
            AddFace(center,  right,   forward,  up,      h.x, h.z, h.y);
            AddFace(center, -right,  -forward,  up,      h.x, h.z, h.y);
            AddFace(center,  forward, -right,   up,      h.z, h.x, h.y);
            AddFace(center, -forward,  right,   up,      h.z, h.x, h.y);
        }

        // An upright prism over the triangle a, b, c on the floor plan (x, z in metres), from
        // `bottom` to `top`: a floor slab or a ledge cut at 45°. The corners may come either way round.
        public void AddPrism(Vector2 a, Vector2 b, Vector2 c, float bottom, float top)
        {
            Vector2 middle = (a + b + c) / 3f;
            _current = ChunkAt(new Vector3(middle.x, 0f, middle.y));
            // Turned anticlockwise seen from above, so every face below winds the same way.
            if ((b.x - a.x) * (c.y - a.y) - (b.y - a.y) * (c.x - a.x) < 0f) (b, c) = (c, b);
            Vector3 Low(Vector2 p) => new(p.x, bottom, p.y);
            Vector3 High(Vector2 p) => new(p.x, top, p.y);

            AddTriangle(High(a), High(c), High(b), Vector3.up);
            AddTriangle(Low(a), Low(b), Low(c), Vector3.down);
            AddSide(a, b, Low, High);
            AddSide(b, c, Low, High);
            AddSide(c, a, Low, High);
        }

        // Everything added, as one mesh, whatever the chunk size.
        public Mesh ToMesh(string name)
        {
            var all = new Chunk();
            foreach ((Vector2Int _, Chunk chunk) in _chunks)
            {
                int offset = all.Vertices.Count;
                all.Vertices.AddRange(chunk.Vertices);
                all.Normals.AddRange(chunk.Normals);
                all.Uvs.AddRange(chunk.Uvs);
                foreach (int index in chunk.Triangles) all.Triangles.Add(index + offset);
            }
            return ToMesh(name, all);
        }

        // One mesh per chunk, named after `name` and the chunk's cell.
        public List<Mesh> ToMeshes(string name)
        {
            var meshes = new List<Mesh>(_chunks.Count);
            foreach ((Vector2Int cell, Chunk chunk) in _chunks)
                meshes.Add(ToMesh(_chunks.Count == 1 ? name : $"{name} {cell.x},{cell.y}", chunk));
            return meshes;
        }

        private static Mesh ToMesh(string name, Chunk chunk)
        {
            var mesh = new Mesh { name = name };
            if (chunk.Vertices.Count > 65535) mesh.indexFormat = IndexFormat.UInt32;
            mesh.SetVertices(chunk.Vertices);
            mesh.SetNormals(chunk.Normals);
            mesh.SetUVs(0, chunk.Uvs);
            mesh.SetTriangles(chunk.Triangles, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        private Chunk ChunkAt(Vector3 point)
        {
            Vector2Int cell = _chunkSize > 0f
                ? new Vector2Int(Mathf.FloorToInt(point.x / _chunkSize), Mathf.FloorToInt(point.z / _chunkSize))
                : Vector2Int.zero;
            if (_byCell.TryGetValue(cell, out Chunk chunk)) return chunk;

            chunk = new Chunk();
            _byCell[cell] = chunk;
            _chunks.Add((cell, chunk));
            return chunk;
        }

        // One quad: `normal` faces out, `u`/`v` span it; the half-extents are measured along
        // the normal, u and v respectively.
        private void AddFace(Vector3 center, Vector3 normal, Vector3 u, Vector3 v, float depth, float halfU, float halfV)
        {
            Vector3 faceCenter = center + normal * depth;
            int start = _current.Vertices.Count;

            for (int i = 0; i < 4; i++)
            {
                float su = i == 1 || i == 2 ? 1f : -1f;
                float sv = i >= 2 ? 1f : -1f;
                Vector3 vertex = faceCenter + u * (su * halfU) + v * (sv * halfV);
                _current.Vertices.Add(vertex);
                _current.Normals.Add(normal);
                _current.Uvs.Add(new Vector2(Vector3.Dot(vertex, u), Vector3.Dot(vertex, v)));
            }

            // Clockwise seen from outside (Unity's front face).
            List<int> triangles = _current.Triangles;
            triangles.Add(start);     triangles.Add(start + 2); triangles.Add(start + 1);
            triangles.Add(start);     triangles.Add(start + 3); triangles.Add(start + 2);
        }

        // One upright side of a prism, from `from` to `to` on a triangle turned anticlockwise
        // seen from above, so its outside is on the right.
        private void AddSide(Vector2 from, Vector2 to, System.Func<Vector2, Vector3> low, System.Func<Vector2, Vector3> high)
        {
            Vector2 along = (to - from).normalized;
            var normal = new Vector3(along.y, 0f, -along.x);
            AddTriangle(low(from), high(from), high(to), normal);
            AddTriangle(low(from), high(to), low(to), normal);
        }

        // One triangle, clockwise seen from the side `normal` faces; its UVs are the two axes
        // across that normal, in metres.
        private void AddTriangle(Vector3 a, Vector3 b, Vector3 c, Vector3 normal)
        {
            Vector3 u = Mathf.Abs(normal.y) > 0.5f ? Vector3.right : Vector3.Cross(Vector3.up, normal).normalized;
            Vector3 v = Mathf.Abs(normal.y) > 0.5f ? Vector3.forward : Vector3.up;
            int start = _current.Vertices.Count;
            AddVertex(a);
            AddVertex(b);
            AddVertex(c);
            _current.Triangles.Add(start); _current.Triangles.Add(start + 1); _current.Triangles.Add(start + 2);

            void AddVertex(Vector3 vertex)
            {
                _current.Vertices.Add(vertex);
                _current.Normals.Add(normal);
                _current.Uvs.Add(new Vector2(Vector3.Dot(vertex, u), Vector3.Dot(vertex, v)));
            }
        }
    }
}
