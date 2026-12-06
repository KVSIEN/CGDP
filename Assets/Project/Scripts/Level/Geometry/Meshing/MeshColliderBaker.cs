using System.Collections.Generic;
using Unity.Collections;
using Unity.Jobs;
using UnityEngine;

namespace CGD.Level
{
    // Gives a batch of generated meshes their MeshColliders, cooking them all at once across
    // worker threads (Physics.BakeMesh in a job) instead of one after another on the main thread
    // as each collider is assigned: cooking is most of the cost of a level's collision, and a level
    // has a few hundred chunks. A collider assigned a mesh already baked with its own cooking
    // options reuses that data instead of cooking again.
    public sealed class MeshColliderBaker
    {
        // MeshCollider's own default options, set on every collider so the baked data is reused.
        private const MeshColliderCookingOptions Cooking =
            MeshColliderCookingOptions.CookForFasterSimulation | MeshColliderCookingOptions.EnableMeshCleaning |
            MeshColliderCookingOptions.WeldColocatedVertices | MeshColliderCookingOptions.UseFastMidphase;

        private readonly List<(MeshCollider Collider, Mesh Mesh)> _pending = new();

        // `collider` gets `mesh` at the next Bake.
        public void Add(MeshCollider collider, Mesh mesh) => _pending.Add((collider, mesh));

        public void Bake()
        {
            if (_pending.Count == 0) return;

            var meshIds = new NativeArray<int>(_pending.Count, Allocator.TempJob);
            try
            {
                for (int i = 0; i < _pending.Count; i++) meshIds[i] = _pending[i].Mesh.GetInstanceID();
                new BakeJob { MeshIds = meshIds }.Schedule(meshIds.Length, 1).Complete();
            }
            finally
            {
                meshIds.Dispose();
            }

            foreach ((MeshCollider collider, Mesh mesh) in _pending)
            {
                if (collider == null) continue;
                collider.cookingOptions = Cooking;
                collider.sharedMesh = mesh;
            }
            _pending.Clear();
        }

        private struct BakeJob : IJobParallelFor
        {
            [ReadOnly] public NativeArray<int> MeshIds;

            public void Execute(int index) => Physics.BakeMesh(MeshIds[index], false, Cooking);
        }
    }
}
