using CGD.Interaction;
using UnityEngine;

namespace CGD.Level
{
    // A button door's prefab mounts each button on the wall beside the frame, out past the
    // opening's edge. In the room that is the room's wall; beyond the doorway, where a corridor
    // (or the run of tiles between two directly joined rooms) is only as wide as the opening, that
    // spot is behind the corridor's side wall, so the door could only be opened from inside the
    // room. This moves the buttons on the far side onto the face of a side wall of the tile beyond.
    internal static class DoorButtonMount
    {
        // How far from the door the moved button stands along the side wall.
        private const float AlongWall = 0.6f;

        public static void OntoSideWall(LevelLayout layout, LevelDoorway doorway, GameObject door)
        {
            // A slanted doorway's door is stretched, one onto the deck above has its far side on
            // another deck's floor plan, and one into the next room (rooms wall to wall) has that
            // room's wall beside it, where the prefab mounts the button: all keep the prefab's mounts.
            if (doorway.Slanted || doorway.OpensOnDeckAbove || doorway.OpensIntoRoom) return;

            DoorButton[] buttons = door.GetComponentsInChildren<DoorButton>(true);
            if (buttons.Length == 0) return;
            if (!TryWallSide(layout, doorway, out float side)) return;

            Transform root = door.transform;
            float wallFace = layout.TileSize * 0.5f;
            foreach (DoorButton button in buttons)
            {
                Transform t = button.transform;
                Vector3 local = root.InverseTransformPoint(t.position);
                if (local.z <= 0f) continue;   // the room's side: its wall is there

                // Its back against the wall face, its front toward the middle of the tile.
                float depth = Mathf.Abs(t.lossyScale.z / root.lossyScale.x) * 0.5f;
                t.position = root.TransformPoint(new Vector3(side * (wallFace - depth), local.y, AlongWall));
                t.rotation = root.rotation * Quaternion.LookRotation(new Vector3(-side, 0f, 0f));
            }
        }

        // Which side of the tile beyond the doorway, in the door's space (+1 = its +X, the prefab's
        // button side, tried first), is walled. False when neither is (the corridor turns there).
        private static bool TryWallSide(LevelLayout layout, LevelDoorway doorway, out float side)
        {
            Vector2Int outward = doorway.Outward;
            // The door faces +Z along `outward`; its +X is `outward` turned clockwise on the plan.
            var right = new Vector2Int(outward.y, -outward.x);
            foreach (int sign in new[] { 1, -1 })
            {
                if (layout.IsWalkable(doorway.OutsideTile + right * sign)) continue;
                side = sign;
                return true;
            }
            side = 0f;
            return false;
        }
    }
}
