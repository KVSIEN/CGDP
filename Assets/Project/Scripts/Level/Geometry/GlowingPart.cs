using UnityEngine;
using UnityEngine.Rendering;

namespace CGD.Level
{
    // A lit-up piece of a generated level that is only seen, never collided with: door signs,
    // the room overview's outlines, floor stripes. One GameObject per colour, its material a copy
    // of `template` in that colour, glowing (emission) at `gain` times it; a chunked builder
    // (BoxMeshBuilder) gives it a child per chunk, culled one by one. A glow casts no shadow.
    public static class GlowingPart
    {
        public const float DefaultGain = 2f;

        public static GameObject Create(string name, BoxMeshBuilder builder, Material template, Color color, string label,
                                        GeneratedAssets assets, Transform parent, float gain = DefaultGain)
        {
            var material = assets.Track(new Material(template) { name = $"{template.name} ({label})", color = color });
            material.EnableKeyword("_EMISSION");
            material.SetColor("_EmissionColor", color * gain);

            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            foreach (ChunkMesh chunkMesh in builder.ToMeshes(name))
            {
                Mesh mesh = chunkMesh.Mesh;
                var chunk = new GameObject(mesh.name, typeof(MeshFilter), typeof(MeshRenderer));
                chunk.transform.SetParent(go.transform, false);
                chunk.GetComponent<MeshFilter>().sharedMesh = assets.Track(mesh);
                var renderer = chunk.GetComponent<MeshRenderer>();
                renderer.sharedMaterial = material;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
            }
            return go;
        }
    }
}
