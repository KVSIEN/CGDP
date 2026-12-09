using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace CGD.Level
{
    // Accumulates rooms' rolling ground (RoomStructure.HasGround: BIO's highlands) into one mesh:
    // each tile a grid of quads lying on the ground's smooth surface (GroundSurface), so the land
    // slopes from one level to the next where the floor slabs under it step. Neighbouring tiles
    // share their edge heights, and normals come from the surface itself, so it runs on without a
    // seam. Walked on, collided with and in the NavMesh like the floor. UVs are in metres, as
    // BoxMeshBuilder's are.
    public sealed class GroundMeshBuilder
    {
        // Quads along each side of a tile: 3 gives a 1 m grid on 3 m tiles, smooth enough for 1 m levels.
        private const int Samples = 3;
        // Lifts the surface off the slabs under it, so where the two meet they never flicker.
        private const float Lift = 0.01f;

        private readonly List<Vector3> _vertices  = new();
        private readonly List<Vector3> _normals   = new();
        private readonly List<Vector2> _uvs       = new();
        private readonly List<int>     _triangles = new();

        public bool IsEmpty => _triangles.Count == 0;

        public void AddRoom(LevelLayout layout, LevelRoom room)
        {
            if (room.Structure == null || !room.Structure.HasGround) return;
            foreach (Vector2Int tile in room.Footprint.Tiles) AddTile(layout, room, tile);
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

        private void AddTile(LevelLayout layout, LevelRoom room, Vector2Int tile)
        {
            float size = layout.TileSize, deckBase = layout.DeckBase(room.Deck);
            int start = _vertices.Count, side = Samples + 1;
            for (int row = 0; row <= Samples; row++)
                for (int column = 0; column <= Samples; column++)
                {
                    var point = new Vector2(tile.x + (float)column / Samples, tile.y + (float)row / Samples);
                    var vertex = new Vector3(point.x * size, deckBase + HeightAt(room.Structure, point) + Lift, point.y * size);
                    _vertices.Add(vertex);
                    _normals.Add(NormalAt(room.Structure, point, size));
                    _uvs.Add(new Vector2(vertex.x, vertex.z));
                }

            for (int row = 0; row < Samples; row++)
                for (int column = 0; column < Samples; column++)
                {
                    int a = start + row * side + column, b = a + 1, d = a + side, e = d + 1;
                    // Clockwise seen from above (Unity's front face), as BoxMeshBuilder's top faces.
                    _triangles.Add(a); _triangles.Add(e); _triangles.Add(b);
                    _triangles.Add(a); _triangles.Add(d); _triangles.Add(e);
                }
        }

        private static float HeightAt(RoomStructure structure, Vector2 point) =>
            GroundSurface.LevelAt(structure, point) * RoomElevation.StepHeight;

        // From the slope a little either side of the point, in metres.
        private static Vector3 NormalAt(RoomStructure structure, Vector2 point, float tileSize)
        {
            const float Reach = 0.25f;
            float alongX = (HeightAt(structure, point + Vector2.right * Reach) - HeightAt(structure, point - Vector2.right * Reach)) / (2f * Reach * tileSize);
            float alongZ = (HeightAt(structure, point + Vector2.up * Reach) - HeightAt(structure, point - Vector2.up * Reach)) / (2f * Reach * tileSize);
            return new Vector3(-alongX, 1f, -alongZ).normalized;
        }
    }
}
