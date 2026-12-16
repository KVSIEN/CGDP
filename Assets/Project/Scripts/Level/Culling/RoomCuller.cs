using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace CGD.Level
{
    // Stops drawing the rooms the camera can't see into (RoomPortals), so a level costs about
    // what the rooms in view cost, however big it is. Each room has two parts it switches:
    //   - its furniture (the props placed in it, hundreds in a big level), with the props' own
    //     lights (PracticalLight: a VOID street's lamps) and its air (AmbientEffectsBuilder),
    //     whenever the room is out of view;
    //   - its shell (RoomShells: floors, walls, ceiling, ground, sky dome, landmark), only while
    //     nothing shows over the walls of the rooms in view (RoomShells.CanHide): an open room
    //     would show a hidden neighbour's taller walls vanishing. A hidden shell still casts its
    //     shadows (drawn as shadows only), so a neighbour's wall keeps shading an open room under the sun.
    //   - its fixtures (RoomLightBuilder's downlights, and any fault flicker playing on them),
    //     whenever its shell is hidden: nothing of the room is drawn then, so there is nothing for
    //     them to light, while a room whose shell stays drawn keeps its light.
    // Only how they are drawn changes: colliders, enemies and the furniture's lights apart from
    // the above are untouched, and
    // corridors and stairwells are always drawn; while the camera is switched off (the AI
    // Simulator's spectator) everything is drawn. Added by LevelBuilder, which enables it with
    // the camera's CameraCuller; disabling it shows everything, so it can be compared on and off
    // (/cull in the dev console) while profiling. It checks every CheckEvery seconds, and only
    // walks the portals again when the view changed (ViewChangeGate). What else hangs off a room,
    // such as its grass, follows RoomShownChanged instead of asking.
    public class RoomCuller : MonoBehaviour
    {
        private const float CheckEvery = 0.1f;
        // Rooms deep through doorways a room can still count as in view.
        private const int MaxDepth = 4;
        // How much the view may change without another check.
        private const float MoveMetres = 0.05f, TurnDegrees = 0.5f, FovDegrees = 0.5f;

        // What is drawn of one room, and whether each part is drawn now.
        private sealed class RoomDrawing
        {
            public Renderer[]       Furniture = System.Array.Empty<Renderer>();
            public PracticalLight[] Lights    = System.Array.Empty<PracticalLight>();
            public Renderer[]       Shell     = System.Array.Empty<Renderer>();
            // Each shell renderer's own shadow casting, put back when it is shown.
            public ShadowCastingMode[] ShellShadows = System.Array.Empty<ShadowCastingMode>();
            public Light[] Fixtures = System.Array.Empty<Light>();
            public bool FurnitureShown = true;
            public bool FixturesLit    = true;
            public bool ShellShown     = true;
        }

        private readonly Dictionary<int, RoomDrawing> _rooms = new();
        private readonly HashSet<int> _visible = new();
        private readonly PortalView _sight = new();
        private readonly ViewChangeGate _view = new(MoveMetres, TurnDegrees, FovDegrees);

        private LevelLayout _layout;
        private Transform _level;
        private Camera _camera;
        private PlayerRoomTracker _player;
        private RoomPortals _portals;
        private RoomShells _shells;
        private float _nextCheck;

        // Rooms whose furniture is hidden now, and of those, rooms whose shell is hidden too.
        public int RoomsHidden  { get; private set; }
        public int ShellsHidden { get; private set; }

        // A room's furniture was hidden (false) or shown (true), by room id. Fired for every change,
        // including all rooms coming back when culling is switched off.
        public event System.Action<int, bool> RoomShownChanged;

        // `roomObjects`: what was placed in each room, by room id. `shells`: each room's shell, as
        // the geometry was built (null: only furniture is hidden).
        // `player`: where the player is, or null when there is none.
        public void Begin(LevelLayout layout, Transform level, Camera viewer, PlayerRoomTracker player,
                          IReadOnlyDictionary<int, List<GameObject>> roomObjects, RoomShells shells = null)
        {
            _layout  = layout;
            _level   = level;
            _camera  = viewer;
            _player  = player;
            _shells  = shells;
            _portals = new RoomPortals(layout, ToWorld);
            foreach (KeyValuePair<int, List<GameObject>> room in roomObjects)
            {
                var renderers = new List<Renderer>();
                var lights = new List<PracticalLight>();
                foreach (GameObject placed in room.Value)
                {
                    if (placed == null) continue;
                    renderers.AddRange(placed.GetComponentsInChildren<Renderer>(true));
                    lights.AddRange(placed.GetComponentsInChildren<PracticalLight>(true));
                }
                RoomDrawing drawing = DrawingOf(room.Key);
                drawing.Furniture = renderers.ToArray();
                drawing.Lights    = lights.ToArray();
            }
            if (shells != null)
                foreach (KeyValuePair<int, List<Renderer>> room in shells.Renderers)
                {
                    RoomDrawing drawing = DrawingOf(room.Key);
                    drawing.Shell        = room.Value.ToArray();
                    drawing.ShellShadows = System.Array.ConvertAll(drawing.Shell, renderer => renderer.shadowCastingMode);
                }
        }

        // Draws `drawn` with the room's furniture: hidden whenever the room is out of view (a hidden
        // particle system pauses). Call after Begin.
        public void AddFurniture(int room, GameObject drawn)
        {
            if (drawn == null) return;
            RoomDrawing drawing = DrawingOf(room);
            Renderer[] renderers = drawn.GetComponentsInChildren<Renderer>(true);
            if (!drawing.FurnitureShown) SetDrawn(renderers, false);
            var all = new Renderer[drawing.Furniture.Length + renderers.Length];
            drawing.Furniture.CopyTo(all, 0);
            renderers.CopyTo(all, drawing.Furniture.Length);
            drawing.Furniture = all;
        }

        // Switches `lights` with the room's shell: off while it is hidden. Call after Begin.
        public void AddFixtures(int room, IReadOnlyList<Light> lights)
        {
            RoomDrawing drawing = DrawingOf(room);
            var all = new Light[drawing.Fixtures.Length + lights.Count];
            drawing.Fixtures.CopyTo(all, 0);
            for (int i = 0; i < lights.Count; i++) all[drawing.Fixtures.Length + i] = lights[i];
            drawing.Fixtures = all;
            if (!drawing.FixturesLit) SetFixturesLit(drawing, false);
        }

        private RoomDrawing DrawingOf(int room)
        {
            if (!_rooms.TryGetValue(room, out RoomDrawing drawing)) _rooms[room] = drawing = new RoomDrawing();
            return drawing;
        }

        private void OnEnable() => _view.Invalidate();

        private void LateUpdate()
        {
            if (_portals == null || Time.unscaledTime < _nextCheck) return;
            _nextCheck = Time.unscaledTime + CheckEvery;

            // What the camera can't see only counts while it is the one drawing: with it switched
            // off (the AI Simulator's spectator takes over then) another camera may look anywhere.
            if (_camera == null || !_camera.isActiveAndEnabled)
            {
                _view.Invalidate();
                ShowAll();
                return;
            }

            Transform eye = _camera.transform;
            if (!_view.HasChanged(eye.position, eye.rotation, _camera.fieldOfView, PlayerRoom())) return;

            _sight.Set(_camera);
            Vector3 local = _level.InverseTransformPoint(_camera.transform.position);
            if (!_portals.TryVisible(local, _sight, MaxDepth, _visible, PlayerRoom()))
            {
                ShowAll();
                return;
            }

            bool shellsMayHide = _shells != null && _shells.CanHide(_layout, local, _visible);
            int hidden = 0, shellsHidden = 0;
            foreach (KeyValuePair<int, RoomDrawing> room in _rooms)
            {
                bool inView = _visible.Contains(room.Key);
                bool shell  = inView || !shellsMayHide;
                if (!inView) hidden++;
                if (!shell) shellsHidden++;
                Show(room.Key, room.Value, inView, shell);
            }
            RoomsHidden  = hidden;
            ShellsHidden = shellsHidden;
        }

        private void OnDisable() => ShowAll();

        private int PlayerRoom() => _player != null && _player.Room != null ? _player.Room.Node.Id : -1;

        private void ShowAll()
        {
            foreach (KeyValuePair<int, RoomDrawing> room in _rooms) Show(room.Key, room.Value, furniture: true, shell: true);
            RoomsHidden = ShellsHidden = 0;
        }

        // Switches only what changes, so a check that changes nothing touches no renderer.
        private void Show(int room, RoomDrawing drawing, bool furniture, bool shell)
        {
            if (drawing.FurnitureShown != furniture)
            {
                drawing.FurnitureShown = furniture;
                SetDrawn(drawing.Furniture, furniture);
                foreach (PracticalLight light in drawing.Lights)
                    if (light != null) light.SetShown(furniture);
                RoomShownChanged?.Invoke(room, furniture);
            }
            if (drawing.ShellShown != shell)
            {
                drawing.ShellShown = shell;
                SetShellDrawn(drawing, shell);
            }
            // A room with no shell recorded has nothing hidden for its lights to go with.
            bool lit = shell || drawing.Shell.Length == 0;
            if (drawing.FixturesLit != lit)
            {
                drawing.FixturesLit = lit;
                SetFixturesLit(drawing, lit);
            }
        }

        private static void SetFixturesLit(RoomDrawing drawing, bool lit)
        {
            foreach (Light light in drawing.Fixtures)
            {
                if (light == null) continue;
                light.enabled = lit;
                if (light.TryGetComponent(out FaultyLight fault)) fault.enabled = lit;
            }
        }

        // Hidden, a shell that casts shadows keeps casting them and is drawn for nothing else.
        private static void SetShellDrawn(RoomDrawing drawing, bool drawn)
        {
            for (int i = 0; i < drawing.Shell.Length; i++)
            {
                Renderer renderer = drawing.Shell[i];
                if (renderer == null) continue;
                ShadowCastingMode own = drawing.ShellShadows[i];
                bool castsShadows = own != ShadowCastingMode.Off;
                renderer.shadowCastingMode = drawn || !castsShadows ? own : ShadowCastingMode.ShadowsOnly;
                renderer.forceRenderingOff = !drawn && !castsShadows;
            }
        }

        private static void SetDrawn(Renderer[] renderers, bool drawn)
        {
            foreach (Renderer renderer in renderers)
                if (renderer != null) renderer.forceRenderingOff = !drawn;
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
