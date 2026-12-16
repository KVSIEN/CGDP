using System;
using System.Collections.Generic;
using UnityEngine;
using Unity.AI.Navigation;
using CGD.CameraCulling;
using CGD.Core;
using CGD.DevTools;
using CGD.Director;
using CGD.Enemies;
using CGD.Feedback;
using CGD.Interaction;
using CGD.Loot;
using CGD.Map;
using CGD.Player;
using CGD.Quests;
using CGD.WorldMap;

namespace CGD.Level
{
    // Builds a playable level from a map graph when the scene loads: rooms and corridors,
    // doors on connections (and keys for the locked ones), room contents, a NavMesh for
    // enemies, the player in the Start room and a way out in the Exit room.
    //
    // The graph is either a MapGraphAsset (a hand-checked map, same every time), generated
    // on the spot from a MapGenerationSettings style and a seed, or a RoomGallerySettings
    // walk-through of every place (the RoomGallery scene), or a single made-up room from a
    // RoomGenerator (the RoomGenerator scene). Seed 0 rolls a new one every play
    // (with a graph asset, 0 uses the asset's seed, matching its blueprint); the one used is
    // shown in Seed so a good level can be kept.
    //
    // Runs before everything else so the level exists by the time other components wake up
    // (the world map fits itself to it, enemies find their NavMesh).
    [DefaultExecutionOrder(-500)]
    public class LevelBuilder : MonoBehaviour
    {
        // From the start room's centrepiece to where the player starts, at its front, metres: half
        // the hub workbench's metre of depth and the player's half-metre radius, with room to spare.
        // Still inside the centre tile, which nothing else is put on.
        private const float InFrontOfCenterpiece = 1.25f;

        [Header("Map")]
        [Tooltip("Build this graph. Leave empty to generate one from the settings below")]
        [SerializeField] private MapGraphAsset _graphAsset;
        [SerializeField] private MapGenerationSettings _generation;
        [Tooltip("Build a gallery of every place, faction and side instead of a map (takes the place of the graph asset and the generation settings)")]
        [SerializeField] private RoomGallerySettings _gallery;
        [Tooltip("Build the one room this makes, with the player (or the spectator) in it, instead of a map (takes the place of everything above, and of the seed)")]
        [SerializeField] private RoomGenerator _roomGenerator;
        [Tooltip("A number or any text. Empty or 0 = a new random seed every play (with a graph asset: the asset's seed). Also drives room shapes and contents")]
        [SerializeField] private string _seed;
        [Tooltip("For testing one room: start (and respawn) in the room of this node id instead of the Start room. -1 = the Start room")]
        [SerializeField] private int _startRoom = -1;
        [SerializeField] private LevelBuildSettings _settings;
        [Tooltip("Build faction rooms as their worlds (highlands, depths, city plazas, shrine grounds, streets), some with a pocket of the reality's other world, and run neighbouring rooms of an open world together as areas, whatever the settings' Build World Forms and Areas say. Off = as the settings say")]
        [SerializeField] private bool _buildWorlds;
        [Tooltip("Optional — how Lockdown, Holdout, Ambush, Stealth, Rift, Puzzle and Hazard rooms play. Empty = they play as plain rooms")]
        [SerializeField] private EncounterSettings _encounters;
        [Tooltip("Optional — main objectives that open the Boss room and side objectives for rewards. Needs a QuestTracker on the player. Empty = no objectives")]
        [SerializeField] private MapObjectiveSettings _objectives;

        [Header("Scene")]
        [Tooltip("Rebuilt after the geometry is placed. Set it to collect this object's children")]
        [SerializeField] private NavMeshSurface _navMesh;
        [Tooltip("Moved into the Start room")]
        [SerializeField] private Transform _player;
        [Tooltip("The respawn point PlayerLifecycle uses, moved into the Start room")]
        [SerializeField] private Transform _spawnPoint;
        [Tooltip("Optional — resized to cover the level")]
        [SerializeField] private WorldMapArea _worldMap;
        [Tooltip("Draw the world map and minimap from the level's floor plan (rooms coloured by type, walls, gates) instead of the area's own background")]
        [SerializeField] private bool _blueprintMap = true;
        [Tooltip("Optional — the scene's cover spots, found as soon as the NavMesh is built instead of when the first enemy looks for cover mid-fight")]
        [SerializeField] private CoverMap _coverMap;
        [Tooltip("Once the NavMesh is built, let enemies hop the low cover (low inner walls, barriers, counters) where it saves them a walk round")]
        [SerializeField] private bool _vaultLowCover = true;
        [Tooltip("Optional — the camera the player sees through. With it, rooms it can't see into through a doorway stop being drawn (RoomCuller), while Cull Hidden Rooms is on: their furniture always, their floors, walls and ceilings too where nothing shows over the walls (under ceilings or sky domes). /cull in the dev console switches it, to compare while profiling")]
        [SerializeField] private Camera _cullingCamera;
        [Tooltip("Stop drawing the furniture of rooms the culling camera can't see into. Can be switched during play, here or with /cull")]
        [SerializeField] private bool _cullHiddenRooms;
        [Tooltip("Optional — the director's reinforcements, given the level's route so groups arrive in rooms ahead of the player in the build-up and behind them at the peak")]
        [SerializeField] private ReinforcementSpawner _reinforcements;
        [Tooltip("Name each room in the HUD feed (place, faction, tier) the first time the player walks in; in a gallery, every time, with its side, depth and fight type too. Needs a FeedbackPlayer in the scene")]
        [SerializeField] private bool _announceRooms = true;
        [Tooltip("Optional — the scene's directional light. Dimmed and tinted with the world the player is in (World Form › Atmosphere); empty = the sun stays as it is")]
        [SerializeField] private Light _sun;
        [Tooltip("Outline every room along its wall tops in its room type's colour and label it from above (id, place, room type, layout, faction, tier), for reading a generated map in the Scene view. /overview in the dev console hides or shows it")]
        [SerializeField] private bool _roomOverview = true;

        // The settings the level is built with: the asset, or once built with Build Worlds on, a
        // copy of it that builds the worlds (destroyed with the level).
        public LevelBuildSettings Settings => _built != null ? _built : _settings;
        // The asset itself, for editor tools that keep a reference to it (the Room Lab).
        public LevelBuildSettings SettingsAsset => _settings;
        // Build Worlds: the worlds and areas built whatever the asset says.
        public bool BuildWorlds => _buildWorlds;
        private LevelBuildSettings _built;
        public Seed        Seed   { get; private set; }
        public MapGraph    Graph  { get; private set; }
        public LevelLayout Layout { get; private set; }

        // What was placed in each room, by node id (RoomPopulator.RoomObjects).
        private IReadOnlyDictionary<int, List<GameObject>> _roomObjects = new Dictionary<int, List<GameObject>>();
        // Added when the level is built with a culling camera; follows Cull Hidden Rooms.
        private RoomCuller _culler;

        // What was placed in the first room of this type (furniture, fixtures, its centrepiece);
        // empty when the level has none.
        public IReadOnlyList<GameObject> ObjectsInRoom(MapNodeType type)
        {
            MapNode node = Graph?.FindFirst(type);
            return node != null && _roomObjects.TryGetValue(node.Id, out List<GameObject> objects)
                ? objects
                : Array.Empty<GameObject>();
        }

        // Where the graph came from (PickSource).
        private LevelSource _source;
        // Meshes, materials and the map texture made for this level, freed with it.
        private readonly GeneratedAssets _assets = new();
        // The run modifiers the map was generated with (a MapGraphAsset's are recovered from its seed).
        public IReadOnlyList<MapRunModifier> Modifiers { get; private set; } = Array.Empty<MapRunModifier>();
        // How much the run's warnings add to the level's loot.
        private float LootLuck => new MapRunTuning(Modifiers).LootLuck;

        private void Awake()
        {
            if (_settings == null)
            {
                Debug.LogError($"{name}: LevelBuilder needs a LevelBuildSettings asset.", this);
                return;
            }

            if (_buildWorlds && !_settings.BuildsWorlds) _built = _assets.Track(_settings.WithWorlds());
            _source = PickSource();
            Seed  = _source.ResolveSeed(_seed);
            Graph = _source.BuildGraph(Settings, Seed);
            Modifiers = _source.Modifiers;
            if (Graph == null)
            {
                Debug.LogError($"{name}: LevelBuilder needs a map graph asset, or map generation settings with content and a layout.", this);
                return;
            }

            Layout = _source.LayoutBuilder(Settings).Build(Graph, _source.NodeSpacing, Seed, _source.Content);
            var hierarchy = new LevelHierarchy(transform, Layout);
            var populator = new RoomPopulator(Settings, Layout, hierarchy, LevelSeeds.Contents(Seed));
            List<PlannedObjective> objectives = PlanObjectives(populator);

            // Furnished first, so the overgrowth leaves the furniture's floor bare; both before the
            // geometry, which builds the overgrowth with the floor.
            populator.FurnishRooms();
            BeatReview.ReviewSupplies(Layout, Settings, populator.PropsOf);
            new OvergrowthPlanner(Layout.TileSize).PlanLevel(Layout, _source.Overgrowth(Settings), LevelSeeds.Overgrowth(Seed));

            // Rooms are built apart only when something will hide them.
            RoomShells shells = _cullingCamera != null ? new RoomShells() : null;
            var geometry = new LevelGeometryBuilder(Settings, _assets, shells);
            var lights = new RoomLightBuilder(Settings, LevelSeeds.Lighting(Seed));
            var air = new AmbientEffectsBuilder(Settings, _assets, LevelSeeds.AmbientEffects(Seed));
            LockBossRoom(geometry, objectives);
            foreach (int deck in Layout.Decks)
            {
                LevelLayout view = Layout.ViewOf(deck);
                geometry.Build(view, hierarchy.Geometry(deck));
                geometry.PlaceDoors(view, hierarchy.Connections(deck));
                new DoorwaySignBuilder(Settings, _assets).Build(view, hierarchy.Connections(deck));
                new StairwellSignsBuilder(Settings, _assets).Build(view, hierarchy.Connections(deck));
                if (Settings.LightFactionRooms) lights.Build(view, hierarchy.Geometry(deck));
                if (Settings.AmbientEffects) air.Build(view, hierarchy.Geometry(deck));
            }

            populator.PlaceProps();
            _roomObjects = populator.RoomObjects;
            var hallwayObjects = HallwayPopulator.Place(Settings.Hallways, Layout, Settings, hierarchy, LevelSeeds.Hallways(Seed));
            populator.PlaceKeys(Graph, geometry.Gates);
            PlaceExit(populator);
            foreach (string warning in Layout.Warnings)
                Debug.LogWarning($"{name}: {warning}", this);
            ApplyLootLuck();
            // After the luck, which is part of what each piece adds to the level's finds.
            SearchLootDistributor.Distribute(Layout, Graph, populator.RoomObjects, geometry.SearchableFixtures, hallwayObjects, Settings.SearchLoot, LevelSeeds.SearchFinds(Seed), transform);

            if (_navMesh != null) _navMesh.BuildNavMesh();
            if (_navMesh != null && _vaultLowCover) new VaultLinkBuilder().Build(Layout, transform, populator.Furniture, _navMesh.agentTypeID);
            // Hundreds of probes on a big level: done here, during the load, not on the frame an
            // enemy first wants cover.
            if (_coverMap != null) _coverMap.Rebuild();
            if (_reinforcements != null)
                _reinforcements.FollowRoute(new LevelRoute(Layout, Graph, transform, room => Settings.TuningFor(room).NoReinforcements));
            populator.SpawnEnemies();
            populator.SpawnFauna();
            new RoomEncounterBuilder(_encounters, Layout, Graph, transform, populator, _player, _worldMap,
                                     LevelSeeds.Encounters(Seed), LootLuck).Build();

            StartObjectives(objectives, populator, geometry);
            PracticalLights.SwitchOn(Layout, transform, populator.RoomObjects);
            PlacePlayer(populator);
            FitWorldMap();
            PlayerRoomTracker playerRoom = TrackPlayer();
            AnnounceRooms(playerRoom);
            AddAtmosphere(playerRoom);
            AddRoomTravel(populator);
            RoomCuller culler = AddRoomCulling(populator, playerRoom, shells, air.Rooms);
            AddGroundCover(culler);
            // Last, so neither the NavMesh nor the cover map ever sees it.
            if (_roomOverview) AddOverviewCommand(BuildOverview());
        }

        // Every deck's room outlines and labels, under one object the dev console can hide.
        private GameObject BuildOverview()
        {
            var builder = new RoomOverviewBuilder(Settings, _assets);
            if (!Layout.HasSeveralDecks) return builder.Build(Layout, transform);

            var overview = new GameObject("RoomOverview");
            overview.transform.SetParent(transform, false);
            foreach (int deck in Layout.Decks)
            {
                var deckOverview = new GameObject($"Deck {deck}").transform;
                deckOverview.SetParent(overview.transform, false);
                deckOverview.localPosition = Vector3.up * Layout.DeckBase(deck);
                builder.Build(Layout.ViewOf(deck), deckOverview);
            }
            return overview;
        }

        // The dev console's /overview, wherever the player carries one: hides or shows the room labels and outlines.
        private void AddOverviewCommand(GameObject overview)
        {
            if (overview == null || !TryGetConsole(out DevCommands commands)) return;
            commands.Console.Register("overview", "", "Hide or show the room type outlines and labels above every room",
                _ =>
                {
                    overview.SetActive(!overview.activeSelf);
                    return overview.activeSelf ? "Room overview shown." : "Room overview hidden.";
                });
        }

        // Which room the player is in, worked out once for everything that follows them; null without a player.
        private PlayerRoomTracker TrackPlayer()
        {
            if (_player == null) return null;
            var tracker = gameObject.AddComponent<PlayerRoomTracker>();
            tracker.Begin(Layout, transform, _player);
            return tracker;
        }

        private void AnnounceRooms(PlayerRoomTracker playerRoom)
        {
            if (!_announceRooms || playerRoom == null) return;

            var announcer = gameObject.AddComponent<RoomArrivalAnnouncer>();
            if (_source.IsGallery) announcer.BeginGallery(playerRoom, Settings.TerritoryDepth);
            else                  announcer.Begin(playerRoom);
        }

        // The fog, sun, ambient light and wind of the world the player is in (World Form › Atmosphere).
        private void AddAtmosphere(PlayerRoomTracker playerRoom)
        {
            if (playerRoom == null) return;
            var wind = gameObject.AddComponent<WindDriver>();
            gameObject.AddComponent<AtmosphereDirector>().Begin(playerRoom, _sun, wind, Settings.AtmosphereBlendSeconds);
        }

        // Hundreds of props and every room's shell a level; the GPU's occlusion culling skips hidden
        // ones too, but this spares even sending them (RoomCuller).
        // `air`: each room's ambient effects, hidden (and paused) with its furniture.
        private RoomCuller AddRoomCulling(RoomPopulator populator, PlayerRoomTracker playerRoom, RoomShells shells,
                                          IReadOnlyDictionary<int, GameObject> air)
        {
            if (_cullingCamera == null) return null;

            _culler = gameObject.AddComponent<RoomCuller>();
            _culler.Begin(Layout, transform, _cullingCamera, playerRoom, populator.RoomObjects, shells);
            foreach (KeyValuePair<int, GameObject> room in air) _culler.AddFurniture(room.Key, room.Value);
            _culler.enabled = _cullHiddenRooms;
            if (!TryGetConsole(out DevCommands commands)) return _culler;
            _cullingCamera.TryGetComponent(out CameraCuller viewCulling);
            commands.Console.Register("cull", "[rooms|view]",
                "Switch culling on or off, to compare while profiling: rooms out of sight (rooms), the camera's own view limits (view), or both",
                args => ToggleCulling(args, viewCulling),
                example: "/cull rooms", complete: (_, i) => i == 0 ? CullKinds : null);
            return _culler;
        }

        private static readonly string[] CullKinds = { "rooms", "view" };

        // No argument switches both off if either is on, else both on, so one command always
        // gives the unculled baseline and back.
        private string ToggleCulling(string[] args, CameraCuller view)
        {
            string kind = args.Length > 0 ? args[0].ToLowerInvariant() : "";
            if (kind != "" && kind != "rooms" && kind != "view") return "Use /cull, /cull rooms or /cull view.";
            if (kind == "view" && view == null) return "The culling camera has no CameraCuller.";

            bool anyOn = _cullHiddenRooms || (view != null && view.enabled);
            if (kind != "view")  SetRoomCulling(kind == "rooms" ? !_cullHiddenRooms : !anyOn);
            if (kind != "rooms" && view != null) view.enabled = kind == "view" ? !view.enabled : !anyOn;

            return $"Rooms out of sight: {(_cullHiddenRooms ? "culled" : "drawn")}. Camera view limits: {(view != null && view.enabled ? "on" : "off")}.";
        }

        private void SetRoomCulling(bool on)
        {
            _cullHiddenRooms = on;
            _culler.enabled  = on;
        }

        // The grass over rolling ground (World Form › Ground Cover), drawn instanced and hidden with
        // its room while the culler hides it.
        private void AddGroundCover(RoomCuller culler)
        {
            var cover = gameObject.AddComponent<GroundCoverRenderer>();
            cover.Begin(Layout, transform, _cullingCamera, culler, LevelSeeds.GroundCover(Seed));
            if (!cover.enabled) Destroy(cover);
        }

        // Ticking Cull Hidden Rooms in the Inspector during play switches the culling straight away.
        private void OnValidate()
        {
            if (_culler != null) _culler.enabled = _cullHiddenRooms;
        }

        // The dev console the level's commands go on: the player's, when it carries one.
        private bool TryGetConsole(out DevCommands commands)
        {
            commands = null;
            return _player != null && _player.TryGetComponent(out commands);
        }

        // The dev console's /room, wherever the player carries one.
        private void AddRoomTravel(RoomPopulator populator)
        {
            if (!TryGetConsole(out DevCommands commands) || !_player.TryGetComponent(out PlayerMovement movement)) return;
            new RoomTravelCommand(Layout, transform, movement, populator.RoomCenter).Register(commands.Console);
        }

        // Only when the player can track quests; the same seed always plans the same objectives.
        private List<PlannedObjective> PlanObjectives(RoomPopulator populator)
        {
            var none = new List<PlannedObjective>();
            if (_objectives == null || _player == null || !_player.TryGetComponent(out QuestTracker _)) return none;

            RandomStream random = LevelSeeds.Objectives(Seed).Stream();
            var planner = new MapObjectivePlanner(Graph, random,
                node => Layout.Rooms.TryGetValue(node.Id, out LevelRoom room) && populator.WillHaveEnemies(room));
            return planner.Plan(_objectives.Templates, _objectives.MainCount.Evaluate(random), _objectives.SideCount.Evaluate(random));
        }

        // With main objectives, every way into the Boss room gets a door that waits on them.
        private void LockBossRoom(LevelGeometryBuilder geometry, List<PlannedObjective> objectives)
        {
            MapNode boss = Graph.FindFirst(MapNodeType.Boss);
            if (boss == null || !objectives.Exists(o => o.IsMain)) return;

            geometry.ObjectiveDoorPrefab = _objectives.BossDoorPrefab != null ? _objectives.BossDoorPrefab : Settings.TerminalDoorPrefab;
            foreach (MapConnection connection in Graph.Connections)
                if (connection.Connects(boss.Id)) geometry.ObjectiveGated.Add(connection);
        }

        private void StartObjectives(List<PlannedObjective> objectives, RoomPopulator populator, LevelGeometryBuilder geometry)
        {
            if (objectives.Count == 0) return;

            int mainCount = objectives.FindAll(o => o.IsMain).Count;
            var bossLocks = new List<ConditionLock>();
            foreach (GameObject door in geometry.ObjectiveDoors)
            {
                ConditionLock bossLock = door.GetComponentInChildren<ConditionLock>();
                if (bossLock == null)
                {
                    Debug.LogWarning($"{name}: the Boss room's objective door has no ConditionLock, so it can't wait on the main objectives.", door);
                    continue;
                }
                bossLock.SetLabel("Objectives");
                bossLock.SetRequired(mainCount);
                bossLocks.Add(bossLock);
            }

            var runner = gameObject.AddComponent<MapObjectiveRunner>();
            runner.Begin(objectives, Layout.Rooms, _objectives, populator, _player.GetComponent<QuestTracker>(), bossLocks,
                         LootLuck, LevelSeeds.ObjectiveRewards(Seed));
        }

        // In Start, not Awake: the HUD subscribes to FeedbackBus in its OnEnable, after this
        // builder (which runs first) has woken.
        private void Start()
        {
            foreach (MapRunModifier modifier in Modifiers)
            {
                string message = string.IsNullOrEmpty(modifier.Description)
                    ? modifier.DisplayName
                    : $"{modifier.DisplayName}: {modifier.Description}";
                FeedbackBus.Notify(message, modifier.Kind == MapRunModifierKind.Warning ? NotificationStyle.Warning : NotificationStyle.Info);
            }
        }

        // Warnings pay out through the level's loot containers (chests, caches): props and
        // centrepieces placed under this builder.
        private void ApplyLootLuck()
        {
            float luck = LootLuck;
            if (luck <= 0f) return;

            foreach (LootDropper dropper in GetComponentsInChildren<LootDropper>(true))
                dropper.AddLuck(luck);
        }

        // What the Inspector was given, first match: the room generator, the gallery, a graph
        // asset, else the generation settings (which may have nothing to generate).
        private LevelSource PickSource()
        {
            if (_roomGenerator != null) return new RoomGeneratorLevelSource(_roomGenerator);
            if (_gallery != null)       return new GalleryLevelSource(_gallery);
            if (_graphAsset != null)    return new SavedGraphLevelSource(_graphAsset);
            return new GeneratedMapLevelSource(_generation);
        }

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

        private void FitWorldMap()
        {
            if (_worldMap == null) return;
            if (_blueprintMap)
            {
                FitBlueprintMap();
                return;
            }

            Rect bounds = Layout.LocalBounds();
            const float Margin = 10f;
            _worldMap.SetBounds(
                transform.TransformPoint(new Vector3(bounds.center.x, 0f, bounds.center.y)),
                bounds.size + Vector2.one * Margin * 2f);
        }

        private void OnDestroy() => _assets.DestroyAll();

        // The map covers exactly what the blueprint image does, so the image needs no scaling. A
        // level of several decks gets a plan of each, in one frame, and shows the plan of the deck
        // the player is on (DeckMapFollower).
        private void FitBlueprintMap()
        {
            RectInt frame = LevelBlueprint.TileBoundsOfEveryDeck(Layout);
            var plans = new Dictionary<int, Texture>();
            Vector2 frameSize = default, frameCentre = default;
            foreach (int deck in Layout.Decks)
                plans[deck] = RenderPlan(Layout.ViewOf(deck), frame, out frameSize, out frameCentre);
            _worldMap.SetBounds(transform.TransformPoint(new Vector3(frameCentre.x, 0f, frameCentre.y)), frameSize);
            _worldMap.SetBackground(plans[LevelLayout.StartDeck]);
            if (Layout.HasSeveralDecks && _player != null)
                gameObject.AddComponent<DeckMapFollower>().Begin(Layout, transform, _player, _worldMap, plans);
        }

        // One floor plan as a texture, framed on `frame`'s tiles; `size` and `centre`: the ground
        // it covers, in the level's space.
        private Texture2D RenderPlan(LevelLayout layout, RectInt frame, out Vector2 size, out Vector2 centre)
        {
            Color32[] pixels = LevelBlueprint.Render(layout, Settings, LevelBlueprint.Fill.RoomType,
                                                     out int width, out int height, out Vector2Int tileOrigin, fitTo: frame);
            var texture = _assets.Track(new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                name       = layout.PlanDeck == LevelLayout.StartDeck ? "LevelBlueprint" : $"LevelBlueprint_Deck{layout.PlanDeck}",
                filterMode = FilterMode.Bilinear,
                wrapMode   = TextureWrapMode.Clamp,
            });
            texture.SetPixels32(pixels);
            texture.Apply(false);

            float tile = layout.TileSize;
            size = new Vector2(width, height) / LevelBlueprint.PixelsPerTile * tile;
            centre = (Vector2)tileOrigin * tile + size * 0.5f;
            return texture;
        }

        private LevelRoom FindRoom(MapNodeType type)
        {
            foreach (LevelRoom room in Layout.Rooms.Values)
                if (room.Node.Type == type) return room;
            return null;
        }
    }
}
