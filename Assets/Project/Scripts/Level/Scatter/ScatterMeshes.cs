using System.Collections.Generic;
using CGD.Core;
using UnityEngine;

namespace CGD.Level
{
    // The cluster meshes of the elements a field draws, one per element and variant, built on
    // first use and rebuilt when the element changes in the inspector (ScatterElement.Version),
    // so a field reshapes live. Owned by whatever draws them; Clear destroys them.
    public sealed class ScatterMeshes
    {
        private sealed class Built
        {
            public Mesh Mesh;
            public int Version;
        }

        private readonly Dictionary<(ScatterElement, int), Built> _built = new();

        public Mesh Get(ScatterElement element, int variant)
        {
            variant %= element.Variants;
            var key = (element, variant);
            if (_built.TryGetValue(key, out Built built) && built.Version == element.Version) return built.Mesh;

            if (built != null) Release(built.Mesh);
            built = new Built { Mesh = BuildCluster(element, variant), Version = element.Version };
            _built[key] = built;
            return built.Mesh;
        }

        // One cluster at the origin, the same for an element and variant every time.
        public static Mesh BuildCluster(ScatterElement element, int variant)
        {
            var data = new ScatterMeshData();
            var random = new RandomStream(Seed.From(variant).Derive(element.name));
            ScatterClusterBuilder.AddCluster(data, element, random, Vector3.zero, 0f, 1f);
            return data.ToMesh($"{element.name} {variant}");
        }

        public void Clear()
        {
            foreach (Built built in _built.Values) Release(built.Mesh);
            _built.Clear();
        }

        public static void Release(Mesh mesh)
        {
            if (mesh == null) return;
            if (Application.isPlaying) Object.Destroy(mesh);
            else                       Object.DestroyImmediate(mesh);
        }
    }
}
