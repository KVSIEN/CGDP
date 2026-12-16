using System.Collections.Generic;
using UnityEngine;
using CGD.Map;
using Unity.AI.Navigation;
using CGD.Enemies;
using CGD.Factions;
using CGD.Interaction;

namespace CGD.Level
{
    // Builds floors, walls, room structure (pillars, inner walls), the overgrowth on overgrown
    // rooms' floors and stairwells for a LevelLayout under a parent transform, and its doors
    // (PlaceDoors) under another: a level of several decks is built a deck at a time, from each
    // deck's view of the layout (ViewOf) under parents at that deck's height (LevelHierarchy). Walls come from
    // LevelWallBuilder (dressed with the settings' wall kit when there is one: the boxes then
    // only collide, but for the infill — lintels, sills, windows — which the kit has no pieces
    // for); doorways are simply where a corridor tile meets a room tile.
    //
    // The solid pieces are laid as boxes (DeckSolids), floor and ceiling tiles merged into as few
    // boxes as fit (TileSlabs), the faces pressed against each other hidden (HiddenFaceCuller), and
    // each part made into meshes in chunks the camera can cull (BoxMeshBuilder), their colliders
    // cooked together at the end (MeshColliderBaker).
    //
    // Given RoomShells, every chunk is split per room as well (ChunkGrid): what is laid for a room
    // (its floor, walls, structure, ceiling, ground, growth, dome and prefabs) goes into meshes of
    // its own, recorded in the shells, so RoomCuller can hide the whole room while it can't be
    // seen. Corridors, stairwells and what two rooms share stay in shared meshes, always drawn.
    public partial class LevelGeometryBuilder
    {
        private static readonly Vector2Int[] Neighbours =
        {
            new(-1, -1), new(0, -1), new(1, -1), new(-1, 0), new(1, 0), new(-1, 1), new(0, 1), new(1, 1),
        };

        private readonly LevelBuildSettings _settings;
        private readonly GeneratedAssets _assets;
        private readonly RoomShells _shells;
        // The sky domes' vista materials and textures, made once for every deck (null: none drawn).
        private readonly VistaMaterials _vistas;
        // The parts' colliders, cooked together at the end of each Build.
        private readonly MeshColliderBaker _colliders = new();

        // `assets` collects the meshes and materials made here, for the level's owner to free.
        // `shells`: given (when something will hide rooms), rooms are built apart and recorded there.
        public LevelGeometryBuilder(LevelBuildSettings settings, GeneratedAssets assets, RoomShells shells = null)
        {
            _settings = settings;
            _assets   = assets;
            _shells   = shells;
            _vistas   = settings.SkyVistaMaterial != null ? new VistaMaterials(settings.SkyVistaMaterial, assets) : null;
        }

        // The gate placed on each Locked or Secret connection, so the populator can wire
        // up what opens it (a terminal lock's terminals).
        public Dictionary<MapConnection, GameObject> Gates { get; } = new();

        // Connections whose door is replaced by ObjectiveDoorPrefab (the Boss room's, while it
        // waits on main objectives); the doors placed there end up in ObjectiveDoors.
        public HashSet<MapConnection> ObjectiveGated { get; } = new();
        public GameObject ObjectiveDoorPrefab { get; set; }
        public List<GameObject> ObjectiveDoors { get; } = new();

        // The fixtures built with a loot container on them (a highland beat's cache, a cache on a
        // watchtower's top), with their room, so they share in the level's search finds as the
        // room's furniture does (SearchLootDistributor).
        public List<(LevelRoom Room, GameObject Placed)> SearchableFixtures { get; } = new();

        public void Build(LevelLayout layout, Transform parent)
        {
            var grid = new ChunkGrid(_settings.GeometryChunkSize, byRoom: _shells != null);
            var solids = new DeckSolids(grid);
            var floorSlabs = new TileSlabs(layout);
            LevelWallPlan wallPlan = LevelWallPlan.Create(layout, _settings);
            var kits = new WallKitChoice(layout, _settings.WallKitFor);

            // 1. Lay every piece: box-built ones into `solids`, prefabs (columns, lifts, landmarks)
            //    straight under `parent`.
            Dictionary<Vector2Int, LevelRoom> outerRing = AddFloors(layout, floorSlabs, solids);
            AddPieces(layout, wallPlan, grid, solids, parent);
            AddCastles(layout, wallPlan, kits, solids.Stone);
            // 2. Merge the floor tiles into boxes, then hide the faces pressed against each other.
            floorSlabs.Build();
            HiddenFaceCuller.Cull(solids.Drawn(wallsDrawn: _settings.WallKit == null));
            // 3. Make the deck's solid parts, then what is built apart from them.
            CreateParts(layout, wallPlan, kits, solids, parent);
            BuildOvergrowth(layout, grid, parent);
            BuildGround(layout, grid, parent);
            new FloorStripeBuilder(_settings, layout).Build(_assets, parent);
            bool roofedBuildings = HasRoofs(layout);
            if (_settings.BuildCeilings || roofedBuildings || HasRoofedForms(layout)) BuildCeilings(layout, outerRing, wallPlan, grid, parent);
            if (roofedBuildings && _settings.LightBuildings) new BuildingLightBuilder(_settings).Build(layout, parent);
            if (_settings.BuildSkyDomes && _settings.SkyDomeMaterial != null) new SkyDomeBuilder(_settings, _assets, _vistas).Build(layout, parent, _shells);
            // 4. Cook every part's collider at once.
            _colliders.Bake();
        }

        // Everything standing on the floors: the corridors' diagonal notches, walls, room structure,
        // raised floors, lifts, ladders, stairwells and corridor flights.
        private void AddPieces(LevelLayout layout, LevelWallPlan wallPlan, ChunkGrid grid, DeckSolids solids, Transform parent)
        {
            var elevation  = new ElevationGeometryBuilder(_settings, layout);
            var stairwells = new StairwellGeometryBuilder(_settings, layout);
            var ladders    = new LadderGeometryBuilder(_settings, layout);
            var lifts      = new LiftGeometryBuilder(_settings, layout);

            foreach (var fill in wallPlan.Fills)
            {
                float rise = FillRise(layout, fill);
                AddFill(layout, solids.CorridorFloors, fill, rise - _settings.FloorThickness, rise);
            }
            new LevelWallBuilder(_settings, layout, solids.Walls, solids.WallInfill).Build(wallPlan);
            foreach (LevelRoom room in layout.Rooms.Values)
            using (grid.OwnedBy(room))
            {
                if (room.Structure != null) AddStructure(layout, room, solids.Structure, solids.LowCover, parent);
                elevation.Build(room, solids.Stairs, solids.Slopes, solids.Railings, solids.LowCover, solids.Decks, parent);
                if (room.Structure != null)
                {
                    foreach (Gallery gallery in room.Structure.Galleries) lifts.Build(room.Structure, gallery.Lift, solids.Railings, parent);
                    foreach (LiftShaft lift in room.Structure.Lifts) lifts.Build(room.Structure, lift, solids.Railings, parent);
                    foreach (LedgeLadder ladder in room.Structure.LedgeLadders) ladders.Build(room.Structure, ladder, solids.Railings, parent);
                }
                if (room.Landmark != null) PlaceLandmark(layout, room, parent);
            }
            // Each stairwell with the deck at its foot.
            foreach (LevelStairwell stairwell in layout.Stairwells)
                if (stairwell.LowerDeck == layout.PlanDeck) stairwells.Build(stairwell, solids.Stairs, TowerWalls(layout, stairwell, solids), parent);
            // Each hatch ladder with the deck at its foot.
            foreach (LevelLadder ladder in layout.Ladders)
                if (ladder.LowerDeck == layout.PlanDeck) ladders.Build(ladder, solids.Railings, solids.Structure, parent);
            AddCorridorFlights(layout, solids.Stairs, parent);
        }

        private void CreateParts(LevelLayout layout, LevelWallPlan wallPlan, WallKitChoice kits, DeckSolids solids, Transform parent)
        {
            CreatePart("RoomFloors", solids.RoomFloors, _settings.FloorMaterial, parent);
            foreach (var (faction, floors) in solids.FactionFloors)
                CreatePart($"RoomFloors_{faction.name}", floors, TintedFloor(faction), parent);
            CreatePart("CorridorFloors", solids.CorridorFloors, _settings.CorridorFloorMaterial, parent);
            GameObject wallBoxes = CreatePart("Walls", solids.Walls, _settings.WallMaterial, parent);
            if (wallBoxes != null) wallBoxes.AddComponent<BoundaryWall>();
            if (_settings.WallKit != null)
            {
                if (wallBoxes != null)
                    foreach (MeshRenderer renderer in wallBoxes.GetComponentsInChildren<MeshRenderer>()) renderer.enabled = false;
                PlaceWallKit(layout, wallPlan, kits, parent);
            }
            GameObject infill = CreatePart("WallInfill", solids.WallInfill, _settings.WallMaterial, parent);
            if (infill != null) infill.AddComponent<BoundaryWall>();
            foreach (var (material, stone) in solids.Stone.Meshes)
            {
                GameObject part = CreatePart(material != null ? $"Stone_{material.name}" : "Stone", stone, material, parent);
                if (part != null) part.AddComponent<BoundaryWall>();
            }
            CreatePart("Structure", solids.Structure, _settings.WallMaterial,     parent);
            CreatePart("LowCover",  solids.LowCover,  _settings.LowCoverMaterial, parent);
            CreatePart("Stairs",    solids.Stairs,    _settings.FloorMaterial,    parent);
            CreatePart("Slopes",    solids.Slopes,    _settings.FloorMaterial,    parent);
            CreatePart("Railings",  solids.Railings,  _settings.LowCoverMaterial, parent);
            CreatePart("Decks",     solids.Decks,     _settings.FloorMaterial,    parent);
        }

        // Curved-wall rooms also get floor on the ring of tiles around them: their diagonal
        // walls cut through those tiles. Returns that ring, with the room each tile is for.
        // Faction-held rooms get their own floor mesh in the faction's tint. The tiles go into
        // `slabs`, which merges them into boxes when built.
        private Dictionary<Vector2Int, LevelRoom> AddFloors(LevelLayout layout, TileSlabs slabs, DeckSolids solids)
        {
            var extra = new Dictionary<Vector2Int, LevelRoom>();
            foreach (Vector2Int t in layout.WalkableTiles)
            {
                // A stairwell's shaft is open from the lower deck to the upper deck's ceiling; its flights are its floor.
                if (layout.StairwellAt(t) != null) continue;
                // A hatch ladder's hole in the upper room's floor.
                if (layout.LadderAt(layout.PlanDeck, t) is { } hatch && hatch.UpperDeck == layout.PlanDeck) continue;
                LevelRoom room = layout.RoomAt(t);
                if (layout.IsCorridor(t)) AddCorridorTile(layout, slabs, solids.CorridorFloors, t);
                else AddFloorTile(slabs, solids.FloorsOf(room?.Faction), t, room);

                if (room == null || !room.Footprint.CurvedWalls) continue;
                foreach (Vector2Int n in Neighbours)
                    if (!layout.IsWalkable(t + n)) extra[t + n] = room;
            }
            foreach (var (t, room) in extra) AddFloorTile(slabs, solids.FloorsOf(room.Faction), t, room);
            return extra;
        }

        // A copy of the floor material shifted toward the faction's colour.
        private Material TintedFloor(FactionDefinition faction)
        {
            if (_settings.FloorMaterial == null) return null;
            var material = _assets.Track(new Material(_settings.FloorMaterial) { name = $"{_settings.FloorMaterial.name} ({faction.DisplayName})" });
            material.color = Color.Lerp(material.color, faction.Color, faction.FloorTint);
            return material;
        }

        // Buildings standing in open-air rooms, or pockets of an underground world.
        // A building's roof is as high as its storey, which can be lower than the walls of the room round it.
        private static float RoofHeightAt(LevelRoom room, Vector2Int tile) =>
            room.Structure != null && room.Structure.IsInRoofedSpace(tile) ? room.Structure.RoofHeight(tile) : room.WallHeight;

        private static bool HasRoofs(LevelLayout layout)
        {
            foreach (LevelRoom room in layout.Rooms.Values)
                if (room.Structure != null && room.Structure.HasRoofs) return true;
            return false;
        }

        private static bool HasRoofedForms(LevelLayout layout)
        {
            foreach (LevelRoom room in layout.Rooms.Values)
                if (room.Form != null && room.Form.Roofed) return true;
            return false;
        }

        // A slab on top of every tile at its room's wall height (corridors at the default),
        // merged into as few boxes as it can (TileSlabs). Rooms with an open ceiling stay open,
        // except for the buildings standing in them (a town's), which are roofed even when the
        // level builds no ceilings, as are the rooms of a roofed world (WorldForm › Roofed). The ceiling is left out of the NavMesh so nothing walks on
        // the roof. With RoomShells, records which rooms (every tile) and corridor tiles the ceiling closes overhead.
        private void BuildCeilings(LevelLayout layout, Dictionary<Vector2Int, LevelRoom> outerRing, LevelWallPlan wallPlan, ChunkGrid grid, Transform parent)
        {
            var ceilings = new BoxMeshBuilder(grid);
            var slabs = new TileSlabs(layout);
            float thickness = _settings.FloorThickness;
            var openToTheSky = new HashSet<LevelRoom>();
            foreach (LevelRoom room in layout.Rooms.Values)
                if (layout.IsOpenToTheSky(room)) openToTheSky.Add(room);
            // Rooms with a ceiling over some of their tiles, and over not all of them.
            var covered = new HashSet<LevelRoom>();
            var uncovered = new HashSet<LevelRoom>();
            void Add(Vector2Int t, LevelRoom room)
            {
                bool ceiled = AddCeiling(t, room);
                if (room != null) (ceiled ? covered : uncovered).Add(room);
                else if (ceiled) _shells?.CloseOverCorridor(layout.PlanDeck, t);
            }
            bool AddCeiling(Vector2Int t, LevelRoom room)
            {
                // The deck at a stairwell's foot leaves it open to the deck above.
                if (layout.StairwellAt(t) is { } stairwell && stairwell.LowerDeck == layout.PlanDeck) return false;
                // And over a hatch ladder, up through the room above.
                if (layout.LadderAt(layout.PlanDeck, t) is { } ladder && ladder.LowerDeck == layout.PlanDeck) return false;
                bool open = room != null ? openToTheSky.Contains(room) : layout.TryGetThreshold(t, out LevelThreshold threshold) && threshold.OpenToSky;
                bool roofed = room != null && ((room.Structure != null && room.Structure.IsRoofed(t))
                                               || (!open && room.Form != null && room.Form.Roofed));
                if (!roofed && (!_settings.BuildCeilings || open)) return false;
                float height = room != null ? RoofHeightAt(room, t) : layout.CorridorTop(t, _settings.WallHeight);
                using (grid.OwnedBy(room))
                    slabs.Add(ceilings, t, height, height + thickness);
                return true;
            }
            foreach (Vector2Int t in layout.WalkableTiles) Add(t, layout.RoomAt(t));
            foreach (var (t, room) in outerRing) Add(t, room);
            slabs.Build();
            if (_shells != null)
                foreach (LevelRoom room in covered)
                    if (!uncovered.Contains(room)) _shells.CloseOver(room);

            // Over the notches a diagonal corridor's walls take in (corridors are always ceiled when the level is).
            if (_settings.BuildCeilings)
                foreach (var fill in wallPlan.Fills)
                {
                    float top = _settings.WallHeight + FillRise(layout, fill);
                    AddFill(layout, ceilings, fill, top, top + thickness);
                }
            HiddenFaceCuller.Cull(new[] { ceilings });

            GameObject part = CreatePart("Ceilings", ceilings, _settings.CeilingMaterial, parent, _settings.CeilingLayer);
            if (part != null) part.AddComponent<NavMeshModifier>().ignoreFromBuild = true;
        }

        // The surface of rolling ground (GroundMeshBuilder), one part per look (the outdoor ground
        // material of the world each tile is built as, WorldForm › Outdoor Ground, or the floor's: a
        // hidden valley in a cave is the highlands' ground), in chunks like the floors.
        private void BuildGround(LevelLayout layout, ChunkGrid grid, Transform parent)
        {
            var ground = new MeshesByMaterial<GroundMeshBuilder>(() => new GroundMeshBuilder(grid));
            foreach (LevelRoom room in layout.Rooms.Values)
            {
                if (room.Structure == null || !room.Structure.HasGround) continue;

                using var owned = grid.OwnedBy(room);
                int highest = GroundMeshBuilder.HighestLevel(room);
                foreach (Vector2Int tile in room.Footprint.Tiles)
                    if (room.Structure.IsGround(tile))
                        ground.For(GroundMaterial(room.FormAt(tile)?.OutdoorGround)).AddTile(layout, room, tile, highest);
            }
            CreateSurfaceParts("Ground", ground, parent);
        }

        // The growth lying on overgrown rooms' floors (LevelRoom.Overgrowths): one part per look, in
        // chunks like the floors, walked on and in the NavMesh like the floor under it.
        private void BuildOvergrowth(LevelLayout layout, ChunkGrid grid, Transform parent)
        {
            var growth = new MeshesByMaterial<OvergrowthMeshBuilder>(() => new OvergrowthMeshBuilder(grid));
            foreach (LevelRoom room in layout.Rooms.Values)
            using (grid.OwnedBy(room))
                foreach (OvergrowthField field in room.Overgrowths)
                    growth.For(GroundMaterial(field.Profile)).AddField(layout, room, field);
            CreateSurfaceParts("Overgrowth", growth, parent);
        }

        // What a ground or growth is drawn in: its profile's material, else the floor's.
        private Material GroundMaterial(OvergrowthProfile profile) =>
            profile != null && profile.Material != null ? profile.Material : _settings.FloorMaterial;

        // A part of the level for each material's surface that holds anything, named `name`_material.
        private void CreateSurfaceParts<T>(string name, MeshesByMaterial<T> surfaces, Transform parent) where T : class, IChunkedMesh
        {
            foreach ((Material material, T mesh) in surfaces.Meshes)
            {
                if (mesh.IsEmpty) continue;
                string part = material != null ? $"{name}_{material.name}" : name;
                CreatePart(part, mesh.ToMeshes(part), material, parent);
            }
        }

        // A tile's slab: its floor's thickness under it, reaching down to the lowest floor beside
        // it in a room with raised or sunken floor (ElevationGeometryBuilder.FloorSpan). Rolling
        // ground lies on a slab at the lowest level round the tile, under the smooth surface.
        // Part of `room`'s shell (a tile outside every room: shared).
        private void AddFloorTile(TileSlabs slabs, BoxMeshBuilder floors, Vector2Int t, LevelRoom room)
        {
            using var owned = floors.OwnedBy(room);
            (float bottom, float top) = FloorSpan(room?.Structure, t);
            slabs.Add(floors, t, bottom, top);
        }

        // From the bottom of a tile's slab to its floor, metres over its deck's.
        private (float bottom, float top) FloorSpan(RoomStructure structure, Vector2Int t)
        {
            float floor = _settings.FloorThickness;
            if (structure != null && structure.IsGround(t))
            {
                float under = RoomElevation.HeightOf(LowestAround(structure, t));
                return (under - floor, under);
            }
            return structure != null && structure.HasElevation
                ? ElevationGeometryBuilder.FloorSpan(structure, t, floor)
                : (-floor, 0f);
        }

        // Metres a keep reaches under its deck's floor, below the rolling ground round it.
        private const float KeepFooting = 1f;

        // A static, solid piece of the level under one object named `name`: a child per chunk of
        // the builder, each drawn, collided with and (unless told otherwise) in the NavMesh.
        private GameObject CreatePart(string name, BoxMeshBuilder builder, Material material, Transform parent, int layer = -1) =>
            builder.IsEmpty ? null : CreatePart(name, builder.ToMeshes(name), material, parent, layer);

        // Each room's chunks join its shell (RoomShells).
        private GameObject CreatePart(string name, IEnumerable<ChunkMesh> meshes, Material material, Transform parent, int layer = -1)
        {
            GameObject part = NewStatic(name, layer, parent);
            foreach (ChunkMesh chunk in meshes)
            {
                MeshRenderer renderer = AddMesh(NewStatic(chunk.Mesh.name, layer, part.transform), _assets.Track(chunk.Mesh), material);
                _shells?.Add(chunk.Room, renderer);
            }
            return part;
        }

        private GameObject NewStatic(string name, int layer, Transform parent)
        {
            var go = new GameObject(name)
            {
                layer = layer >= 0 ? layer : _settings.GeometryLayer,
                isStatic = true,
            };
            go.transform.SetParent(parent, false);
            return go;
        }

        // Its collider gets the mesh once every part of the build is cooked (MeshColliderBaker).
        private MeshRenderer AddMesh(GameObject go, Mesh mesh, Material material)
        {
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            if (material != null) renderer.sharedMaterial = material;
            _colliders.Add(go.AddComponent<MeshCollider>(), mesh);
            return renderer;
        }
    }
}
