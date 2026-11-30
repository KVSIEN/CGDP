using UnityEngine;
using CGD.Interaction;

namespace CGD.Level
{
    // A hatch ladder (LevelLadder), built with the deck at its foot like a stairwell: two rails and
    // their rungs against the hatch's back edge, from the lower room's floor to the upper room's;
    // a collar closing the gap between the lower room's ceiling and the upper floor round the hole;
    // a guard round the hole on the upper floor but on its back edge, where the climber steps on
    // and off; and the Ladder the player climbs, with a grip at its foot and one at its top
    // (triggers on the Ignore Raycast layer, so shots and sight pass through them).
    public sealed class LadderGeometryBuilder
    {
        private const float RailSize      = 0.06f;
        private const float RailSpread    = 0.25f;   // each rail this far from the middle
        private const float RungGap       = 0.3f;
        private const float RungThickness = 0.04f;
        // The rails stand this far in from the hatch's edge.
        private const float OffEdge       = 0.08f;
        private const float GuardThickness = 0.06f;
        private const float GuardInset    = 0.05f;
        // Off the ladder at the top, the climber stands this far past the edge.
        private const float ExitPast      = 0.7f;
        private const int   IgnoreRaycastLayer = 2;
        private static readonly Vector3 GripSize = new(0.9f, 1.8f, 0.9f);

        private readonly LevelBuildSettings _settings;
        private readonly LevelLayout _layout;

        public LadderGeometryBuilder(LevelBuildSettings settings, LevelLayout layout)
        {
            _settings = settings;
            _layout   = layout;
        }

        public void Build(LevelLadder ladder, BoxMeshBuilder rungs, BoxMeshBuilder walls, Transform parent)
        {
            float low = _layout.DeckBase(ladder.LowerDeck), high = _layout.DeckBase(ladder.UpperDeck);
            Vector3 centre = _layout.TileToLocal(ladder.Tile);
            AddClimb(centre, new Vector3(ladder.Back.x, 0f, ladder.Back.y), low, high, rungs, parent);
            AddCollar(ladder, centre, low, high, walls);
            AddGuards(ladder, centre, high, walls);
        }

        // A ladder up the side of a room's deck (LedgeLadder), in the room's own heights: against
        // the deck's edge over the foot tile, from the foot's floor to the deck, the deck's railing
        // left open over it (ElevationGeometryBuilder).
        public void Build(RoomStructure structure, LedgeLadder ladder, BoxMeshBuilder rungs, Transform parent)
        {
            float low = RoomElevation.HeightOf(structure.LevelOf(ladder.Foot)), high = RoomElevation.HeightOf(ladder.Level);
            AddClimb(_layout.TileToLocal(ladder.Foot), new Vector3(ladder.Back.x, 0f, ladder.Back.y), low, high, rungs, parent);
        }

        // Rails and rungs against the far edge (toward `back`) of the tile centred at `centre`, from
        // `low` to `high`, and the Ladder climbed from that tile onto the floor past the edge.
        private void AddClimb(Vector3 centre, Vector3 back, float low, float high, BoxMeshBuilder rungs, Transform parent)
        {
            float tile = _layout.TileSize;
            var across = new Vector3(-back.z, 0f, back.x);
            Vector3 line = centre + back * (tile * 0.5f - OffEdge);

            foreach (float side in new[] { -1f, 1f })
                rungs.AddBox(line + across * (side * RailSpread) + Vector3.up * ((low + high) * 0.5f), new Vector3(RailSize, high - low, RailSize));
            Quaternion along = Quaternion.LookRotation(back);
            for (float h = low + RungGap; h < high; h += RungGap)
                rungs.AddBox(line + Vector3.up * h, new Vector3(RailSpread * 2f, RungThickness, RungThickness), along);

            AddLadder(line, centre, back, low, high, parent);
        }

        // Thin walls round the hole between the lower room's ceiling and the upper floor.
        private void AddCollar(LevelLadder ladder, Vector3 centre, float low, float high, BoxMeshBuilder walls)
        {
            LevelRoom below = _layout.RoomAt(ladder.LowerDeck, ladder.Tile);
            float ceiling = low + (below != null ? below.WallHeight : _settings.WallHeight);
            if (high - ceiling <= 0.01f) return;

            float tile = _layout.TileSize, thick = _settings.WallThickness, middle = (ceiling + high) * 0.5f;
            foreach (Vector3 side in new[] { Vector3.forward, Vector3.back, Vector3.left, Vector3.right })
                walls.AddBox(centre + side * (tile * 0.5f) + Vector3.up * middle,
                             new Vector3(tile + thick, high - ceiling, thick), Quaternion.LookRotation(side));
        }

        // A guard a ledge's height round the hole on the upper floor, open on the ladder's own edge.
        private void AddGuards(LevelLadder ladder, Vector3 centre, float high, BoxMeshBuilder walls)
        {
            float tile = _layout.TileSize, height = RoomElevation.GuardHeight;
            foreach (Vector2Int side in new[] { Vector2Int.up, Vector2Int.down, Vector2Int.left, Vector2Int.right })
            {
                if (side == ladder.Back) continue;
                var outward = new Vector3(side.x, 0f, side.y);
                Vector3 foot = centre + outward * (tile * 0.5f + GuardInset) + Vector3.up * high;
                walls.AddBox(foot + Vector3.up * (height * 0.5f), new Vector3(tile, height, GuardThickness), Quaternion.LookRotation(outward));
            }
        }

        private void AddLadder(Vector3 line, Vector3 centre, Vector3 back, float low, float high, Transform parent)
        {
            float tile = _layout.TileSize;
            var go = new GameObject("Ladder");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = line + Vector3.up * low;
            var ladder = go.AddComponent<Ladder>();
            ladder.Configure(parent.TransformPoint(line + Vector3.up * low),
                             parent.TransformPoint(line + Vector3.up * high),
                             parent.TransformPoint(centre + back * (tile * 0.5f + ExitPast) + Vector3.up * high),
                             parent.TransformDirection(-back));

            // The foot's grip in front of the rungs, the top's on the upper floor past the edge.
            AddGrip(ladder, false, line - back * 0.45f + Vector3.up * (low + GripSize.y * 0.5f), back, parent);
            AddGrip(ladder, true, centre + back * (tile * 0.5f + 0.4f) + Vector3.up * (high + GripSize.y * 0.5f), back, parent);
        }

        private static void AddGrip(Ladder ladder, bool atTop, Vector3 local, Vector3 back, Transform parent)
        {
            var go = new GameObject(atTop ? "LadderGripTop" : "LadderGripBottom") { layer = IgnoreRaycastLayer };
            go.transform.SetParent(ladder.transform, true);
            go.transform.SetPositionAndRotation(parent.TransformPoint(local), parent.rotation * Quaternion.LookRotation(back));
            var trigger = go.AddComponent<BoxCollider>();
            trigger.isTrigger = true;
            trigger.size = GripSize;
            go.AddComponent<LadderGrip>().Configure(ladder, atTop);
        }
    }
}
