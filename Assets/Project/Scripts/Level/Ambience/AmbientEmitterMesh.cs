using System.Collections.Generic;
using CGD.Core;
using UnityEngine;

namespace CGD.Level
{
    // The shape a layer of a room's air is emitted from (AmbientParticles): a flat square over each
    // floor tile, stacked in slices through the layer's band of height above that tile's own floor.
    // Every square is one tile, so each part of the floor gets its share of particles, raised
    // floors, terraces and rolling ground included, and no particle starts outside the room's
    // footprint or under its floor. Never drawn.
    public static class AmbientEmitterMesh
    {
        // The most metres between slices.
        private const float SliceSpacing = 1.5f;
        private const int MaxSlices = 4;
        // Keeps a 16-bit index buffer: an open highland emits from a random part of its tiles.
        private const int MaxSquares = 16000;
        // Under a ceiling, nothing starts closer to it than this.
        private const float CeilingClearance = 0.25f;

        // How far a particle may start from its slice, either way, to fill the band between slices
        // without leaving it.
        public static float Spread(float lowest, float highest)
        {
            float band = highest - lowest;
            return band / SlicesFor(band) * 0.5f;
        }

        private static int SlicesFor(float band) => Mathf.Clamp(Mathf.CeilToInt(band / SliceSpacing), 1, MaxSlices);

        // `floors`: the middle of each floor tile, in the space the mesh is used in. `ceiling`: the
        // top of the room's walls in that space, or null for a room open to the sky. Null when no
        // tile has room for the band.
        public static Mesh Build(IReadOnlyList<Vector3> floors, float tileSize, float lowest, float highest,
                                 float? ceiling, RandomStream random)
        {
            var bands = new List<(Vector3 floor, float bottom, int slices, float spacing)>();
            int squares = 0;
            foreach (Vector3 floor in floors)
            {
                float bottom = floor.y + lowest;
                float top    = floor.y + highest;
                if (ceiling.HasValue) top = Mathf.Min(top, ceiling.Value - CeilingClearance);
                if (top < bottom) continue;

                int slices = SlicesFor(top - bottom);
                bands.Add((floor, bottom, slices, (top - bottom) / slices));
                squares += slices;
            }
            if (squares == 0) return null;

            float keep = Mathf.Min(1f, MaxSquares / (float)squares);
            var vertices  = new List<Vector3>();
            var triangles = new List<int>();
            float half = tileSize * 0.5f;
            foreach ((Vector3 floor, float bottom, int slices, float spacing) in bands)
                for (int slice = 0; slice < slices; slice++)
                {
                    if (keep < 1f && !random.Chance(keep)) continue;
                    AddSquare(vertices, triangles, new Vector3(floor.x, bottom + spacing * (slice + 0.5f), floor.z), half);
                }
            if (vertices.Count == 0) return null;

            var mesh = new Mesh { name = "Ambient Emitter" };
            mesh.SetVertices(vertices);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        private static void AddSquare(List<Vector3> vertices, List<int> triangles, Vector3 middle, float half)
        {
            int first = vertices.Count;
            vertices.Add(middle + new Vector3(-half, 0f, -half));
            vertices.Add(middle + new Vector3(-half, 0f,  half));
            vertices.Add(middle + new Vector3( half, 0f,  half));
            vertices.Add(middle + new Vector3( half, 0f, -half));
            triangles.Add(first); triangles.Add(first + 1); triangles.Add(first + 2);
            triangles.Add(first); triangles.Add(first + 2); triangles.Add(first + 3);
        }
    }
}
