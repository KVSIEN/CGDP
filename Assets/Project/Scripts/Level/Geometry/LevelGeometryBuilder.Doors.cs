using UnityEngine;
using CGD.Map;
using CGD.Enemies;
using CGD.Interaction;

namespace CGD.Level
{
    // Doors and gates in a deck's doorways, one-way doors, and the wall kit.
    public partial class LevelGeometryBuilder
    {
        // The doors, gates and objective doors in the deck's doorways, under `parent` (a deck's
        // Connections, beside the geometry Build put down), filling Gates and ObjectiveDoors.
        public void PlaceDoors(LevelLayout layout, Transform parent)
        {
            foreach (LevelDoorway doorway in layout.Doorways)
            {
                if (!doorway.HasGate) continue;

                bool objectiveGated = ObjectiveDoorPrefab != null && ObjectiveGated.Contains(doorway.Connection);
                GameObject prefab = objectiveGated ? ObjectiveDoorPrefab : _settings.DoorPrefabFor(doorway.Connection, doorway.Room, LeadsToStealthRoom(layout, doorway.Connection));
                if (prefab == null) continue;

                DoorwaySpot spot = DoorwaySpotOf(layout, doorway, parent);
                GameObject door = spot.Place(prefab, parent);
                DoorButtonMount.OntoSideWall(layout, doorway, door);
                if (objectiveGated) ObjectiveDoors.Add(door);
                else if (doorway.Connection.IsGate) Gates[doorway.Connection] = door;

                // The door sits at the end nearer Start; a one-way door opens from the corridor
                // side, i.e. for someone arriving from the deeper room.
                if (doorway.Connection.OneWay) MakeOneWay(layout, doorway, door, spot.Pose.forward);
            }
        }

        private static bool LeadsToStealthRoom(LevelLayout layout, MapConnection connection) =>
            IsStealth(layout, connection.A) || IsStealth(layout, connection.B);

        private static bool IsStealth(LevelLayout layout, int roomId) =>
            layout.Rooms.TryGetValue(roomId, out LevelRoom room) && room.Node.Type == MapNodeType.Stealth;

        // Where a door goes: in the middle of the doorway's opening, on the floor, +Z facing out of
        // the room, and how wide the opening is. World space.
        public static DoorwaySpot DoorwaySpotOf(LevelLayout layout, LevelDoorway doorway, Transform parent)
        {
            Vector3 position = layout.DoorwayMiddle(doorway);
            Quaternion facing = Quaternion.LookRotation(LevelLayout.DoorwayOutward(doorway));
            return new DoorwaySpot(new Pose(parent.TransformPoint(position), parent.rotation * facing), doorway.Width);
        }

        // Visual only: the kit pieces have no colliders to keep in sync with the boxes.
        private void PlaceWallKit(LevelLayout layout, LevelWallPlan wallPlan, WallKitChoice kits, Transform parent)
        {
            var holder = new GameObject("WallKit").transform;
            holder.SetParent(parent, false);
            foreach (WallKitPlacement piece in WallKitPlanner.Plan(layout, wallPlan, kits, _settings.WallThickness))
            {
                GameObject instance = Object.Instantiate(piece.Prefab, holder);
                instance.transform.SetLocalPositionAndRotation(piece.Position, piece.Rotation);
                instance.transform.localScale = piece.Scale;
            }
            // Hundreds of small pieces per level: batch them, they never move.
            StaticBatchingUtility.Combine(holder.gameObject);
        }

        private static void MakeOneWay(LevelLayout layout, LevelDoorway doorway, GameObject door, Vector3 openSide)
        {
            Door hinge = door.GetComponentInChildren<Door>();
            if (hinge != null)
                hinge.MakeOneWay(openSide);
            else
                layout.Warnings.Add($"One-way #{doorway.Connection.A}–#{doorway.Connection.B} is open both ways: its door prefab has no Door.");
        }
    }
}
