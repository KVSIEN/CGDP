using System.Collections.Generic;
using UnityEngine;

namespace CGD.Level
{
    // A tuft of grass for ground cover: blades fanned out round its foot, each a tapering pair of
    // triangles leaning a little outward, 1 m tall (scaled to each tuft's height). Built once per
    // level from a blade count; no art needed. Normals point up and out, so the tuft is lit like
    // the ground it stands on rather than like flat cards.
    public static class GrassTuftMesh
    {
        private const float Width = 0.07f, Lean = 0.25f, Spread = 0.12f;

        public static Mesh Build(int blades)
        {
            blades = Mathf.Max(1, blades);
            var vertices = new List<Vector3>();
            var normals = new List<Vector3>();
            var triangles = new List<int>();
            for (int i = 0; i < blades; i++)
            {
                // Spread round the foot by the golden angle, so no two blades line up.
                float turn = i * 137.5f * Mathf.Deg2Rad;
                var outward = new Vector3(Mathf.Cos(turn), 0f, Mathf.Sin(turn));
                var across = new Vector3(-outward.z, 0f, outward.x) * (Width * 0.5f);
                Vector3 foot = outward * (Spread * ((i % 3) / 2f));
                float height = 1f - 0.25f * (i % 2);
                Vector3 tip = foot + outward * Lean + Vector3.up * height;
                Vector3 normal = (Vector3.up + outward * 0.5f).normalized;

                int start = vertices.Count;
                vertices.Add(foot - across);
                vertices.Add(foot + across);
                vertices.Add(Vector3.Lerp(foot, tip, 0.5f) - across * 0.6f);
                vertices.Add(Vector3.Lerp(foot, tip, 0.5f) + across * 0.6f);
                vertices.Add(tip);
                for (int v = 0; v < 5; v++) normals.Add(normal);
                triangles.AddRange(new[] { start, start + 2, start + 1, start + 1, start + 2, start + 3, start + 2, start + 4, start + 3 });
            }

            var mesh = new Mesh { name = "GrassTuft" };
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
