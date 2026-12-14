using CGD.Algorithms;
using UnityEngine;
using Unity.AI.Navigation;
using CGD.Interaction;

namespace CGD.Level
{
    // A lift (LiftShaft: a gallery's, Gallery.Lift, or one on its own beside a tower core) in its
    // shaft: the cab (a Lift), a floor with a rail on each side it is never boarded from; a gate
    // across the side it is boarded from at each stop, there while the cab is away from it, so
    // nobody walks into the shaft or off the floor's edge above; a fixed fence round the shaft's
    // foot on its other open sides; and a call panel at each stop on the solid side beside it
    // (LiftPanel), reached from the cab too, on a post where no wall stands there. The cab and
    // gates move or come and go, so they stay out of the NavMesh: enemies don't use lifts yet.
    public sealed class LiftGeometryBuilder
    {
        // The cab: this far in from the shaft's sides, its floor this thick.
        private const float CabInset     = 0.1f;
        private const float CabThickness = 0.1f;
        private const float RailThickness = 0.08f;
        private const float GateThickness = 0.06f;
        private const float PostWidth     = 0.12f;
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

        // The fence, posts and panel plates into `fixedParts`; the cab, gates and panels' triggers under `parent`.
        public void Build(RoomStructure structure, LiftShaft lift, BoxMeshBuilder fixedParts, Transform parent)
        {
            if (lift == null) return;

            float tile = _layout.TileSize, guard = RoomElevation.GuardHeight;
            float bottom = RoomElevation.HeightOf(lift.Bottom), top = RoomElevation.HeightOf(lift.Top);
            Vector3 centre = _layout.TileToLocal(lift.Tile);
            Vector3 wall = Flat(lift.Wall), toBottom = Flat(lift.BottomEntry), toTop = Flat(lift.TopEntry);

            // The fence round the foot of the shaft: every side with floor beyond but its wall and where it is boarded.
            foreach (Vector2Int side in GridNeighbours.Four)
            {
                if (side == lift.Wall || side == lift.BottomEntry || !structure.Contains(lift.Tile + side)) continue;
                Vector3 outward = Flat(side);
                fixedParts.AddBox(centre + outward * (tile * 0.5f) + Vector3.up * (bottom + guard * 0.5f), Size(Across(outward), tile, outward, RailThickness, guard));
            }

            var root = new GameObject("Lift");
            root.transform.SetParent(parent, false);
            root.AddComponent<NavMeshModifier>().ignoreFromBuild = true;

            Lift cab = BuildCab(root.transform, centre + Vector3.up * bottom, lift, tile);
            GameObject bottomGate = Part("GateBottom", root.transform, centre + toBottom * (tile * 0.5f) + Vector3.up * (bottom + guard * 0.5f),
                                         Size(Across(toBottom), tile, toBottom, GateThickness, guard), _settings.LowCoverMaterial);
            GameObject topGate    = Part("GateTop", root.transform, centre + toTop * (tile * 0.5f) + Vector3.up * (top + guard * 0.5f),
                                         Size(Across(toTop), tile, toTop, GateThickness, guard), _settings.LowCoverMaterial);
            cab.Configure(parent.TransformPoint(centre + Vector3.up * bottom), top - bottom,
                          new Vector3((tile - CabInset * 2f) * 0.5f, 0f, (tile - CabInset * 2f) * 0.5f), bottomGate, topGate);

            // A panel at each stop on the boarding tile's wall side, toward the shaft.
            AddPanel(cab, 0, PlateAt(lift.BottomFloor, wall, toBottom, tile) + Vector3.up * (bottom + PanelHeight), wall, structure.IsWall(lift.BottomFloor, lift.Wall), fixedParts, root.transform, parent);
            AddPanel(cab, 1, PlateAt(lift.TopFloor, wall, toTop, tile) + Vector3.up * (top + PanelHeight), wall, structure.IsWall(lift.TopFloor, lift.Wall), fixedParts, root.transform, parent);
        }

        // Where a stop's panel plate stands on the floor tile it is boarded from: against its wall
        // side, toward the shaft.
        private Vector3 PlateAt(Vector2Int floor, Vector3 wall, Vector3 toFloor, float tile) =>
            _layout.TileToLocal(floor) + wall * (tile * 0.5f - _settings.WallThickness * 0.5f - PlateSize.z * 0.5f)
            - toFloor * (tile * 0.5f - PanelFromShaft);

        // The cab at the bottom stop: its floor's top a cab's thickness over the floor, a rail on
        // each side it is never boarded from (its wall side is shut by the wall or block).
        private Lift BuildCab(Transform root, Vector3 centre, LiftShaft shaft, float tile)
        {
            float inner = tile - CabInset * 2f, guard = RoomElevation.GuardHeight;
            var cab = new GameObject("Cab") { layer = _settings.GeometryLayer };
            cab.transform.SetParent(root, false);
            cab.transform.localPosition = centre;
            Lift lift = cab.AddComponent<Lift>();

            Part("Floor", cab.transform, Vector3.up * (CabThickness * 0.5f), new Vector3(inner, CabThickness, inner), _settings.FloorMaterial);
            float railFrom = inner * 0.5f - RailThickness * 0.5f, railY = CabThickness + guard * 0.5f;
            foreach (Vector2Int side in GridNeighbours.Four)
            {
                if (side == shaft.Wall || side == shaft.BottomEntry || side == shaft.TopEntry) continue;
                Vector3 outward = Flat(side);
                Part(Rail(side, shaft), cab.transform, outward * railFrom + Vector3.up * railY, Size(Across(outward), inner, outward, RailThickness, guard), _settings.LowCoverMaterial);
            }
            return lift;
        }

        // A gallery's two cab rails keep their names: its room side and its far end.
        private static string Rail(Vector2Int side, LiftShaft shaft) => side == -shaft.Wall ? "RailSide" : side == -shaft.BottomEntry ? "RailEnd" : "Rail";

        // A panel's plate on the wall (fixed), and its trigger in front of it, out from the wall so
        // the plate doesn't hide it from the player's line of sight.
        private static void AddPanel(Lift lift, int stop, Vector3 plate, Vector3 wall, bool onWall, BoxMeshBuilder fixedParts, Transform root, Transform parent)
        {
            fixedParts.AddBox(plate, PlateSize, Quaternion.LookRotation(wall));
            // With no wall behind it, the plate stands on a post from the floor.
            if (!onWall)
                fixedParts.AddBox(plate + wall * (PlateSize.z * 0.5f + PostWidth * 0.5f) - Vector3.up * (PanelHeight * 0.5f - PlateSize.y * 0.25f),
                                  new Vector3(PostWidth, PanelHeight + PlateSize.y * 0.5f, PostWidth));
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

        private static Vector3 Flat(Vector2Int v) => new(v.x, 0f, v.y);

        // The flat direction square to `v`.
        private static Vector3 Across(Vector3 v) => new(v.z, 0f, v.x);
    }
}
