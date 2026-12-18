# CGDP

Unity 6 (URP) first/third-person shooter sandbox: movement, weapons with procedural
generation, melee, grenades, abilities, status effects, hitboxes, enemy AI, audio and a
runtime-built HUD.

- [FEATURES.md](FEATURES.md) — what the game does
- [ARCHITECTURE.md](ARCHITECTURE.md) — how the systems fit together (event buses, start-up order, key flows)
- [SETUP.md](SETUP.md) — how every system is wired into a scene
- [TASKS.md](TASKS.md) — open work
- [ROOM_GENERATION.md](ROOM_GENERATION.md) — room generation rules, room cards and their roadmap
- [CLAUDE.md](CLAUDE.md) — coding guidelines

Open `Assets/Project/Scenes/ShootingRange.unity` to play, `MapGenerator.unity` for a freshly generated level, `RoomGallery.unity` to walk through one room of every place, `RoomGenerator.unity` to build one room from chosen or random settings, or `AISimulator.unity` to try enemies driven by behavior trees.

## Project layout

```
Assets/
  Project/                  everything owned by this project
    Art/                    Animations, Fonts, Materials (incl. VFX/, Physics/ — physic materials), Shaders, Textures
    Audio/                  Music, SFX
    Data/                   ScriptableObject assets, one folder per feature
      Abilities/  Artifacts/  Audio/  CameraCulling/  CameraEffects/  Combat/  Crafting/  DevTools/  Dialogue/  Difficulty/  Director/  Economy/  Enemies/  Expedition/  Factions/  Feedback/  Flow/
      Impacts/  Input/  Items/  Level/  Loot/  Map/  Meters/  Perks/  Player/  Quests/  Stats/  Stealth/  Targeting/  Timing/  UI/  Weapons/
      (generic starting points are named Default<Type>, e.g. DefaultEnemyData)
    Prefabs/                Characters (Gunsmith, Quartermaster — the starting room's vendor; + Enemies/ — tier-1 capsule enemies), Environment (Props/, Landmarks/, Level/ — doors (keycard, terminal, puzzle), secret wall, keycard, terminal, hub workbench, the starting room's weapon and gear lockers and supply table, encounter pieces (shutter, reward cache, loot pickups, puzzle switch, rift core, gamble station, escape pod); WallKit/ — placeholder wall art), Pickups, Systems (GameFlow, GameManager, EventSystem, Global Volume), UI, VFX, Weapons (+ Held/ — first-person models of the weapon in hand)
    Scenes/                 ShootingRange.unity, MapGenerator.unity (generated level), RoomGallery.unity (every room place and prop), RoomGenerator.unity (one room from chosen or random settings), AISimulator.unity (behavior tree arena)
    Scripts/                runtime code, one folder per feature (CGD.Runtime assembly)
      Abilities/            Core/ (Ability base and AbilityUsers (who can cast it), AbilityContext, AbilityState (charges, cooldown, Surge), resource costs, AbilityCaster (every player cast and the one cooldown per ability), AbilitySlots (what is slotted), PlayerAbilities — the slots' input,
                            TimelineAbilityRunner, AbilityActionContext, caster interfaces — incl. ITeleporter), Gear/ (PlayerGearAbilities and GearAbilities: the abilities worn and held gear grants, slotted and withdrawn with it), Types/ (one class per kind of ability, mostly stateful abilities now; the rest are TimelineAbility over timelines in Data/Abilities/Timelines),
                            Events/ (action-timeline events that act on the caster or its targets: Dash, Blink, Apply Effects, Reflect, Invulnerable — combine with Combat/Actions hit events to build any ability)
      Algorithms/           general-purpose algorithms, each file explaining what it is, how it works and what it's for (see its README.md): Noise/ (CoordinateHash, Value, Perlin, Simplex, Worley, Fractal, DomainWarp), Sampling/ (PoissonDiskSampler), Collections/ (MinHeap, ShuffleBag, DisjointSet), Graphs/ (MinimumSpanningTree), Grids/ (GridNeighbours (the four and eight tile neighbours, in the order seeded generation walks them; the level uses it too), GridDistanceMap, GridPathfinder (A*), GridLine (Bresenham), CellularAutomaton, DrunkardsWalk, GridSlopeLimit), Spatial/ (SpatialHashGrid), Curves/ (Easing, BezierCurve, CatmullRomSpline), Motion/ (SpringDamper), Growth/ (LSystem, Turtle2D);
      Artifacts/            offhand artifacts: ArtifactDefinition/Instance (rolled stats, passives, perks), OffhandBehavior (+ OffhandUse state) with
                            Cast, Ward and Channel behaviors; add a new artifact kind by subclassing OffhandBehavior and OffhandUse
      Animation/            Animator parameter bridge (AnimatorBridge, AnimatorParams), PlayerAnimator, EnemyAnimator, ViewmodelAnimator (per-weapon override controllers), Ragdoll;
                            animation cues: AnimationCue, AnimationEventRelay, AnimationCueSoundSet, AnimationCueAudio
      BehaviorTrees/        generic behavior trees: Settings/ (BehaviorSetting, SettingValue, BehaviorTuning, BehaviorSettings — named node values each use and enemy type can change), Core/ (BtNode, BtParentNode, BtComposite, BtDecorator, BtAction, BtCondition, BtRoot,
                            AbortMode, Subtree, BehaviorTreeAsset, BehaviorTree (per-agent copy), BtContext, Blackboard),
                            Composites/, Decorators/, Actions/, Blackboard/ (flag, number and key nodes), Debugging/ (BtTrace)
      Audio/                audio pool, sound banks, surface lookup; mixer: AudioMixerController, AudioMixerSettings, MixState (+ request), GameplayMixStates
      CameraCulling/        the camera's own view limits (CameraCuller, CameraCullingSettings, LayerCullDistance)
      CameraEffects/        shake, kicks, FOV punches, lag, view blends (CameraEffectsController), CameraImpulses
      Combat/               Scenery (what counts as fixed scenery for cover and corners), Damage/ (incl. AreaHits — who a blast or burst reaches, once each; spares only what scenery wholly hides), Health/ (HealthManager, SimpleHealth — no-shield health for props, deployables and objectives — Hitbox, Destructible), StatusEffects/ (incl. StatusElement — the kind each effect asset is), Tags/ (GameplayTag assets, the GameplayTags component, StatusAffinity and StatusResponse — how a tag changes the way each kind of status lands), Actions/ (action timelines; ShapeHits — the cast, fan, sphere and box hit shapes melee and timelines strike with, optionally stopped by scenery through CoverCheck; ActionCondition — gate an event on what was struck), Hazards/ (HazardZone, DamageZone + ZoneSettings: the one lingering damage zone; RoomHazard — HazardPatch, HazardTotem and Enemies/Traps/HazardTrap — hazards a faction's rooms start with), Reflect/ (Reflector, ReflectProfile), Projectiles/ (Projectile — the round in flight, fired with Projectile.Spawn; ProjectileProfile and its groups — flight, spin, orbit, homing, contact, fuse, blast, cluster; ProjectileMotion — how it moves and turns; ProjectileTargeting), Payloads/ (Explosion + ExplosionRequest — the one explosion grenades, payloads, traps and kamikazes set off; Payload — blast, lingering ground and cluster, set off with a PayloadHit; DeathPayload — goes off when its HealthManager dies; ExplosionFlash), Stunnable, Noise
      Core/                 shared utilities (cooldowns, ranges, WeightedChoice — the unseeded one-pass weighted pick, RendererTint — colouring a renderer without a material copy, EffectParts — trails and mesh pieces effects build in code, Pooling/ — PrefabPool, IPoolable,
                            Random/ — Seed, RandomStream, SeedVariants; StateMachine/ — StateMachine<T>, IState)
      Crafting/             RecipeDefinition, Crafter (rules), CraftingStation
      DevTools/             dev console: DevConsole (commands), DevCommands (the component that wires the cheats), DevCatalog;
                            Commands/ (one class for each kind of cheat: items, player, world, quests, save, list, projectile; DevArgs — what they share);
                            Spectator/ (AI Simulator spectator mode: SpectatorCamera; Input/, Camera/, Hud/,
                            Inspector/ — AgentInspector pages, Overlays/ — senses, cover, paths & plans,
                            Stats/ — MatchStats, Scenarios/ — AIScenario presets, ScenarioRunner, ScenarioMenu; SpectatorMatch)
      Difficulty/           DifficultyLevel, DifficultyTuning, DifficultyTable (asset), GameDifficulty (the level in force; GameFlow registers the table)
      Dialogue/             DialogueDefinition (nodes, choices), Conversation (runtime), Npc, Actions/, Conditions/
      Director/             session pacing (after Left 4 Dead's AI Director): GameDirector (stress → IntensityMeter → PacingCycle:
                            build-up, peak, fade, relax; SessionPerformance → Pressure), SpawnSpotFinder;
                            Reinforcements/ (groups out of sight while pressure may build), Supplies/ (SupplyPlanner, SupplySpawner:
                            healing or ammo during a calm), Music/ (DirectorMusic: layered stems and stingers), Probes/ (PatrolProbes:
                            calm enemies sent to check near the player), Narration/ (DirectorNarration: phase beats, enemy shouts),
                            NearbyEnemies (shared non-allocating query); EnemyPacingTuning + PhaseConduct (how boldly enemies fight per phase)
      Economy/              CurrencyDefinition, Wallet, PriceTable, Vendor, GambleMachine (+ GambleOdds); Shops/ — Shop (buy/sell/trade-in),
                            ShopCatalog, stock sources (ItemStock, RolledWeaponStock), listings
      Editor/               editor-only inspectors and tooling (CGD.Editor assembly), incl. Map/ (Map Graph window, style report), Weapons/ (Firearm Lab: model editing and roll preview),
                            Combat/ (ActionTimeline inspector: add, reorder and remove events from a menu),
                            Rooms/ (Room Lab window: one room built on its own — RoomSampleBuilder, RoomSampleChecks, plan layers, seed variations;
                              Authoring/ — RoomFunction and RoomLayout inspectors: New layout, Duplicate, RoomLayoutCheck over seeds;
                              Placeholders/ — PlaceholderPalette, Placeholder Prop Builder window),
                            Enemies/ (New Enemy Type wizard, Enemy Roster window, EnemyData inspector + EnemyDataReview checks, KitNeed (kit pieces a tree casts from) + EnemyKitSection, sight gizmo),
                            BehaviorTrees/ (Behavior Tree Editor: window, side panel; Behaviors/ — reusable behaviors: Behavior Composer window,
                            BehaviorLibrary (+ BehaviorLibraryPanel), BehaviorPicker (searchable add list), BehaviorTrigger (when a behavior acts, live ✓/✗), BehaviorSituation (what-if), BehaviorSettingsDrawer (per-use / per-enemy values), BehaviorRowProblems, BehaviorEditing / BehaviorActions (save branch as behavior, new empty behavior, switch on/off, reorder); Canvas/ — GraphView, node, group and note views,
                            layout, search; Blackboard/ — key catalog and picker; Validation/ — tree checks; Debugging/ — trace,
                            live view, breakpoints)
      Enemies/              the agent itself at the root: EnemyAI (body + tree; owns every plain class below), EnemyData, EnemyHealth,
                            EnemyEyes (the one eye height every enemy system uses), EngageStep, SocialStyle, EnemyCombatType;
                            BehaviorTree/ (enemy tree nodes: Senses/, Movement/, Combat/, Tactics/, Squad/, Pacing/, Voice/;
                            EnemyAction/EnemyCondition base nodes, EnemyBlackboard keys, TreeTickRate),
                            Routines/ (multi-frame routines nodes call: EnemySearch, ReturnStep, RetreatStep, RaiseAlarmStep),
                            Combat/ (EnemyMelee, EnemyRangedCombat), Navigation/ (EnemyRouting: hazard-aware paths; EnemyMotion: speed, facing, knockback; EnemyPost: guarding, return point; EnemyVault: hopping low cover),
                            Abilities/ (EnemyAbilities: casting Ability assets; GrenadeThrower, ThrowArc; ambush, minions, phase shift, survey beacon),
                            Perception/ (EnemyPerception: awareness, targets, memory; EnemySenses: sight and hearing checks; AwarenessMeter, PerceptionProfile;
                            CalloutSender: what it tells its kin; HostileFocus: who is busy fighting someone else; HostileDirectives: whom it was pointed at — summoner orders, roar reveals, vendettas),
                            Belief/ (EnemyBelief, BeliefModel: where an unseen target likely went),
                            Search/ (OccupancySearch, OccupancyMap, OccupancyGrid: where a lost target could have got to, shared by a squad),
                            Ground/ (EnemyGround, PlaceMemory: hidden spots, vantages and corridors it has learned by walking and looking),
                            Interest/ (PointOfInterest: grass, a recharging station; InterestKind: who it draws and what it does for them; EnemyInterest),
                            Exploration/ (EnemyExploration: where it goes next when its patrol leaves the choice to it; PatrolCoverage: where it has walked; PatrolScoring),
                            Doctrine/ (FactionDoctrine: how a faction carries itself — morale, escalation, idle routine and tells; EnemyIdleLife, EnemyTells),
                            Tactics/ (CoverMap: cover spots from the NavMesh; CoverKnowledge, EnemyTactics: cover, flanking, hiding spots, melee turns;
                            AttackTokens, EnemyMorale, AlarmPanel + AlarmKnowledge (the panels it knows); TacticsLog: its latest cover / flank / vanish searches),
                            Debugging/ (EnemyInsight: the read-only view debug tools get; EnemyStatusReport, AwarenessColors),
                            Squads/ (EnemySquad: radio relay, leader; SquadRole),
                            Encounters/ (Encounter, EncounterBoard: kin fighting one target as a group; RoleSlot, RoleAssignment, Succession, EnemyTemperament),
                            Overseer/ (FactionOverseer, Overseers, MenaceGauge: each faction's own director),
                            Pacing/ (EnemyPacing: the director's word to enemies; EnemyPacingState, BoldMovePermits),
                            Voice/ (EnemyVoice: barks from EnemyBarkSet per type; BarkRules spacing, EnemyBarks bus; EnemyAudio: hurt and death sounds),
                            Visuals/ (EnemyStateVisuals, EnemyPlaceholderAnimation, attack / ability / buff / cloak looks),
                            Affixes/ (EnemyAffix, EnemyAffixPool, EnemyAffixes: rolled modifiers), Spawning/ (EnemyRespawner, TerritorySpawn, EnemyRestart),
                            Bosses/ (BossDefinition, BossPhase; BossPhases: which phase a fight is in)
      Expedition/           the extraction loop: ExpeditionLedger (ship hold, packed kit, extract/die rules),
                            ExpeditionSession (keeps it across loads), ExpeditionRunner (a run in a level), RunStarterKit (+ StarterKitRoll: one run's kit by where it waits),
                            StarterCache + StarterSupplyTable (the starting room's lockers and supply table),
                            ShipPersistence + ShipSave (the hold, kit and upgrades on disk);
                            Upgrades/ (ShipUpgrade + levels, ShipUpgradeCatalog; ShipUpgrades: owned levels and buying rules)
      Factions/             FactionDefinition (name, colour, enemy roster) — used by the map graph and generated levels
      Feedback/             FeedbackBus, FeedbackPreset, FeedbackPlayer (feed, flash, rumble, shake), combat/quest feedback
      FiringRange/          the ShootingRange firing range: RangeControl (faction, tier, movement, distance, infinite ammo), RangeDummy (stats, colour), RangeSwitch (the buttons), TargetMover
      Flow/                 GameFlow, GameState/GameStateMachine, settings and UI commands
      Impacts/              ImpactEvents (hit broadcast), ImpactDatabase (effects per surface), ImpactSpawner, DecalPool
      Input/                PlayerInputHandler and binding settings; BindingTable + BindingRebinder (shared by the player's and the spectator's binding tables: lookups, prompts, saving, rebinding)
      Interaction/          IInteractable, doors, switches, EventInteractable, highlights, Pickups/,
                            Locks/ — ConditionLock (multi-condition door locks), LockProgress (rule), LockTerminal
      Items/                item definitions, inventory, equipment, quality rolls, stats;
                            Catalog/ — ItemCatalog (stable item ids); Saving/ — InventoryRecord, GearRecord, StackRecord
      Level/                map graph → level: LevelBuilder (scene entry point), Sources/ (where its graph comes from: LevelSource — a saved graph, a generated map, the gallery, the room generator), LevelSeeds (the seed branches every part and the editor previews draw from), LevelBuildSettings, LevelExit,
                            RoomLabel (room names), RoomArrivalAnnouncer;
                            Layout/ — the level as tiles: LevelLayoutBuilder, RoomPlacer (cells, multi-cell rooms), CorridorRouter,
                            DirectRoomAligner, RoomCompactor (pulls rooms a hallway joins together), LevelLayout/LevelRoom/LevelDoorway, RoomWindowPlanner (windows between rooms one tile apart), LevelWallPlan, LevelBlueprint (floor-plan drawing);
                            Geometry/ — tiles → meshes: LevelGeometryBuilder (DeckSolids: a deck's box-built parts), LevelWallBuilder, DoorwaySignBuilder,
                            RuntimeNavMesh, GeneratedAssets, Meshing/ (BoxMeshBuilder — boxes as faces, meshes in chunks; TileSlabs — tiles merged into boxes; HiddenFaceCuller — faces pressed together left out; MeshColliderBaker — colliders cooked in parallel; ChunkGrid, ChunkKey, ChunkMesh — how pieces are split into meshes, by chunk and, when rooms are culled, by room; MeshesByMaterial, IChunkedMesh — chunked surfaces such as ground and overgrowth, one per material); Population/ — RoomPopulator, RoomContentRule, RoomRoster, EnemyTierOdds, Posts/ (RoomPostMap, RoomEnemyPlanner: where enemies start, who guards and who patrols);
                            Shapes/ — RoomShape assets, RoomShapeRasterizer, RoomFootprint (tiles + door sockets)
                            RoomOutline (curved walls); Functions/ — RoomFunction, RoomLayout (one arrangement of a place: shapes, size, structure, set pieces), RoomPropSet (a shared kit);
                            Structure/ — RoomStructurePlanner, RoomStructure (tile tags, pillars, partitions, zones; its floor levels, stairs and decks in Elevation/RoomLevels), CoverHeights (low / high cover bands), WallGapPlanner (windows and crawlspaces through inner walls; WallGaps — their heights), Rules/ (pillars, partitions, rows, remnants, office maze, building, town, elevation, terraces, overpass), Elevation/ (RoomElevation — levels and headroom; ElevatedArea, StairFlight, Overpass; BlockElevationBuilder and RoundElevationBuilder — platforms, sunken floors, mounds and craters in tiers; TerraceLayout);
                            Buildings/ — BuildingPlan (data), BuildingLayoutPlanner and BuildingBlueprintWriter (a hall with rooms carved into a room; a town of buildings among streets);
                            Landmarks/ — hand-built rooms; Props/ — RoomFurnisher (what a room is furnished with, shared by the level and the editor),
                            RoomPropPlanner (footprints, clearance, spread, cover, lattices, symmetry, clusters, prop groups, near/keyed placements, features that grow with the room; reports each placement's outcome), RoomDressing (cover and clutter per room type);
                            Design/ — FactionDesign (each faction's floor plans, structure, props and crowding), FactionStyle + TerritoryDepth (the design at a room's strength), ShipSideDesign, BreachSplit,
                            Traits/ (RoomTraitMeasure, RoomTraitFit: what fight rooms offer and how generation steers toward it);
                            Flow/ — RoomFlowPlanner (the way in, threshold and goal of each room), RoomFlank (a second way round), RoomStealthRoute (the sneak route from hiding spot to hiding spot), RoomFlowReading (how a room plays from its way in);
                            Sight/ — SightBlocking (what stops a person seeing across a room: one rule for every reading of sight), SightlineMap (open runs along rows and columns), RoomVisibility (who sees whom in every direction, kept current as props move), RoomSightReading (exposure, enclosed floor and longest sightline of a room), IsovistUse (which readers see in every direction), ArrivalSight (what is seen on entering);
                            Scatter/ — scattered elements (grass, reeds, leaves, pebbles): ScatterElement (one element and its cluster), ScatterClusterBuilder + ScatterMeshData (the cluster meshes), ScatterMeshes (cache, rebuilt when an element changes), ScatterMix (a weighted mix), ScatterPatch + ScatterPatchLayout (grown over a box: concealment grass, the AI Simulator's bushes), ScatterBender (pushes them aside: the player, enemies); shader Art/Shaders/Scatter;
                            Overgrowth/ — OvergrowthProfile (how a faction's rooms grow over), OvergrowthSource (which rooms, where), OvergrowthPlanner (the height field: OvergrowthGround, OvergrowthNoise, and Algorithms/GridSlopeLimit), OvergrowthField; built by Geometry/OvergrowthMeshBuilder;
                            Ambience/ — what hangs in a faction's air: AmbientEffectsProfile + AmbientEffectLayer (particle layers split 60-30-10), AmbientEmitterMesh (each room's floor as the emission shape), AmbientParticles (a layer's particle system), AmbientEffectsBuilder (per room, culled with its furniture; shader Art/Shaders/AmbientMote);
                            Worlds/ — a reality's worlds (faction room rework): WorldForm, AtmosphereProfile/State/Director; Vistas/ (VistaProfile, VistaLayer — what the sky domes show beyond the room; VistaRidge — generated ridgelines; VistaMaterials — the dome materials drawing them, shader Art/Shaders/SkyVista); Terrain/ (BIO's highlands: HighlandSkeleton, HighlandHeights, HighlandRelief, GroundRelief, GroundSurface, GroundBlend), Caves/ (CaveChamber), Features/ (what stands on a world's sites: WorldSite and its SiteSlot (plot, gap, lane, alley, chamber, hull…), WorldFeature and its features — building, plan building, hamlet, ruins, cluster (ClusterFeature: a centre prop and pieces in a ring or in rows — a camp, a graveyard), route (RouteFeature: RoutePiece, RouteStance: what lines a way, over it, on its walls or beside it) — FeatureSet (a world's features per slot: SlotFeatures, FeatureChoice), OpenGround (the open ground a world leaves, as sites), SiteSize), GroundCover/ (grass over rolling ground: GroundCoverProfile, GroundCoverPlanner, GroundCoverRenderer), Ship/ (ShipMoment, HullSites: the one place in each outdoor room where the ship shows through, against its outer wall), Wind/ (WindProfile, WindStrength, WindState, WindDriver: the wind that sways scattered elements); built by Geometry/GroundMeshBuilder, Geometry/SkyDomeBuilder (SkyRimPattern);
                            Navigation/ — VaultLinkPlanner, VaultLinkBuilder, VaultLinks (NavMesh links over low cover);
                            Culling/ — RoomPortals (+ PortalView, ScreenRect, IPortalSight: what each doorway opens up of the view), ViewChangeGate (whether the view changed enough to re-check), RoomShells (each room's floors, walls, ceiling, dome and landmark, and where the level is closed overhead), RoomCuller (drawing only the rooms the camera can see into);
                            Gallery/ — RoomGallerySettings and RoomGalleryGraph (the RoomGallery scene's walk-through of every place),
                            RoomGenerator/ — RoomChoice (one made-up room's settings, each pinned or Any), RoomRecipe and RoomRecipeGraph (what it rolls to, as a map graph with its neighbours), RoomGenerator and RoomGeneratorView (the RoomGenerator scene); the scene and the Room Lab share all of these, and draw RoomChoice with Editor/Rooms/RoomChoiceFields
                            Objectives/ — map objectives: templates, MapObjectivePlanner, MapObjectiveRunner;
                            Encounters/ — encounter rooms: Core/ (RoomEncounter, RoomEncounterBuilder, EncounterContext/Settings,
                            RoomShutter/RoomSeal, EncounterSpawner, rules: RoomArea, EnemyGroup, WaveSchedule); one folder per kind:
                            Waves/ (Lockdown, Holdout, Ambush, Rift), Survival/ (Siege, Gauntlet), Spawner/, Shrine/, Stealth/,
                            Puzzle/ (+ PuzzleSwitch, LightsOutPuzzle), Hazard/, Boss/
      Loot/                 LootTable, LootDropper, LootContainer
      Map/                  map graph data (Graph/: MapGraph, MapNode, analysis) and Generation/ (MapGenerator and its settings at the root; Layout/ — layout settings, grid, path, branches, loops, organic growth and the builders; Content/ — content settings, node type rules, guarantees, pacing, sections, type/intensity/tier passes; Categories/ — ship-space categories and their painter; Gates/ — locks and secrets; Factions/ — faction mixes and painter; RunModifiers/ — run modifiers and tuning; Analysis/ — validator, style report, style learner)
      Meters/               generic resources (stamina, mana, oxygen…): Meter, MeterSet, MeterCost, MeterZone
      Perks/                gear perks (passive, triggered and AbilityPerk — gear that grants an ability), perk pools, PerkDispatcher
      Player/               movement, camera, SelfIgnoringRaycast (view rays that skip the player's own colliders); CornerPeek/ (the automatic lean around a corner while aiming: CornerPeek decides the lean, CornerProbe finds corners), lock-on, health, lifecycle, player audio, PlayerActionChannel + PlayerActionRules (how the player's actions interrupt and weave into each other); Dodge/ (DodgeDefinition stages, DodgeMotion)
      Quests/               quest/objective definitions, QuestLog, QuestTracker, QuestEvents, signals
      Saving/               SaveFile (one JSON save on disk, safe writes)
      Settings/             GameSettings (audio, video, accessibility preferences) and SettingsData
      Stats/                generic stat modifiers (ModifierSet, Stat, TimedModifiers), CharacterStats, presets
      Stealth/              Stealthable (hide state), StealthStatus (rules), ConcealmentZone (bushes, smoke), StealthSettings
      Telemetry/            RunStats (what one run did), LifetimeStats + TelemetryStore (totals on disk), RunStatsRecorder (feeds them from combat and quest events)
      Targeting/            TargetQuery, TargetFilter and TargetSelector assets (Selectors/)
      Timing/               GameClock (fixed ticks, pause, time scale, scheduling) and GameTime
      UI/                   Common/ (UIFactory — incl. MakeLabel, MakeScrollList, Pin, PlaceRow; CanvasGroupExtensions.SetVisible), HUD/ (HUDManager, HUDElement; Combat/ — crosshair, hit and damage feedback, status, stealth;
                            Loadout/ — weapons, abilities, items, inventory; Player/ — meters, stats, dodge, speed, interact prompt;
                            Map/ — minimap, world map; Objectives/ — objectives, quests, notifications; Panels/ — modal panels), Menus/, World/ (popups, enemy bars)
      Weapons/              WeaponItem (what a loadout slot holds), WeaponCategory (firearm or melee, rolls WeaponItems), HeldWeaponModel (the first-person model of the weapon in hand), IOffhand (what an offhand item implements), Ranged/, FireBehaviors/, Generation/, Melee/ (controller, guard, melee categories and generator), Shields/, Throwables/
      WorldMap/             WorldMapArea (bounds, background, fog of war), MapMarker, MapRevealer, projection
    Settings/               URP assets, volume profiles, project-wide input actions
    Tests/EditMode/         NUnit tests for the Unity-independent logic (CGD.Tests.EditMode assembly), one folder per feature as in Scripts/; ProjectHealth/ checks the assets themselves (no missing scripts, no component twice on one object, no empty folders)
  ThirdParty/               imported asset packs
  TextMesh Pro/             TMP essentials
```

## Conventions

- **Namespaces** follow the top-level script folder: `CGD.Combat`, `CGD.Weapons`, `CGD.UI`, …
  All runtime scripts compile into `CGD.Runtime` (`Scripts/CGD.Runtime.asmdef`).
  Editor-only scripts live in `Scripts/Editor/` and compile into `CGD.Editor`
  (`Scripts/Editor/CGD.Editor.asmdef`), which references `CGD.Runtime` and is excluded
  from builds. Nothing in `CGD.Runtime` may reference it.
- **Tests** live in `Assets/Project/Tests/EditMode/` (`CGD.Tests.EditMode`, editor-only, references
  `CGD.Runtime`). Run them from **Window > General > Test Runner > EditMode**. Cover plain C#
  logic (rules, state machines, random streams). `MapGenerationTests` also runs every
  shipped map generation setting over 40 seeds: exit reachable, same seed = same map, time
  per map (printed in the test output), validator issues as warnings. CI runs the suite on
  every push, see `.github/workflows/tests.yml`.
- **Data assets** are named `<Name><Type>` (`PistolCategory`, `HitscanFireBehavior`,
  `HuskEnemyData`) and created from `Create > CGD > <Feature> > …`.
- **Moving files:** do it inside Unity, or move each file together with its `.meta` while
  the editor is closed — otherwise scene and prefab references break.
- **Settings assets in Play mode:** assets the game itself edits while playing (`InputBindingSettings`,
  `SpectatorInputSettings`: loaded and rebound bindings, sensitivity) implement `IRestoredAfterPlayMode`;
  the editor puts them back as authored when Play ends, so nobody's personal setup is saved into
  the project. Give any new asset of that kind the interface.
- **Line endings and merging:** `.gitattributes` stores every text file with LF and marks binaries.
  For conflict-free scene and prefab merges, enable Unity's Smart Merge once per machine:
  `git config merge.unityyamlmerge.name "Unity SmartMerge"` and
  `git config merge.unityyamlmerge.driver "'<Unity>/Editor/Data/Tools/UnityYAMLMerge.exe' merge -p %O %B %A %A"`
  (replace `<Unity>` with the editor's install folder). Without it, git merges them as text.
- **Folders:** an empty folder is either removed or holds a `.gitkeep` because it is a planned slot
  (the `Art/` and `Audio/` layout); `ProjectHealthTests` fails on any other empty folder.
- **One per character:** components that others find with `GetComponent` (health, status
  effects, stun, stats, stealth, enemy AI, reflector, player movement) are
  `[DisallowMultipleComponent]`. A second copy would silently split their state (one HUD
  watching a controller that never gets the effects), so give new components of that kind
  the attribute too.
