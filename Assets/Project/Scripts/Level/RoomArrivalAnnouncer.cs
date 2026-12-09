using System.Collections.Generic;
using UnityEngine;
using CGD.Feedback;

namespace CGD.Level
{
    // The first time the player steps into a room, the HUD feed names it: what the place is,
    // who holds it and its tier (as its door signs do). Corridors and rooms already visited
    // stay quiet. In the Room Gallery every room is an exhibit: its fuller placard
    // (RoomLabel.Exhibit) shows each time the player walks in, so a room can be re-read on
    // the way back. Follows the player through the level's PlayerRoomTracker; added and started
    // by LevelBuilder once the level exists.
    public class RoomArrivalAnnouncer : MonoBehaviour
    {
        private PlayerRoomTracker _tracker;
        // Gallery only: names each room's depth in its faction's territory. Null = a level.
        private TerritoryDepth _exhibitDepth;
        private readonly HashSet<int> _visited = new();
        // The last room the player was in: walking out into a corridor and back in isn't a new arrival.
        private int _lastRoom = -1;
        private string _currentSpace;

        public void Begin(PlayerRoomTracker tracker)
        {
            _tracker = tracker;
            _tracker.RoomChanged += OnRoomChanged;
            _tracker.TileChanged += AnnounceSubroom;
        }

        public void BeginGallery(PlayerRoomTracker tracker, TerritoryDepth depth)
        {
            Begin(tracker);
            _exhibitDepth = depth;
        }

        private void OnDestroy()
        {
            if (_tracker == null) return;
            _tracker.RoomChanged -= OnRoomChanged;
            _tracker.TileChanged -= AnnounceSubroom;
        }

        private void OnRoomChanged(LevelRoom left, LevelRoom room)
        {
            if (room == null) return;

            int previous = _lastRoom;
            _lastRoom = room.Node.Id;
            if (_exhibitDepth != null)
            {
                if (room.Node.Id != previous) FeedbackBus.Notify($"{RoomLabel.Name(room)} — {RoomLabel.Exhibit(room, _exhibitDepth)}");
                return;
            }
            if (_visited.Add(room.Node.Id)) FeedbackBus.Notify($"{RoomLabel.Name(room)} — {RoomLabel.Details(room)}");
        }

        // Walking into one of the room's named places (a kitchen's walk-in fridge) names it; leaving it clears it.
        private void AnnounceSubroom()
        {
            if (_exhibitDepth != null) return;
            LevelRoom room = _tracker.Room;
            if (room == null) return;

            StructureSpace? space = room.Structure?.SpaceAt(_tracker.Tile);
            string name = space.HasValue ? space.Value.Name : null;
            if (name == _currentSpace) return;

            _currentSpace = name;
            if (!string.IsNullOrEmpty(name)) FeedbackBus.Notify(name);
        }
    }
}
