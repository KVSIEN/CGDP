using System;
using System.Collections.Generic;
using UnityEngine;

namespace CGD.Level
{
    // One chunked surface per material, each made the first time its material is asked for: the
    // rolling ground of every world in a level (a hidden valley in a cave has the highlands' ground),
    // each look of overgrowth. LevelGeometryBuilder turns each into a part of the level.
    public sealed class MeshesByMaterial<T> where T : class, IChunkedMesh
    {
        private readonly List<(Material material, T mesh)> _meshes = new();
        private readonly Func<T> _make;

        public MeshesByMaterial(Func<T> make) => _make = make;

        // In the order their materials were first asked for.
        public IReadOnlyList<(Material material, T mesh)> Meshes => _meshes;

        // The surface drawn in `material` (null = none), made on first use.
        public T For(Material material)
        {
            foreach ((Material existing, T mesh) in _meshes)
                if (existing == material) return mesh;
            T made = _make();
            _meshes.Add((material, made));
            return made;
        }
    }
}
