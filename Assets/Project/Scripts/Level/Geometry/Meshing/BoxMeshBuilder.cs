using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace CGD.Level
{
    // Collects boxes (and the odd triangular prism, where a floor or a ledge follows a 45° line)
    // as faces and turns them into meshes, so a whole level's walls are a handful of renderers and
    // colliders instead of thousands of cube GameObjects. UVs are in metres, which keeps
    // grid/prototype textures the same scale on every face.
    //
    // Building a level's geometry:
    //   1. pieces are added (AddBox, AddPrism; floor and ceiling tiles through TileSlabs first,
    //      which merges them into as few boxes as it can);
    //   2. faces pressed against another solid's are hidden (HiddenFaceCuller);
    //   3. ToMeshes turns the faces left into meshes.
    //
    // Given a chunk size, each piece goes to the square chunk of that size its middle stands in,
    // one mesh per chunk: a single mesh spanning the level is always in view, so it is never
    // frustum- or occlusion-culled, while chunks behind the camera or behind a wall are skipped.
    public class BoxMeshBuilder
    {
        private readonly float _chunkSize;
        private readonly List<BoxFace> _faces = new();
        private readonly List<Vector2Int> _cells = new();
        private readonly HashSet<int> _hidden = new();

        // `chunkSize` in metres; 0 keeps everything in one mesh.
        public BoxMeshBuilder(float chunkSize = 0f) => _chunkSize = Mathf.Max(0f, chunkSize);

        public bool IsEmpty => _faces.Count == _hidden.Count;

        public IReadOnlyList<BoxFace> Faces => _faces;

        // Leaves face `index` (of Faces) out of the meshes.
        public void Hide(int index) => _hidden.Add(index);

        // The chunk a point (in the builder's space, metres) falls in.
        public Vector2Int ChunkOf(Vector3 point) => _chunkSize > 0f
            ? new Vector2Int(Mathf.FloorToInt(point.x / _chunkSize), Mathf.FloorToInt(point.z / _chunkSize))
            : Vector2Int.zero;

        public void AddBox(Vector3 center, Vector3 size) => AddBox(center, size, Quaternion.identity);

        // A box turned about its centre (diagonal walls).
        public void AddBox(Vector3 center, Vector3 size, Quaternion rotation)
        {
            Vector2Int cell = ChunkOf(center);
            Vector3 h = size * 0.5f;
            Vector3 up = rotation * Vector3.up, right = rotation * Vector3.right, forward = rotation * Vector3.forward;
            AddBoxFace(cell, center,  up,      right,    forward, h.y, h.x, h.z);
            AddBoxFace(cell, center, -up,      right,   -forward, h.y, h.x, h.z);
            AddBoxFace(cell, center,  right,   forward,  up,      h.x, h.z, h.y);
            AddBoxFace(cell, center, -right,  -forward,  up,      h.x, h.z, h.y);
            AddBoxFace(cell, center,  forward, -right,   up,      h.z, h.x, h.y);
            AddBoxFace(cell, center, -forward,  right,   up,      h.z, h.x, h.y);
        }

        // An upright prism over the triangle a, b, c on the floor plan (x, z in metres), from
        // `bottom` to `top`: a floor slab or a ledge cut at 45°. The corners may come either way round.
        public void AddPrism(Vector2 a, Vector2 b, Vector2 c, float bottom, float top)
        {
            Vector2 middle = (a + b + c) / 3f;
            Vector2Int cell = ChunkOf(new Vector3(middle.x, 0f, middle.y));
            // Turned anticlockwise seen from above, so every face below winds the same way.
            if ((b.x - a.x) * (c.y - a.y) - (b.y - a.y) * (c.x - a.x) < 0f) (b, c) = (c, b);
            Vector3 Low(Vector2 p) => new(p.x, bottom, p.y);
            Vector3 High(Vector2 p) => new(p.x, top, p.y);

            Add(cell, BoxFace.Triangle(High(a), High(c), High(b), Vector3.up, Vector3.right, Vector3.forward));
            Add(cell, BoxFace.Triangle(Low(a), Low(b), Low(c), Vector3.down, Vector3.right, Vector3.forward));
            AddPrismSide(cell, Low(a), High(a), High(b), Low(b));
            AddPrismSide(cell, Low(b), High(b), High(c), Low(c));
            AddPrismSide(cell, Low(c), High(c), High(a), Low(a));
        }

        // One mesh per chunk, named after `name` and the chunk's cell; the hidden faces left out.
        public List<Mesh> ToMeshes(string name)
        {
            var chunks = new Dictionary<Vector2Int, MeshBuffers>();
            var order = new List<Vector2Int>();
            for (int i = 0; i < _faces.Count; i++)
            {
                if (_hidden.Contains(i)) continue;
                if (!chunks.TryGetValue(_cells[i], out MeshBuffers buffers))
                {
                    chunks[_cells[i]] = buffers = new MeshBuffers();
                    order.Add(_cells[i]);
                }
                buffers.Add(_faces[i]);
            }

            var meshes = new List<Mesh>(order.Count);
            foreach (Vector2Int cell in order)
                meshes.Add(chunks[cell].ToMesh(order.Count == 1 ? name : $"{name} {cell.x},{cell.y}"));
            return meshes;
        }

        private void Add(Vector2Int cell, BoxFace face)
        {
            _faces.Add(face);
            _cells.Add(cell);
        }

        // One side of a box: `normal` faces out, `u`/`v` span it; the half-extents are measured
        // along the normal, u and v respectively.
        private void AddBoxFace(Vector2Int cell, Vector3 center, Vector3 normal, Vector3 u, Vector3 v, float depth, float halfU, float halfV)
        {
            Vector3 middle = center + normal * depth;
            Vector3 alongU = u * halfU, alongV = v * halfV;
            // Clockwise seen from outside.
            Add(cell, BoxFace.Quad(middle - alongU - alongV, middle - alongU + alongV, middle + alongU + alongV, middle + alongU - alongV,
                                   normal, u, v));
        }

        // One upright side of a prism, its corners clockwise seen from outside (the bottom and top of
        // one edge, then of the next). Its UVs run along the side and up.
        private void AddPrismSide(Vector2Int cell, Vector3 lowFrom, Vector3 highFrom, Vector3 highTo, Vector3 lowTo)
        {
            Vector3 along = (lowTo - lowFrom).normalized;
            var normal = new Vector3(along.z, 0f, -along.x);
            Add(cell, BoxFace.Quad(lowFrom, highFrom, highTo, lowTo, normal, Vector3.Cross(Vector3.up, normal).normalized, Vector3.up));
        }

        // The vertices and triangles of one chunk's mesh: each face has corners of its own, so
        // its normal stays flat.
        private sealed class MeshBuffers
        {
            private readonly List<Vector3> _vertices  = new();
            private readonly List<Vector3> _normals   = new();
            private readonly List<Vector2> _uvs       = new();
            private readonly List<int>     _triangles = new();

            public void Add(BoxFace face)
            {
                int start = _vertices.Count;
                for (int i = 0; i < face.CornerCount; i++)
                {
                    Vector3 corner = face.Corner(i);
                    _vertices.Add(corner);
                    _normals.Add(face.Normal);
                    _uvs.Add(new Vector2(Vector3.Dot(corner, face.U), Vector3.Dot(corner, face.V)));
                }
                // A fan from the first corner: one triangle, or two for a quad.
                for (int i = 1; i < face.CornerCount - 1; i++)
                {
                    _triangles.Add(start);
                    _triangles.Add(start + i);
                    _triangles.Add(start + i + 1);
                }
            }

            public Mesh ToMesh(string name)
            {
                var mesh = new Mesh { name = name };
                if (_vertices.Count > 65535) mesh.indexFormat = IndexFormat.UInt32;
                mesh.SetVertices(_vertices);
                mesh.SetNormals(_normals);
                mesh.SetUVs(0, _uvs);
                mesh.SetTriangles(_triangles, 0);
                mesh.RecalculateBounds();
                return mesh;
            }
        }
    }
}
