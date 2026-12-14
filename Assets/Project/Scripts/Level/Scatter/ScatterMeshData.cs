using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace CGD.Level
{
    // The vertices of scattered elements as the CGD/Level/Scatter shader reads them, gathered
    // before becoming a mesh:
    //   colour      rgb the element's colour at the vertex, a how far the wind moves it (0 the foot)
    //   texcoord 0  x along its length (0 foot, 1 tip), y its rank (0–1, the order elements drop
    //               out with distance and the phase of its flutter), z flutter, w its length in metres
    //   texcoord 1  rgb light it gives off, a how much it is lit like the ground (ScatterElement)
    // Normals are left to the mesh: worked out from the faces once every element is in.
    public sealed class ScatterMeshData
    {
        private readonly List<Vector3> _positions = new();
        private readonly List<Color>   _colors    = new();
        private readonly List<Vector4> _shape     = new();
        private readonly List<Vector4> _light     = new();
        private readonly List<int>     _triangles = new();

        public int VertexCount => _positions.Count;
        public int TriangleCount => _triangles.Count / 3;

        public int AddVertex(Vector3 position, Color color, Vector4 shape, Vector4 light)
        {
            _positions.Add(position);
            _colors.Add(color);
            _shape.Add(shape);
            _light.Add(light);
            return _positions.Count - 1;
        }

        public void AddTriangle(int a, int b, int c)
        {
            _triangles.Add(a);
            _triangles.Add(b);
            _triangles.Add(c);
        }

        public Mesh ToMesh(string name)
        {
            var mesh = new Mesh { name = name };
            if (_positions.Count > ushort.MaxValue) mesh.indexFormat = IndexFormat.UInt32;
            mesh.SetVertices(_positions);
            mesh.SetColors(_colors);
            mesh.SetUVs(0, _shape);
            mesh.SetUVs(1, _light);
            mesh.SetTriangles(_triangles, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            // The wind sways the tips out past where they were built.
            Bounds bounds = mesh.bounds;
            bounds.Expand(new Vector3(bounds.size.y, 0f, bounds.size.y));
            mesh.bounds = bounds;
            return mesh;
        }
    }
}
