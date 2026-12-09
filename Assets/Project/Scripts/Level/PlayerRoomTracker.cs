using System;
using UnityEngine;

namespace CGD.Level
{
    // Which room of the level the player stands in, and on which tile, worked out once for
    // everything that follows the player from room to room (RoomCuller, RoomArrivalAnnouncer,
    // AtmosphereDirector). Corridors and stairwells count as no room. Added and started by
    // LevelBuilder once the level exists; the first check comes on the next frame, so whatever
    // subscribes right after Begin hears the room the player starts in.
    public class PlayerRoomTracker : MonoBehaviour
    {
        private const float CheckEvery = 0.1f;

        private LevelLayout _layout;
        private Transform _level;
        private Transform _player;
        private float _nextCheck;

        // The room the player is in, or null between rooms.
        public LevelRoom Room { get; private set; }
        // The level tile under the player.
        public Vector2Int Tile { get; private set; }

        // Raised with the room left (null from a corridor) and the room entered (null into one).
        public event Action<LevelRoom, LevelRoom> RoomChanged;
        // Raised when the player steps onto another tile, after RoomChanged when the room changed too.
        public event Action TileChanged;

        public void Begin(LevelLayout layout, Transform level, Transform player)
        {
            _layout = layout;
            _level  = level;
            _player = player;
        }

        private void Update()
        {
            if (Time.time < _nextCheck) return;
            _nextCheck = Time.time + CheckEvery;
            Check();
        }

        private void Check()
        {
            if (_player == null || _layout == null) return;

            Vector3 local = _level.InverseTransformPoint(_player.position);
            var tile = new Vector2Int(Mathf.FloorToInt(local.x / _layout.TileSize), Mathf.FloorToInt(local.z / _layout.TileSize));
            LevelRoom room = _layout.RoomAtLocal(local);

            LevelRoom left = Room;
            bool roomChanged = room != left;
            bool tileChanged = tile != Tile || roomChanged;
            Room = room;
            Tile = tile;
            if (roomChanged) RoomChanged?.Invoke(left, room);
            if (tileChanged) TileChanged?.Invoke();
        }
    }
}
