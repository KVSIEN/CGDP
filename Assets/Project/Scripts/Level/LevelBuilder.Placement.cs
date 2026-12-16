using UnityEngine;
using CGD.Map;

namespace CGD.Level
{
    // Where the player starts and where the level's exit stands.
    public partial class LevelBuilder
    {
        private void PlacePlayer(RoomPopulator populator)
        {
            int startRoom = _source.StartRoom(_startRoom);
            LevelRoom start = startRoom >= 0 && Layout.Rooms.TryGetValue(startRoom, out LevelRoom chosen) ? chosen : FindRoom(MapNodeType.Start);
            if (start == null) return;

            // Slightly above the floor so the player's capsule doesn't start inside it, and in front
            // of whatever stands on the centre spot (the hub's workbench) rather than inside that.
            Vector3 position = populator.RoomCenter(start) + Vector3.up;
            GameObject centerpiece = populator.CenterpieceOf(start);
            if (centerpiece != null) position += centerpiece.transform.forward * InFrontOfCenterpiece;
            if (_spawnPoint != null) _spawnPoint.position = position;
            _source.Started(populator.RoomCenter(start));
            if (_player == null) return;

            _player.position = position;
            // The body keeps its own pose and, interpolated, writes it back over the transform:
            // left at the scene's spot, it would pull the player back out of the level.
            if (_player.TryGetComponent(out Rigidbody body)) body.position = position;
        }

        // The Exit room's content may bring its own exit; otherwise a plain pad is added.
        private void PlaceExit(RoomPopulator populator)
        {
            LevelRoom exit = FindRoom(MapNodeType.Exit);
            if (exit == null || HasMainExit()) return;

            var pad = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            pad.name = "LevelExit";
            pad.transform.SetParent(populator.ParentFor(exit), true);
            pad.transform.SetPositionAndRotation(populator.RoomCenter(exit) + Vector3.up * 0.1f, transform.rotation);
            pad.transform.localScale = new Vector3(2f, 0.1f, 2f);
            pad.AddComponent<LevelExit>();
        }

        // An Emergency Exit room's escape pod is an exit too, but not the way out.
        private bool HasMainExit()
        {
            foreach (LevelExit levelExit in GetComponentsInChildren<LevelExit>())
                if (!levelExit.IsEmergency) return true;
            return false;
        }
    }
}
