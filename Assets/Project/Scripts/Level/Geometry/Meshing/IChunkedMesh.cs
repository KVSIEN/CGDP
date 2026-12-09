using System.Collections.Generic;
using UnityEngine;

namespace CGD.Level
{
    // A surface built in square chunks of the level (MeshChunks), a mesh each, drawn in one material:
    // rolling ground (GroundMeshBuilder), overgrowth (OvergrowthMeshBuilder). Grouped by material in
    // MeshesByMaterial.
    public interface IChunkedMesh
    {
        bool IsEmpty { get; }

        // A mesh per chunk, named after `name` and the chunk.
        IEnumerable<Mesh> ToMeshes(string name);
    }
}
