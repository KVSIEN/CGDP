using System.Collections.Generic;
using UnityEngine;

namespace CGD.Level
{
    // Stops drawing the furniture of rooms the camera can't see into (RoomPortals): the level's
    // walls and floors are merged meshes in spatial chunks, left to the camera's own frustum and
    // occlusion culling, but each room's props are separate renderers, hundreds in a big level,
    // and those in rooms behind walls are switched off until a doorway toward them comes into view. Only how they are drawn changes,
    // and the props' own lights (PracticalLight: a VOID street's lamps) go dark with them; colliders,
    // room lights and enemies are untouched, and while the camera is switched off (the AI Simulator's
    // spectator) everything is drawn. Added by LevelBuilder; disabling it shows everything,
    // so it can be compared on and off (/cull in the dev console) while profiling.
    public class RoomCuller : MonoBehaviour
    {
        private const float CheckEvery = 0.1f;
        // Rooms deep through doorways a room can still count as in view.
        private const int MaxDepth = 4;

        private readonly Dictionary<int, Renderer[]> _renderers = new();
        private readonly Dictionary<int, PracticalLight[]> _lights = new();
        private readonly Dictionary<int, bool> _shown = new();
        private readonly HashSet<int> _visible = new();
        private readonly Plane[] _planes = new Plane[6];

        private LevelLayout _layout;
        private Transform _level;
        private Camera _camera;
        private PlayerRoomTracker _player;
        private RoomPortals _portals;
        private System.Predicate<Bounds> _inView;
        private float _nextCheck;

        public int RoomsHidden { get; private set; }

        // Whether the room's furniture is being drawn: true while culling is off, and for a room it
        // has nothing of (so what else is drawn per room, such as its grass, can follow it).
        public bool IsShown(int room) => !enabled || !_shown.TryGetValue(room, out bool shown) || shown;

        // `roomObjects`: what was placed in each room, by room id.
        // `player`: where the player is, or null when there is none.
        public void Begin(LevelLayout layout, Transform level, Camera viewer, PlayerRoomTracker player,
                          IReadOnlyDictionary<int, List<GameObject>> roomObjects)
        {
            _layout  = layout;
            _level   = level;
            _camera  = viewer;
            _player  = player;
            _portals = new RoomPortals(layout, ToWorld);
            _inView  = box => GeometryUtility.TestPlanesAABB(_planes, box);
            foreach (KeyValuePair<int, List<GameObject>> room in roomObjects)
            {
                var renderers = new List<Renderer>();
                foreach (GameObject placed in room.Value)
                    if (placed != null) renderers.AddRange(placed.GetComponentsInChildren<Renderer>(true));
                _renderers[room.Key] = renderers.ToArray();
                var lights = new List<PracticalLight>();
                foreach (GameObject placed in room.Value)
                    if (placed != null) lights.AddRange(placed.GetComponentsInChildren<PracticalLight>(true));
                _lights[room.Key] = lights.ToArray();
                _shown[room.Key] = true;
            }
        }

        private void LateUpdate()
        {
            if (_portals == null || Time.unscaledTime < _nextCheck) return;
            _nextCheck = Time.unscaledTime + CheckEvery;

            // What the camera can't see only counts while it is the one drawing: with it switched
            // off (the AI Simulator's spectator takes over then) another camera may look anywhere.
            if (_camera == null || !_camera.isActiveAndEnabled)
            {
                ShowAll();
                return;
            }

            GeometryUtility.CalculateFrustumPlanes(_camera, _planes);
            if (!_portals.TryVisible(_level.InverseTransformPoint(_camera.transform.position), _inView, MaxDepth, _visible, PlayerRoom()))
            {
                ShowAll();
                return;
            }

            int hidden = 0;
            foreach (KeyValuePair<int, Renderer[]> room in _renderers)
            {
                bool show = _visible.Contains(room.Key);
                if (!show) hidden++;
                if (_shown[room.Key] != show) Show(room.Key, show);
            }
            RoomsHidden = hidden;
        }

        private void OnDisable() => ShowAll();

        private int PlayerRoom() => _player != null && _player.Room != null ? _player.Room.Node.Id : -1;

        private void ShowAll()
        {
            foreach (int room in _renderers.Keys) if (!_shown[room]) Show(room, true);
            RoomsHidden = 0;
        }

        private void Show(int room, bool show)
        {
            _shown[room] = show;
            foreach (Renderer renderer in _renderers[room])
                if (renderer != null) renderer.forceRenderingOff = !show;
            foreach (PracticalLight light in _lights[room])
                if (light != null) light.SetShown(show);
        }

        // A box in the level's space as the world-space box round it, whatever the level's turn.
        private Bounds ToWorld(Bounds local)
        {
            var world = new Bounds(_level.TransformPoint(local.center), Vector3.zero);
            Vector3 e = local.extents;
            for (int i = 0; i < 8; i++)
                world.Encapsulate(_level.TransformPoint(local.center + new Vector3((i & 1) == 0 ? -e.x : e.x, (i & 2) == 0 ? -e.y : e.y, (i & 4) == 0 ? -e.z : e.z)));
            return world;
        }
    }
}
