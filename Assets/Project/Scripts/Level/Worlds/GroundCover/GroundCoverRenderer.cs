using System.Collections.Generic;
using CGD.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace CGD.Level
{
    // Draws the ground cover of every room that has some (GroundCoverPlanner), instanced: a few
    // draw calls of up to 1023 tufts each rather than thousands of objects. A room's tufts are
    // skipped while the RoomCuller hides the room, and batches farther from the camera than the
    // profile's draw distance aren't sent. Casts no shadows. Added by LevelBuilder.
    public class GroundCoverRenderer : MonoBehaviour
    {
        private const int BatchSize = 1023;

        private sealed class Batch
        {
            public int Room;
            public Mesh Mesh;
            public Material Material;
            public float DrawDistance;
            public Matrix4x4[] Matrices;
            public Bounds Bounds;
        }

        private readonly List<Batch> _batches = new();
        // One tuft mesh per blade count the profiles ask for.
        private readonly Dictionary<int, Mesh> _meshes = new();
        private Camera _camera;
        private RoomCuller _culler;

        public int TuftCount { get; private set; }

        // `level`: the level's root (tufts are planned in its space). `culler` may be null.
        // `seed`: LevelSeeds.GroundCover; each room draws from its own stream of it.
        public void Begin(LevelLayout layout, Transform level, Camera viewer, RoomCuller culler, Seed seed)
        {
            _camera = viewer;
            _culler = culler;
            foreach (LevelRoom room in layout.Rooms.Values)
            {
                if (room.Structure == null || !room.Structure.HasGround) continue;
                // The room's own world's grass, then each pocket's (a hidden valley in a cave), each
                // over the ground of its own world.
                Seed roomSeed = seed.Derive(room.Node.Id);
                Plant(layout, level, room, room.Form, roomSeed);
                foreach (StructurePocket pocket in room.Structure.Pockets)
                    Plant(layout, level, room, pocket.Form, roomSeed.Derive("pocket").Derive(pocket.Area.x).Derive(pocket.Area.y));
            }
            enabled = _batches.Count > 0;
        }

        private void Plant(LevelLayout layout, Transform level, LevelRoom room, WorldForm form, Seed seed)
        {
            GroundCoverProfile profile = form != null ? form.GroundCover : null;
            if (profile == null || profile.Material == null) return;

            if (!_meshes.ContainsKey(profile.Blades)) _meshes[profile.Blades] = GrassTuftMesh.Build(profile.Blades);
            int deck = room.Deck;
            List<GroundCoverPlanner.Tuft> tufts = GroundCoverPlanner.Plan(room.Structure, layout.TileSize,
                point => layout.GroundHeight(deck, point), profile, new RandomStream(seed), tile => room.FormAt(tile) == form);
            if (tufts.Count > 0) AddBatches(room.Node.Id, profile, tufts, level.localToWorldMatrix);
        }

        private void AddBatches(int room, GroundCoverProfile profile, List<GroundCoverPlanner.Tuft> tufts, Matrix4x4 toWorld)
        {
            TuftCount += tufts.Count;
            for (int start = 0; start < tufts.Count; start += BatchSize)
            {
                int count = Mathf.Min(BatchSize, tufts.Count - start);
                var batch = new Batch
                {
                    Room = room, Mesh = _meshes[profile.Blades], Material = profile.Material,
                    DrawDistance = profile.DrawDistance, Matrices = new Matrix4x4[count],
                };
                for (int i = 0; i < count; i++)
                {
                    GroundCoverPlanner.Tuft tuft = tufts[start + i];
                    batch.Matrices[i] = toWorld * Matrix4x4.TRS(tuft.Position, Quaternion.Euler(0f, tuft.Turn, 0f), Vector3.one * tuft.Height);
                    Vector3 at = batch.Matrices[i].GetColumn(3);
                    if (i == 0) batch.Bounds = new Bounds(at, Vector3.zero);
                    else batch.Bounds.Encapsulate(at);
                }
                batch.Bounds.Expand(2f);
                _batches.Add(batch);
            }
        }

        private void LateUpdate()
        {
            Vector3 eye = _camera != null ? _camera.transform.position : Vector3.zero;
            foreach (Batch batch in _batches)
            {
                if (_culler != null && !_culler.IsShown(batch.Room)) continue;
                if (_camera != null && batch.Bounds.SqrDistance(eye) > batch.DrawDistance * batch.DrawDistance) continue;
                var parameters = new RenderParams(batch.Material)
                {
                    shadowCastingMode = ShadowCastingMode.Off,
                    receiveShadows = true,
                    worldBounds = batch.Bounds,
                };
                Graphics.RenderMeshInstanced(parameters, batch.Mesh, 0, batch.Matrices);
            }
        }

        private void OnDestroy()
        {
            foreach (Mesh mesh in _meshes.Values) Destroy(mesh);
        }
    }
}
