using System.Collections.Generic;
using UnityEngine;
using Chunk = CGD.Level.MeshChunks.Chunk;

namespace CGD.Level
{
    // Builds rooms' rolling ground (RoomStructure.HasGround: BIO's highlands) as meshes: each tile a
    // grid of quads lying on the ground's surface (GroundSurface, relief included), so the land
    // slopes from one level to the next where the floor slabs under it step. Normals come from the
    // surface itself, so it runs on without a seam. Each vertex carries the ground's blend weights
    // (GroundBlend) for its shader: rock, heather, earth and grass by slope, height and the paths.
    //
    // Each tile is worked out from its own side (its home), so where two tiles disagree along their
    // shared edge (a cliff, more than a level between them) a face is put up between the two
    // heights, seen from either side: the cliff's face. Elsewhere they agree and nothing is added.
    //
    // Like the floors and walls, the ground goes into square chunks of the level (MeshChunks), a
    // mesh each (and apart per room on a grid built by room), so the camera culls what it can't see. Walked on, collided with and in the
    // NavMesh like the floor. UVs are in metres, as BoxMeshBuilder's are.
    public sealed class GroundMeshBuilder : IChunkedMesh
    {
        // Quads along each side of a tile: the relief's own lattice (a 1 m grid on 3 m tiles).
        private const int Samples = GroundRelief.PerTile;
        // Lifts the surface off the slabs under it, so where the two meet they never flicker.
        private const float Lift = 0.01f;
        // Heights closer than this along an edge are one surface: no face between them.
        private const float Seam = 0.001f;

        private readonly MeshChunks _chunks;
        private readonly float[] _near = new float[Samples + 1], _far = new float[Samples + 1];

        // `grid`: how the ground is split into meshes, shared with the rest of its deck.
        public GroundMeshBuilder(ChunkGrid grid) => _chunks = new MeshChunks(grid);

        public bool IsEmpty => _chunks.IsEmpty;

        // The highest level of a room's ground, which its blend reads heights against.
        public static int HighestLevel(LevelRoom room)
        {
            int highest = 0;
            foreach (Vector2Int tile in room.Footprint.Tiles)
                if (room.Structure.IsGround(tile)) highest = Mathf.Max(highest, room.Structure.LevelOf(tile));
            return highest;
        }

        // One tile of a room's ground (RoomStructure.IsGround) and the faces closing it off from its
        // right and upper neighbours. `highest`: HighestLevel of the room.
        public void AddTile(LevelLayout layout, LevelRoom room, Vector2Int tile, int highest)
        {
            Chunk chunk = _chunks.At(new Vector3(tile.x + 0.5f, 0f, tile.y + 0.5f) * layout.TileSize);
            AddSurface(chunk, layout, room, tile, highest);
            AddStep(chunk, layout, room, tile, Vector2Int.right);
            AddStep(chunk, layout, room, tile, Vector2Int.up);
        }

        // A mesh per chunk, named after `name` and the chunk.
        public IEnumerable<ChunkMesh> ToMeshes(string name) => _chunks.ToMeshes(name);

        private static void AddSurface(Chunk chunk, LevelLayout layout, LevelRoom room, Vector2Int tile, int highest)
        {
            float size = layout.TileSize, deckBase = layout.DeckBase(room.Deck);
            int start = chunk.Vertices.Count, side = Samples + 1;
            for (int row = 0; row <= Samples; row++)
                for (int column = 0; column <= Samples; column++)
                {
                    var point = new Vector2(tile.x + (float)column / Samples, tile.y + (float)row / Samples);
                    var vertex = new Vector3(point.x * size, deckBase + GroundSurface.HeightAt(room.Structure, point, tile) + Lift, point.y * size);
                    Vector3 normal = NormalAt(room.Structure, point, tile, size);
                    Color blend = GroundBlend.At(room.Structure, point, normal, GroundSurface.LevelAt(room.Structure, point, tile), highest);
                    chunk.Add(vertex, normal, new Vector2(vertex.x, vertex.z), blend);
                }

            for (int row = 0; row < Samples; row++)
                for (int column = 0; column < Samples; column++)
                {
                    int a = start + row * side + column, b = a + 1, d = a + side, e = d + 1;
                    // Clockwise seen from above (Unity's front face), as BoxMeshBuilder's top faces.
                    chunk.Triangles.Add(a); chunk.Triangles.Add(e); chunk.Triangles.Add(b);
                    chunk.Triangles.Add(a); chunk.Triangles.Add(d); chunk.Triangles.Add(e);
                }
        }

        // The face between a tile and its neighbour a `step` (right or up) on, where the two
        // surfaces part along their shared edge: a strip from one height to the other, faced both ways.
        private void AddStep(Chunk chunk, LevelLayout layout, LevelRoom room, Vector2Int tile, Vector2Int step)
        {
            Vector2Int next = tile + step;
            RoomStructure structure = room.Structure;
            if (!structure.IsGround(next)) return;

            // Along the edge: from its lower or left end to the other.
            Vector2 start = tile + (Vector2)step, along = new Vector2(step.y, step.x);
            bool parted = false;
            for (int i = 0; i <= Samples; i++)
            {
                Vector2 point = start + along * ((float)i / Samples);
                _near[i] = GroundSurface.HeightAt(structure, point, tile);
                _far[i]  = GroundSurface.HeightAt(structure, point, next);
                parted |= Mathf.Abs(_near[i] - _far[i]) > Seam;
            }
            if (!parted) return;

            float size = layout.TileSize, deckBase = layout.DeckBase(room.Deck) + Lift;
            var outward = new Vector3(step.x, 0f, step.y);
            for (int i = 0; i < Samples; i++)
            {
                Vector2 p0 = (start + along * ((float)i / Samples)) * size, p1 = (start + along * ((float)(i + 1) / Samples)) * size;
                var nearA = new Vector3(p0.x, deckBase + _near[i], p0.y);
                var nearB = new Vector3(p1.x, deckBase + _near[i + 1], p1.y);
                var farA  = new Vector3(p0.x, deckBase + _far[i], p0.y);
                var farB  = new Vector3(p1.x, deckBase + _far[i + 1], p1.y);
                AddQuad(chunk, nearA, nearB, farB, farA, outward);
                AddQuad(chunk, nearA, nearB, farB, farA, -outward);
            }
        }

        // Two triangles over a quad, wound so their front faces `normal`.
        private static void AddQuad(Chunk chunk, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 normal)
        {
            int start = chunk.Vertices.Count;
            // UVs in metres along the face and up it, so a texture runs the same way on every face.
            chunk.Add(a, normal, new Vector2(a.x + a.z, a.y), GroundBlend.Face);
            chunk.Add(b, normal, new Vector2(b.x + b.z, b.y), GroundBlend.Face);
            chunk.Add(c, normal, new Vector2(c.x + c.z, c.y), GroundBlend.Face);
            chunk.Add(d, normal, new Vector2(d.x + d.z, d.y), GroundBlend.Face);
            // From the diagonals, which keep the quad's turn even where one end closes to a point.
            bool facing = Vector3.Dot(Vector3.Cross(c - a, d - b), normal) >= 0f;
            int i1 = facing ? 1 : 2, i2 = facing ? 2 : 1;
            chunk.Triangles.Add(start); chunk.Triangles.Add(start + i1); chunk.Triangles.Add(start + i2);
            int j1 = facing ? 2 : 3, j2 = facing ? 3 : 2;
            chunk.Triangles.Add(start); chunk.Triangles.Add(start + j1); chunk.Triangles.Add(start + j2);
        }

        // From the slope a little either side of the point, in metres, seen from the tile's own side.
        private static Vector3 NormalAt(RoomStructure structure, Vector2 point, Vector2Int home, float tileSize)
        {
            const float Reach = 0.25f;
            float alongX = (GroundSurface.HeightAt(structure, point + Vector2.right * Reach, home) - GroundSurface.HeightAt(structure, point - Vector2.right * Reach, home)) / (2f * Reach * tileSize);
            float alongZ = (GroundSurface.HeightAt(structure, point + Vector2.up * Reach, home) - GroundSurface.HeightAt(structure, point - Vector2.up * Reach, home)) / (2f * Reach * tileSize);
            return new Vector3(-alongX, 1f, -alongZ).normalized;
        }
    }
}
