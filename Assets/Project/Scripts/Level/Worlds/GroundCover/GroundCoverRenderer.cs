using System.Collections.Generic;
using CGD.Algorithms;
using CGD.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace CGD.Level
{
    // Draws the ground cover of every room that has some (GroundCoverPlanner), instanced: a few
    // draw calls of up to 1023 clusters each rather than thousands of objects, a batch per room
    // and cluster mesh (an element of the profile's mix and one of its variants). A room's
    // clusters are skipped while the RoomCuller hides the room, batches farther from the camera
    // than the profile's draw distance aren't sent, and nearer ones thin out toward it in the
    // shader. The meshes come from ScatterMeshes each frame, so an element changed in play mode
    // reshapes the field at once. Casts no shadows. Added by LevelBuilder.
    public class GroundCoverRenderer : MonoBehaviour
    {
        private const int BatchSize = 1023;
        // Salts for the hashes that pick a cluster's element and variant from where it stands.
        private const uint ElementSalt = 0x5ca77e01u, VariantSalt = 0x5ca77e02u;

        private static readonly int ThinStartId = Shader.PropertyToID("_ThinStart");
        private static readonly int ThinEndId   = Shader.PropertyToID("_ThinEnd");

        private sealed class Batch
        {
            public ScatterElement Element;
            public int Variant;
            public Material Material;
            public float DrawDistance;
            public MaterialPropertyBlock Thinning;
            public Matrix4x4[] Matrices;
            public Bounds Bounds;
            // Its room is culled (RoomCuller.RoomShownChanged).
            public bool Hidden;
        }

        private readonly List<Batch> _batches = new();
        private readonly ScatterMeshes _meshes = new();
        private Camera _camera;
        private readonly Dictionary<int, List<Batch>> _roomBatches = new();
        private RoomCuller _culler;

        public int TuftCount { get; private set; }

        // `level`: the level's root (clusters are planned in its space). `culler` may be null.
        // `seed`: LevelSeeds.GroundCover; each room draws from its own stream of it.
        public void Begin(LevelLayout layout, Transform level, Camera viewer, RoomCuller culler, Seed seed)
        {
            _camera = viewer;
            _culler = culler;
            if (_culler != null) _culler.RoomShownChanged += SetRoomShown;
            foreach (LevelRoom room in layout.Rooms.Values)
            {
                if (room.Structure == null) continue;
                // The room's own world's cover, then each pocket's (a hidden valley in a cave), each
                // over the ground of its own world; indoors, its place's own (a park's lawn).
                Seed roomSeed = seed.Derive(room.Node.Id);
                PlantWorld(layout, level, room, room.Form, roomSeed);
                foreach (StructurePocket pocket in room.Structure.Pockets)
                    PlantWorld(layout, level, room, pocket.Form, roomSeed.Derive("pocket").Derive(pocket.Area.x).Derive(pocket.Area.y));
                if (GrowsPlaceCover(room, roomSeed))
                    Plant(layout, level, room, room.Function.GroundCover, roomSeed.Derive("place"), tile => room.FormAt(tile) == room.Form);
            }
            enabled = _batches.Count > 0;
        }

        // An indoor room of a place with a cover of its own, if the room's roll (its own stream, so
        // nothing else moves) comes up within the place's chance.
        private static bool GrowsPlaceCover(LevelRoom room, Seed roomSeed)
        {
            RoomFunction place = room.Function;
            if (room.Outdoors || place == null || place.GroundCover == null) return false;
            return place.GroundCoverChance >= 1f || new RandomStream(roomSeed.Derive("place chance")).Chance(place.GroundCoverChance);
        }

        // A world's open-floor cover grows only in its outdoor rooms.
        private void PlantWorld(LevelLayout layout, Transform level, LevelRoom room, WorldForm form, Seed seed)
        {
            GroundCoverProfile profile = form != null ? form.GroundCover : null;
            if (profile == null || (profile.Ground == GroundCoverGround.OpenFloor && !room.Outdoors)) return;
            Plant(layout, level, room, profile, seed, tile => room.FormAt(tile) == form);
        }

        private void Plant(LevelLayout layout, Transform level, LevelRoom room, GroundCoverProfile profile, Seed seed,
                           System.Func<Vector2Int, bool> grows)
        {
            if (profile == null || profile.Material == null || ScatterMix.Pick(profile.Elements, 0f) == null) return;

            int deck = room.Deck;
            List<GroundCoverPlanner.Tuft> tufts = GroundCoverPlanner.Plan(room.Structure, layout.TileSize,
                point => layout.GroundHeight(deck, point), profile, new RandomStream(seed), grows);
            if (tufts.Count == 0) return;

            TuftCount += tufts.Count;
            var thinning = new MaterialPropertyBlock();
            thinning.SetFloat(ThinStartId, profile.ThinFrom);
            thinning.SetFloat(ThinEndId, profile.DrawDistance);
            foreach (KeyValuePair<(ScatterElement, int), List<Matrix4x4>> group in Group(profile, tufts, level.localToWorldMatrix))
                AddBatches(room.Node.Id, profile, thinning, group.Key.Item1, group.Key.Item2, group.Value);
        }

        // Each cluster's matrix under the element and variant it draws, chosen by where it stands
        // rather than from the room's stream, so the mix never moves the clusters themselves.
        private static Dictionary<(ScatterElement, int), List<Matrix4x4>> Group(GroundCoverProfile profile,
            List<GroundCoverPlanner.Tuft> tufts, Matrix4x4 toWorld)
        {
            var groups = new Dictionary<(ScatterElement, int), List<Matrix4x4>>();
            foreach (GroundCoverPlanner.Tuft tuft in tufts)
            {
                int x = Mathf.RoundToInt(tuft.Position.x * 100f), z = Mathf.RoundToInt(tuft.Position.z * 100f);
                ScatterElement element = ScatterMix.Pick(profile.Elements, CoordinateHash.Value01(x, z, ElementSalt));
                int variant = CoordinateHash.Pick(x, z, VariantSalt, element.Variants);
                var key = (element, variant);
                if (!groups.TryGetValue(key, out List<Matrix4x4> matrices)) groups[key] = matrices = new List<Matrix4x4>();
                matrices.Add(toWorld * Matrix4x4.TRS(tuft.Position, Quaternion.Euler(0f, tuft.Turn, 0f), Vector3.one * tuft.Scale));
            }
            return groups;
        }

        private void AddBatches(int room, GroundCoverProfile profile, MaterialPropertyBlock thinning,
                                ScatterElement element, int variant, List<Matrix4x4> matrices)
        {
            for (int start = 0; start < matrices.Count; start += BatchSize)
            {
                int count = Mathf.Min(BatchSize, matrices.Count - start);
                var batch = new Batch
                {
                    Element = element, Variant = variant, Material = profile.Material,
                    DrawDistance = profile.DrawDistance, Thinning = thinning, Matrices = new Matrix4x4[count],
                };
                matrices.CopyTo(start, batch.Matrices, 0, count);
                // Room for the tallest cluster and its sway round the feet.
                float reach = element.Length.Max * profile.Scale.Max + 0.5f;
                batch.Bounds = new Bounds(batch.Matrices[0].GetColumn(3), Vector3.zero);
                for (int i = 1; i < count; i++) batch.Bounds.Encapsulate(batch.Matrices[i].GetColumn(3));
                batch.Bounds.Expand(2f * reach);
                _batches.Add(batch);
                if (!_roomBatches.TryGetValue(room, out List<Batch> inRoom)) _roomBatches[room] = inRoom = new List<Batch>();
                inRoom.Add(batch);
            }
        }

        private void LateUpdate()
        {
            Vector3 eye = _camera != null ? _camera.transform.position : Vector3.zero;
            foreach (Batch batch in _batches)
            {
                if (batch.Hidden) continue;
                if (_camera != null && batch.Bounds.SqrDistance(eye) > batch.DrawDistance * batch.DrawDistance) continue;
                var parameters = new RenderParams(batch.Material)
                {
                    shadowCastingMode = ShadowCastingMode.Off,
                    receiveShadows = true,
                    worldBounds = batch.Bounds,
                    matProps = batch.Thinning,
                };
                Graphics.RenderMeshInstanced(parameters, _meshes.Get(batch.Element, batch.Variant), 0, batch.Matrices);
            }
        }

        private void SetRoomShown(int room, bool shown)
        {
            if (!_roomBatches.TryGetValue(room, out List<Batch> inRoom)) return;
            foreach (Batch batch in inRoom) batch.Hidden = !shown;
        }

        private void OnDestroy()
        {
            if (_culler != null) _culler.RoomShownChanged -= SetRoomShown;
            _meshes.Clear();
        }
    }
}
