using System.Collections.Generic;
using UnityEngine;
using Chunk = CGD.Level.MeshChunks.Chunk;

namespace CGD.Level
{
    // Builds rooms' overgrowth as meshes, in square chunks of the level (MeshChunks) so the camera
    // culls what it can't see: each overgrown tile a grid of quads at the
    // field's samples, lying on that tile's floor. Neighbouring tiles share their edge samples,
    // and their normals come from the field itself, so the surface runs on across tiles without
    // a seam. Quads with no growth at any corner are left out: the floor shows there. UVs are in
    // metres, as BoxMeshBuilder's are.
    public sealed class OvergrowthMeshBuilder : IChunkedMesh
    {
        // Lifts the growth off the floor it lies on, so where it thins to nothing the two never flicker.
        private const float Lift = 0.02f;

        private readonly MeshChunks _chunks;

        // `chunkSize`: metres across each chunk (LevelBuildSettings › Geometry Chunk Size).
        public OvergrowthMeshBuilder(float chunkSize) => _chunks = new MeshChunks(chunkSize);

        public bool IsEmpty => _chunks.IsEmpty;

        // One field of a room's growth (LevelRoom.Overgrowths).
        public void AddField(LevelLayout layout, LevelRoom room, OvergrowthField field)
        {
            foreach (Vector2Int tile in room.Footprint.Tiles)
                if (field.Covers(tile)) AddTile(layout, room.Deck, field, tile);
        }

        public IEnumerable<Mesh> ToMeshes(string name) => _chunks.ToMeshes(name);

        private void AddTile(LevelLayout layout, int deck, OvergrowthField field, Vector2Int tile)
        {
            int samples = field.SamplesPerTile, side = samples + 1;
            float spacing = layout.TileSize / samples, floor = layout.FloorHeight(deck, tile);
            Vector2Int corner = field.CornerOf(tile);
            Chunk chunk = _chunks.At(new Vector3(tile.x + 0.5f, 0f, tile.y + 0.5f) * layout.TileSize);
            int start = chunk.Vertices.Count;

            for (int row = 0; row <= samples; row++)
                for (int column = 0; column <= samples; column++)
                {
                    int c = corner.x + column, r = corner.y + row;
                    var vertex = new Vector3((tile.x + (float)column / samples) * layout.TileSize,
                                             floor + field.HeightAt(c, r) + Lift,
                                             (tile.y + (float)row / samples) * layout.TileSize);
                    chunk.Add(vertex, NormalAt(field, c, r, spacing), new Vector2(vertex.x, vertex.z));
                }

            for (int row = 0; row < samples; row++)
                for (int column = 0; column < samples; column++)
                {
                    int c = corner.x + column, r = corner.y + row;
                    if (field.HeightAt(c, r) <= 0f && field.HeightAt(c + 1, r) <= 0f
                        && field.HeightAt(c, r + 1) <= 0f && field.HeightAt(c + 1, r + 1) <= 0f) continue;

                    int a = start + row * side + column, b = a + 1, d = a + side, e = d + 1;
                    // Clockwise seen from above (Unity's front face), as BoxMeshBuilder's top faces.
                    chunk.Triangles.Add(a); chunk.Triangles.Add(e); chunk.Triangles.Add(b);
                    chunk.Triangles.Add(a); chunk.Triangles.Add(d); chunk.Triangles.Add(e);
                }
        }

        // From the slope across the samples either side.
        private static Vector3 NormalAt(OvergrowthField field, int column, int row, float spacing)
        {
            float alongX = (field.HeightAt(column + 1, row) - field.HeightAt(column - 1, row)) / (2f * spacing);
            float alongZ = (field.HeightAt(column, row + 1) - field.HeightAt(column, row - 1)) / (2f * spacing);
            return new Vector3(-alongX, 1f, -alongZ).normalized;
        }
    }
}
