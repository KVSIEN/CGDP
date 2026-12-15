using System.Collections.Generic;
using CGD.Algorithms;
using CGD.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace CGD.Level
{
    // Grows a ScatterElement over the box collider on the same object: a hiding place's long grass
    // (ConcealmentPatch), a reed bed, a flowerbed. Its clusters are built into one mesh when it
    // starts and drawn by a MeshRenderer on a child ("Grass"), so it is culled, hidden with its
    // room (RoomCuller) and lit like any other prop; and the box stays the one truth of where the
    // patch is, so the grass a character hides in is exactly the zone that hides them. The prop's
    // stand-in (its placeholder box) is switched off once the grass is in. Where each cluster
    // stands, and which of its looks it grows (Other Looks: dry grass among lush), follows from the
    // patch's position, so a patch looks the same each time it is built.
    // Each cluster stands on whatever ground lies under it (Ground), so a patch on a slope or
    // over a step follows it rather than floating off its box's flat bottom; the level's
    // geometry is built before its props, so the ground is there when the patch wakes.
    [RequireComponent(typeof(BoxCollider))]
    public class ScatterPatch : MonoBehaviour
    {
        private const uint SeedSalt = 0x9a7c4e11u;
        private const uint LookSalt = 0x51d3b7a9u;
        private static readonly int ThinStartId = Shader.PropertyToID("_ThinStart");
        private static readonly int ThinEndId   = Shader.PropertyToID("_ThinEnd");

        [Tooltip("What grows over the box")]
        [SerializeField] private ScatterElement _element;
        [Tooltip("Other looks the patch may grow instead (dry grass beside lush): each patch picks one of these or the element above from where it stands, the same each time it is built")]
        [SerializeField] private ScatterElement[] _otherLooks = { };
        [Tooltip("A material with the CGD/Level/Scatter shader")]
        [SerializeField] private Material _material;
        [Tooltip("Clusters to a square metre")]
        [SerializeField, Min(0.1f)] private float _density = 6f;
        [Tooltip("Share of the box's height the tallest clusters reach")]
        [SerializeField, Range(0.2f, 1.5f)] private float _fill = 1f;
        [Tooltip("The smallest cluster, as a share of the tallest")]
        [SerializeField, Range(0.1f, 1f)] private float _smallest = 0.7f;
        [Tooltip("Metres in from the box's edges the outermost clusters stand")]
        [SerializeField, Min(0f)] private float _inset = 0.1f;
        [Tooltip("Layers each cluster is set down on, looking down through the box (and a little below it). Nothing found = the box's bottom")]
        [SerializeField] private LayerMask _ground = 1;
        [Tooltip("Optional — what drew the patch before it grew (the prop's placeholder box): switched off once the grass is in")]
        [SerializeField] private Renderer _standIn;
        [SerializeField] private bool _castShadows;
        [Tooltip("Metres from the camera past which it isn't drawn: it thins out from half of this")]
        [SerializeField, Min(1f)] private float _drawDistance = 60f;

        // Metres above the box's top a cluster's look for ground starts, and below its bottom it gives up.
        private const float GroundSearch = 1.5f;

        private Mesh _mesh;

        private void Awake() => Grow();

        private void OnDestroy() => ScatterMeshes.Release(_mesh);

        private void Grow()
        {
            ScatterElement element = Look();
            if (element == null || _material == null) return;

            var box = GetComponent<BoxCollider>();
            Vector3 scale = transform.lossyScale;
            Vector3 size = Vector3.Scale(box.size, scale);
            Vector3 foot = Vector3.Scale(box.center - Vector3.up * (box.size.y * 0.5f), scale);
            float tallest = size.y * _fill / Mathf.Max(element.Length.Max, 0.01f);

            RandomStream random = Stream(element);
            var data = new ScatterMeshData();
            List<Vector2> points = ScatterPatchLayout.Points(new Vector2(Mathf.Abs(size.x), Mathf.Abs(size.z)), _density, _inset, random);
            // The child's space: the object's position and turn, in metres.
            Matrix4x4 toWorld = Matrix4x4.TRS(transform.position, transform.rotation, Vector3.one);
            Matrix4x4 toLocal = toWorld.inverse;
            if (_ground.value != 0) Physics.SyncTransforms();
            foreach (Vector2 point in points)
            {
                var origin = new Vector3(foot.x + point.x, foot.y, foot.z + point.y);
                origin.y = GroundUnder(origin, Mathf.Abs(size.y), toWorld, toLocal);
                ScatterClusterBuilder.AddCluster(data, element, random, origin, random.Range(0f, 360f), tallest * random.Range(_smallest, 1f));
            }
            if (data.VertexCount == 0) return;

            _mesh = data.ToMesh($"{name} {element.name}");
            Draw(scale);
            if (_standIn != null) _standIn.enabled = false;
        }

        // The height in the child's space of the first ground under `origin`, looking down from
        // above the box's top; the box's bottom when there is none.
        private float GroundUnder(Vector3 origin, float boxHeight, Matrix4x4 toWorld, Matrix4x4 toLocal)
        {
            if (_ground.value == 0) return origin.y;
            Vector3 up = transform.up;
            Vector3 start = toWorld.MultiplyPoint3x4(origin) + up * (boxHeight + GroundSearch);
            float reach = boxHeight + 2f * GroundSearch;
            if (!Physics.Raycast(start, -up, out RaycastHit hit, reach, _ground, QueryTriggerInteraction.Ignore)) return origin.y;
            return toLocal.MultiplyPoint3x4(hit.point).y;
        }

        // On a child in metres (the object's scale undone), turned and placed with the object.
        private void Draw(Vector3 scale)
        {
            var grass = new GameObject("Grass") { layer = gameObject.layer };
            grass.transform.SetParent(transform, false);
            grass.transform.localScale = new Vector3(1f / scale.x, 1f / scale.y, 1f / scale.z);
            grass.AddComponent<MeshFilter>().sharedMesh = _mesh;

            var renderer = grass.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = _material;
            renderer.shadowCastingMode = _castShadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            var thinning = new MaterialPropertyBlock();
            thinning.SetFloat(ThinStartId, _drawDistance * 0.5f);
            thinning.SetFloat(ThinEndId, _drawDistance);
            renderer.SetPropertyBlock(thinning);
        }

        // The element or one of the other looks, picked from where the patch stands (null: nothing to grow).
        private ScatterElement Look()
        {
            int looks = 1 + (_otherLooks?.Length ?? 0);
            if (looks == 1) return _element;
            int pick = (int)(PlaceHash(LookSalt) % (uint)looks);
            ScatterElement look = pick == 0 ? _element : _otherLooks[pick - 1];
            return look != null ? look : _element;
        }

        private RandomStream Stream(ScatterElement element) => new(new Seed(PlaceHash(SeedSalt)).Derive(element.name));

        private uint PlaceHash(uint salt)
        {
            Vector3 at = transform.position;
            return CoordinateHash.Hash(Mathf.RoundToInt(at.x * 10f), Mathf.RoundToInt(at.z * 10f), salt);
        }
    }
}
