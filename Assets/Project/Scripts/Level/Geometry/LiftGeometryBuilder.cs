using UnityEngine;
using Unity.AI.Navigation;
using CGD.Interaction;

namespace CGD.Level
{
    // A gallery's lift (Gallery.HasLift), in its shaft at the run's end: the cab (a Lift), a floor
    // with a rail along its room side and its far end, open toward the deck; a gate across the
    // shaft's open side at each stop, there while the cab is away from it, so nobody walks into
    // the shaft or off the deck's end; a fixed fence round the shaft's foot on its other open
    // sides; and a call panel on the wall beside the shaft at each stop (LiftPanel), on the deck's
    // last tile and on the floor under it, reached from the cab too. The cab and gates move or
    // come and go, so they stay out of the NavMesh: enemies don't use lifts yet.
    public sealed class LiftGeometryBuilder
    {
        // The cab: this far in from the shaft's sides, its floor this thick.
        private const float CabInset     = 0.1f;
        private const float CabThickness = 0.1f;
        private const float RailThickness = 0.08f;
        private const float GateThickness = 0.06f;
        // A call panel: its plate's size, how high up the wall, how far from the shaft along it.
        private static readonly Vector3 PlateSize = new(0.3f, 0.4f, 0.06f);
        private const float PanelHeight   = 1.2f;
        private const float PanelFromShaft = 0.5f;
        private const float PanelReach    = 0.6f;
        private const int   IgnoreRaycastLayer = 2;

        private readonly LevelBuildSettings _settings;
        private readonly LevelLayout _layout;

        public LiftGeometryBuilder(LevelBuildSettings settings, LevelLayout layout)
        {
            _settings = settings;
            _layout   = layout;
        }

        // The fence and panel plates into `fixedParts`; the cab, gates and panels' triggers under `parent`.
        public void Build(RoomStructure structure, Gallery gallery, BoxMeshBuilder fixedParts, Transform parent)
        {
            if (!gallery.HasLift) return;

            float tile = _layout.TileSize, top = RoomElevation.HeightOf(gallery.Level), guard = RoomElevation.GuardHeight;
            Vector3 centre = _layout.TileToLocal(gallery.LiftTile);
            var wall  = new Vector3(gallery.Wall.x, 0f, gallery.Wall.y);
            var along = new Vector3(gallery.Along.x, 0f, gallery.Along.y);
            bool farOpen = structure.Contains(gallery.LiftTile + gallery.Along);

            // The fence round the foot of the shaft: its room side, and its far end unless a wall is there.
            fixedParts.AddBox(centre - wall * (tile * 0.5f) + Vector3.up * (guard * 0.5f), Size(along, tile, wall, RailThickness, guard));
            if (farOpen) fixedParts.AddBox(centre + along * (tile * 0.5f) + Vector3.up * (guard * 0.5f), Size(wall, tile, along, RailThickness, guard));

            var root = new GameObject("Lift");
            root.transform.SetParent(parent, false);
            root.AddComponent<NavMeshModifier>().ignoreFromBuild = true;

            Lift lift = BuildCab(root.transform, centre, wall, along, tile, top, parent);
            Vector3 entry = centre - along * (tile * 0.5f);
            GameObject bottomGate = Part("GateBottom", root.transform, entry + Vector3.up * (guard * 0.5f), Size(wall, tile, along, GateThickness, guard), _settings.LowCoverMaterial);
            GameObject topGate    = Part("GateTop", root.transform, entry + Vector3.up * (top + guard * 0.5f), Size(wall, tile, along, GateThickness, guard), _settings.LowCoverMaterial);
            lift.Configure(parent.TransformPoint(centre), top, new Vector3((tile - CabInset * 2f) * 0.5f, 0f, (tile - CabInset * 2f) * 0.5f), bottomGate, topGate);

            // Both panels on the wall over the deck's last tile, toward the shaft: under the deck and on it.
            Vector3 plate = _layout.TileToLocal(gallery.LiftFoot) + wall * (tile * 0.5f - _settings.WallThickness * 0.5f - PlateSize.z * 0.5f)
                          + along * (tile * 0.5f - PanelFromShaft);
            AddPanel(lift, 0, plate + Vector3.up * PanelHeight, wall, fixedParts, root.transform, parent);
            AddPanel(lift, 1, plate + Vector3.up * (top + PanelHeight), wall, fixedParts, root.transform, parent);
        }

        // The cab at the bottom stop: its floor's top a cab's thickness over the floor, a rail along
        // its room side and its far end; open toward the deck and against the wall.
        private Lift BuildCab(Transform root, Vector3 centre, Vector3 wall, Vector3 along, float tile, float top, Transform parent)
        {
            float inner = tile - CabInset * 2f, guard = RoomElevation.GuardHeight;
            var cab = new GameObject("Cab") { layer = _settings.GeometryLayer };
            cab.transform.SetParent(root, false);
            cab.transform.localPosition = centre;
            Lift lift = cab.AddComponent<Lift>();

            Part("Floor", cab.transform, Vector3.up * (CabThickness * 0.5f), Size(along, inner, wall, inner, CabThickness), _settings.FloorMaterial);
            float railFrom = inner * 0.5f - RailThickness * 0.5f, railY = CabThickness + guard * 0.5f;
            Part("RailSide", cab.transform, -wall * railFrom + Vector3.up * railY, Size(along, inner, wall, RailThickness, guard), _settings.LowCoverMaterial);
            Part("RailEnd", cab.transform, along * railFrom + Vector3.up * railY, Size(wall, inner, along, RailThickness, guard), _settings.LowCoverMaterial);
            return lift;
        }

        // A panel's plate on the wall (fixed), and its trigger in front of it, out from the wall so
        // the plate doesn't hide it from the player's line of sight.
        private static void AddPanel(Lift lift, int stop, Vector3 plate, Vector3 wall, BoxMeshBuilder fixedParts, Transform root, Transform parent)
        {
            fixedParts.AddBox(plate, PlateSize, Quaternion.LookRotation(wall));
            var go = new GameObject(stop == 0 ? "LiftPanelBottom" : "LiftPanelTop") { layer = IgnoreRaycastLayer };
            go.transform.SetParent(root, false);
            go.transform.localPosition = plate - wall * (PanelReach * 0.5f);
            var trigger = go.AddComponent<BoxCollider>();
            trigger.isTrigger = true;
            trigger.size = Vector3.one * PanelReach;
            go.AddComponent<LiftPanel>().Configure(lift, stop);
        }

        // A solid box under `parent` at a local position.
        private GameObject Part(string name, Transform parent, Vector3 local, Vector3 size, Material material)
        {
            GameObject part = GameObject.CreatePrimitive(PrimitiveType.Cube);
            part.name  = name;
            part.layer = _settings.GeometryLayer;
            part.transform.SetParent(parent, false);
            part.transform.localPosition = local;
            part.transform.localScale = size;
            if (material != null) part.GetComponent<MeshRenderer>().sharedMaterial = material;
            return part;
        }

        // An axis-aligned size: `length` along `a`, `width` along `b` (both flat grid directions), `height` up.
        private static Vector3 Size(Vector3 a, float length, Vector3 b, float width, float height)
        {
            Vector3 flat = Abs(a) * length + Abs(b) * width;
            return new Vector3(flat.x, height, flat.z);
        }

        private static Vector3 Abs(Vector3 v) => new(Mathf.Abs(v.x), Mathf.Abs(v.y), Mathf.Abs(v.z));
    }
}
