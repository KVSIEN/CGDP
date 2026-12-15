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
    public class LevelGeometryBuilder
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

        // The castles: each keep standing in this deck's rooms, and battlements on the walls standing
        // on keeps of the deck below, all in the stone of the world the keep stands in (StoneOf).
        private void AddCastles(LevelLayout layout, LevelWallPlan wallPlan, WallKitChoice kits, MeshesByMaterial<BoxMeshBuilder> stone)
        {
            AddKeeps(layout, stone);
            Battlements.Add(layout, wallPlan, kits, keep => stone.For(StoneOf(keep)), _settings.WallThickness,
                            _settings.FloorThickness, layout.DeckHeight - _settings.FloorThickness);
        }

        // A stairwell's walls: in its keep's stone when it is that keep's stair tower
        // (LevelLayout.CastleAt), else with the rest of the structure.
        private BoxMeshBuilder TowerWalls(LevelLayout layout, LevelStairwell stairwell, DeckSolids solids) =>
            layout.CastleAt(stairwell.LowerDeck, stairwell.Shaft.min) is { } keep ? solids.Stone.For(StoneOf(keep)) : solids.Structure;

        // The kit's stone of the outdoor room a keep stands in, else the walls' material.
        private Material StoneOf(LevelKeep keep)
        {
            Material stone = _settings.WallKitFor(keep.Lower)?.Stone;
            return stone != null ? stone : _settings.WallMaterial;
        }

        // Each keep (LevelLayout.Keeps) as solid stone, part of the outdoor room it stands in: from
        // under the ground up to the bottom of the floor on top of it, the upper room's or its porch's.
        private void AddKeeps(LevelLayout layout, MeshesByMaterial<BoxMeshBuilder> stones)
        {
            if (layout.Keeps.Count == 0) return;
            var slabs = new TileSlabs(layout);
            foreach (LevelKeep keep in layout.Keeps)
            {
                int deck = keep.Upper.Deck;
                float under = layout.DeckBase(deck);
                BoxMeshBuilder stone = stones.For(StoneOf(keep));
                using (stone.OwnedBy(keep.Lower))
                    foreach (Vector2Int tile in keep.Tiles)
                    {
                        LevelRoom above = layout.RoomAt(deck, tile);
                        slabs.Add(stone, tile, -KeepFooting, under + FloorSpan(above?.Structure, tile).bottom);
                    }
            }
            slabs.Build();
        }

        // The lowest level of the tile and the eight round it in the room: the surface never dips below it there.
        private static int LowestAround(RoomStructure structure, Vector2Int tile)
        {
            int lowest = structure.LevelOf(tile);
            for (int dy = -1; dy <= 1; dy++)
                for (int dx = -1; dx <= 1; dx++)
                {
                    var near = new Vector2Int(tile.x + dx, tile.y + dy);
                    if (structure.Contains(near)) lowest = Mathf.Min(lowest, structure.LevelOf(near));
                }
            return lowest;
        }

        // A corridor tile's slab: solid from under its deck's floor up to its own (a corridor climbing
        // to a raised doorway stands on what it climbs over), a flight's up to its foot.
        private void AddCorridorTile(LevelLayout layout, TileSlabs slabs, BoxMeshBuilder floors, Vector2Int t) =>
            slabs.Add(floors, t, -_settings.FloorThickness, layout.FloorHeight(t));

        // A flight on each corridor tile that climbs toward a raised doorway (CorridorSteps).
        private void AddCorridorFlights(LevelLayout layout, BoxMeshBuilder stairs, Transform parent)
        {
            foreach (LevelCorridor corridor in layout.Corridors)
            {
                if (corridor.Steps == null || corridor.Deck != layout.PlanDeck) continue;
                for (int i = 0; i < corridor.Tiles.Count; i++)
                    if (corridor.Steps.HasFlight(i))
                        FlightGeometry.Add(layout, _settings, corridor.Tiles[i], corridor.Steps.UpAt(i), layout.FloorHeight(corridor.Tiles[i]),
                                           RoomElevation.StepHeight, stairs, parent);
            }
        }

        // How high a diagonal corridor's notch stands (LevelWallPlan.Fills): the corridor's floor round its corner.
        private static float FillRise(LevelLayout layout, (Vector2 a, Vector2 corner, Vector2 b) fill) =>
            layout.CorridorRiseNear((fill.a + fill.corner + fill.b) / 3f);

        // A triangle of floor (or ceiling) a diagonal wall takes in (LevelWallPlan.Fills), from `bottom` to `top` metres.
        private static void AddFill(LevelLayout layout, BoxMeshBuilder boxes, (Vector2 a, Vector2 corner, Vector2 b) fill, float bottom, float top) =>
            boxes.AddPrism(fill.a * layout.TileSize, fill.corner * layout.TileSize, fill.b * layout.TileSize, bottom, top);

        // The interior prefab's origin goes on the room's south-west floor corner, or, for a
        // landmark placed turned, on the corner LandmarkTurn names, turned the same way.
        private void PlaceLandmark(LevelLayout layout, LevelRoom room, Transform parent)
        {
            if (room.Landmark.Prefab == null) return;
            Vector2Int min = room.Footprint.Bounds.min;
            Vector2 offset = LandmarkTurn.PrefabOffset(room.Landmark.SizeTiles, room.LandmarkTurns);
            Vector3 corner = new Vector3(min.x + offset.x, 0f, min.y + offset.y) * layout.TileSize;
            Quaternion turn = Quaternion.Euler(0f, LandmarkTurn.Yaw(room.LandmarkTurns), 0f);
            _shells?.Add(room, Object.Instantiate(room.Landmark.Prefab, parent.TransformPoint(corner), parent.rotation * turn, parent));
        }

        // Pieces short enough to shoot over go into `lowCover`, drawn in their own material, so
        // low and full-height cover read apart at a glance.
        private void AddStructure(LevelLayout layout, LevelRoom room, BoxMeshBuilder boxes, BoxMeshBuilder lowCover, Transform parent)
        {
            float tile = layout.TileSize;
            float height = room.WallHeight;

            foreach (StructurePillar pillar in room.Structure.Pillars)
            {
                // A pillar stands on the lowest floor round it, so it never floats over a ledge,
                // and reaches the ceiling (or, broken, its height above its own floor).
                float floor = LowestFloorAround(layout, pillar.Position);
                float own   = layout.FloorHeight(new Vector2Int(Mathf.FloorToInt(pillar.Position.x), Mathf.FloorToInt(pillar.Position.y)));
                Vector3 foot = new Vector3(pillar.Position.x * tile, floor, pillar.Position.y * tile);
                float h = pillar.Height > 0f ? Mathf.Min(pillar.Height + own - floor, height - floor) : height - floor;
                if (pillar.Prefab != null)
                {
                    // Pillar prefabs are 1 m wide and 1 m tall: stretched to this pillar, one
                    // column prefab fits every room height, broken columns included.
                    GameObject column = Object.Instantiate(pillar.Prefab, parent.TransformPoint(foot), parent.rotation, parent);
                    column.transform.localScale = Vector3.Scale(column.transform.localScale, new Vector3(pillar.Width, h, pillar.Width));
                    _shells?.Add(room, column);
                    continue;
                }
                (CoverHeights.IsLow(h) ? lowCover : boxes).AddBox(foot + Vector3.up * (h * 0.5f), new Vector3(pillar.Width, h, pillar.Width));
            }

            // Fixtures (a gate over a path, a camp's tent) stand on the ground at their spot, as
            // props do, turned the way they face.
            foreach (StructureFixture fixture in room.Structure.Fixtures)
            {
                if (fixture.Prefab == null) continue;
                Vector3 foot = new Vector3(fixture.Position.x * tile, layout.GroundHeight(room.Deck, fixture.Position), fixture.Position.y * tile);
                Quaternion turn = Quaternion.LookRotation(new Vector3(fixture.Facing.x, 0f, fixture.Facing.y));
                GameObject placed = Object.Instantiate(fixture.Prefab, parent.TransformPoint(foot), parent.rotation * turn, parent);
                _shells?.Add(room, placed);
                if (placed.GetComponentInChildren<CGD.Loot.LootContainer>(true) != null) SearchableFixtures.Add((room, placed));
            }

            // Inner walls stand centred on the edge between their two tiles.
            float thickness = _settings.WallThickness;
            // On a ledge, an inner wall stands from the lower floor to its height above the higher.
            foreach (PartitionEdge edge in room.Structure.Partitions)
            {
                float h = edge.Height > 0f ? Mathf.Min(edge.Height, height) : height;
                (float low, float high) = FloorsEither(layout, edge);
                float top = edge.Height > 0f ? Mathf.Min(high + h, height) : height;
                BoxMeshBuilder pieces = CoverHeights.IsLow(h) ? lowCover : boxes;
                if (edge.Look != null && edge.Gap == WallGap.None)
                {
                    _shells?.Add(room, PlaceLook(layout, edge, low, tile, parent));
                    continue;
                }
                if (edge.Gap == WallGap.None)
                {
                    AddWallPiece(pieces, layout, edge, low, top, tile, thickness);
                    continue;
                }
                // A window or crawlspace: the wall below the opening and the lintel above it.
                AddWallPiece(pieces, layout, edge, low, high + WallGaps.BottomOf(edge.Gap), tile, thickness);
                AddWallPiece(pieces, layout, edge, high + WallGaps.TopOf(edge.Gap), top, tile, thickness);
            }

            // A diagonal wall stands corner to corner across its tile, a little longer than the
            // diagonal so the pieces of a run, and a run and the wall it meets, close up.
            foreach (DiagonalWall wall in room.Structure.Diagonals)
            {
                float floor = layout.FloorHeight(wall.Tile);
                float h = wall.Height > 0f ? Mathf.Min(wall.Height, height - floor) : height - floor;
                Vector2 middle = (wall.From + wall.To) * 0.5f, along = wall.To - wall.From;
                Vector3 centre = new Vector3(middle.x * tile, floor + h * 0.5f, middle.y * tile);
                var size = new Vector3(thickness, h, along.magnitude * tile + thickness);
                (CoverHeights.IsLow(h) ? lowCover : boxes).AddBox(centre, size, Quaternion.LookRotation(new Vector3(along.x, 0f, along.y)));
            }

            // A doorway through an inner wall: the gap is left, with a lintel over it.
            foreach (PartitionEdge opening in room.Structure.Openings)
            {
                if (opening.Height <= 0f || opening.Height >= height) continue;
                if (opening.HasDoor) HangDoor(layout, room, opening, parent);

                float bottom = FloorsEither(layout, opening).high + opening.Height;
                if (bottom >= height) continue;
                float lintel = height - bottom;
                Vector3 centre = (layout.TileToLocal(opening.Tile) + layout.TileToLocal(opening.Other)) * 0.5f + Vector3.up * (bottom + lintel * 0.5f);
                Vector3 size = opening.Side.x != 0 ? new Vector3(thickness, lintel, tile + thickness) : new Vector3(tile + thickness, lintel, thickness);
                boxes.AddBox(centre, size);
            }
        }

        // A stretch of inner wall from `bottom` to `top` (metres), centred on its edge; nothing when it has no height.
        private static void AddWallPiece(BoxMeshBuilder pieces, LevelLayout layout, PartitionEdge edge, float bottom, float top, float tile, float thickness)
        {
            if (top - bottom <= 0.01f) return;
            Vector3 centre = (layout.TileToLocal(edge.Tile) + layout.TileToLocal(edge.Other)) * 0.5f + Vector3.up * ((bottom + top) * 0.5f);
            Vector3 size = edge.Side.x != 0 ? new Vector3(thickness, top - bottom, tile + thickness) : new Vector3(tile + thickness, top - bottom, thickness);
            pieces.AddBox(centre, size);
        }

        // A wall drawn as its own piece (PartitionEdge.Look: a fence), standing on the lower floor
        // in the middle of its edge, its length (x) along it, stretched from the kit's 3 m tile to this one.
        private static GameObject PlaceLook(LevelLayout layout, PartitionEdge edge, float floor, float tile, Transform parent)
        {
            const float KitTileMetres = 3f;
            Vector3 foot = (layout.TileToLocal(edge.Tile) + layout.TileToLocal(edge.Other)) * 0.5f + Vector3.up * floor;
            Quaternion across = Quaternion.LookRotation(new Vector3(edge.Side.x, 0f, edge.Side.y));
            GameObject placed = Object.Instantiate(edge.Look, parent.TransformPoint(foot), parent.rotation * across, parent);
            placed.transform.localScale = Vector3.Scale(placed.transform.localScale, new Vector3(tile / KitTileMetres, 1f, 1f));
            return placed;
        }

        // An interactable door in an inner doorway, on the floor, +Z along the wall's normal.
        private void HangDoor(LevelLayout layout, LevelRoom room, PartitionEdge opening, Transform parent)
        {
            GameObject prefab = _settings.InteriorDoorPrefabFor(room);
            if (prefab == null) return;

            Vector3 local = (layout.TileToLocal(opening.Tile) + layout.TileToLocal(opening.Other)) * 0.5f + Vector3.up * FloorsEither(layout, opening).low;
            var outward = new Vector3(opening.Side.x, 0f, opening.Side.y);
            _shells?.Add(room, Object.Instantiate(prefab, parent.TransformPoint(local), parent.rotation * Quaternion.LookRotation(outward), parent));
        }

        // The floors on the two sides of an inner wall, lower first.
        private static (float low, float high) FloorsEither(LevelLayout layout, PartitionEdge edge)
        {
            float a = layout.FloorHeight(edge.Tile), b = layout.FloorHeight(edge.Other);
            return (Mathf.Min(a, b), Mathf.Max(a, b));
        }

        // The lowest floor among the tiles touching a point (a tile's middle, or a corner where four meet).
        private static float LowestFloorAround(LevelLayout layout, Vector2 point)
        {
            float lowest = float.MaxValue;
            for (int dx = -1; dx <= 1; dx += 2)
                for (int dy = -1; dy <= 1; dy += 2)
                {
                    var tile = new Vector2Int(Mathf.FloorToInt(point.x + dx * 0.49f), Mathf.FloorToInt(point.y + dy * 0.49f));
                    if (layout.RoomAt(tile) != null) lowest = Mathf.Min(lowest, layout.FloorHeight(tile));
                }
            return lowest == float.MaxValue ? 0f : lowest;
        }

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
