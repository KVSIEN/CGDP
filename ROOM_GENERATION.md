# Room Generation Rules

How the colony ship's rooms are generated, and the plan for getting every room there. The
ship is a luxury liner big enough to hold a whole colony, with three realities (BIO, VOID,
TECH) blended into it. Each section below is a rule the generator follows, or a rule it will
follow once its roadmap phase is done. The [Roadmap](#roadmap) at the end shows the status of
each phase.

The main principle is: **build the ship first, then let the realities change it.** Every room
has an ordinary cruise-ship version. The reality that holds it changes that version in a
fixed, recognisable way.

---

## 1. Layers

Each layer decides one thing and nothing else. A rule that seems to belong to two layers is
two rules.

| Layer | Decides | Data |
|---|---|---|
| **Function**: what the room is on the ship | Size, floor plan, layout pattern, anchor and furniture | `RoomFunction` (`Data/Level/Functions/`) |
| **Layout**: which arrangement of the place | Its floor plans, size, structure and set pieces (section 12) | `RoomLayout` (`Data/Level/Functions/Layouts/`) |
| **Ship side**: who the room is for | How large, full and decorated it is. Back-of-house doors | `ShipSideDesign` (`Data/Level/Sides/`); section and function sides |
| **Reality**: who holds it now | Shape bias, size scale, extra structure, dressing swaps, how full it gets, priorities | `FactionDesign` (`Data/Level/Designs/`) |
| **Form**: which of the reality's worlds the room is built as | Its air and light, whether it is roofed, props of its own (section 23) | `WorldForm` (`Data/Level/Worlds/`), listed by `FactionDesign` › *Forms* |
| **Content**: what you do there | Cover, concealment, enemies, loot, objectives | `RoomContentRule` plus the dressings (`Data/Level/Dressing/`) |
| **Checks**: did it work | Doorways fit, all floor reachable, nothing came up short, priorities met | Room Lab (`Window/CGD/Room Lab`) |

A casino is always a casino; BIO never decides that. BIO only decides that its slot rows are
overgrown.

## 2. Layout patterns

The 48 functions share six layout patterns. A function picks one pattern and adds its own
anchor and furniture. Each pattern is made from structure rules (`Data/Level/Structure/`).

| Pattern | Structure | How it plays |
|---|---|---|
| **Hall**: large, with a pillar grid | `WidePillarGrid`, `DensePillarGrid`, `BrokenColumnGrid` | Long lanes with pillar cover. Flanking around columns |
| **Aisles**: parallel rows | `ShelfRows` (tall), `LowRows` (seats, pews, benches) | Lanes along the rows; crossing between rows is risky |
| **Cells**: small rooms off one spine | `OfficeMaze`, `DividerWall` | Close range, corners, doorways |
| **Ring**: a feature in the middle | `ColumnRing` | Fights circle the centre; the anchor blocks sight across the room |
| **Strip**: long and thin | Long floor plans, `CornerPillars` | Transit space and ambush points; cover at the ends |
| **Service**: machines along the walls | `CornerPillars`, `ServiceCounter`, wall props | Narrow gaps, hazards, a cramped centre |

Structure is applied in two steps (`RoomStructurePlanner`):
- **The room's own structure.** The function's structure if it has any, otherwise the
  reality's fallback (`FactionDesign` › *Structure*). A restaurant keeps its kitchen wall in
  every reality.
- **The reality's additions**, applied to every room the reality holds (`FactionDesign` ›
  *Additions*). This is what still marks a room as BIO or VOID once the function brings its own
  layout:
  - BIO adds wall remnants: a ruin grown over.
  - VOID adds full-height folds that pinch the floor into corridors.
  - TECH adds nothing, which keeps its lanes open.
- Every rule keeps the walkways open and the floor connected, so the additions can't block a room.

### Structure for each function (Phase 2)

| Pattern | Structure | Functions |
|---|---|---|
| Hall | `WidePillarGrid` | Exhibit Hall, Food Court, Lobby, Docking Bay |
| Hall | `DensePillarGrid` | Cargo Bay |
| Hall | `CornerPillars` | Commons, Hangar |
| Hall | none (fallback) | Park, Farm: their trees and crop beds are furniture |
| Aisles | `ShelfRows` | Storage, Data Center, Armory, Hydroponics Bay; Library's Stacks layout (its Reading Hall has `WidePillarGrid`, its Rotunda `ColumnRing`) |
| Aisles | `LowRows` | Theatre, Chapel, School, Control Room, Ward, Barracks, Gym, Processing Plant |
| Aisles / Ring / Cells | by layout (section 12) | Casino: Slot Hall `LowRows`, Table Pits `ColumnRing` + `CornerPillars`, High-Roller Salon `CornerPillars` |
| Aisles / Hall / Ring | by layout (section 12) | Store: General Store `ShelfRows` and a walled Stock Room (`StoreStockroom`), Boutique and Duty-Free Hall `CornerPillars` |
| Cells | `OfficeMaze` | Offices, Cabin Row |
| Cells | `DividerWall` | Quarters, Restaurant, Wellness Center, Medical Bay, Laboratory |
| Cells | `CheckpointBarrier` | Security Office |
| Ring | `ColumnRing` | Bridge, Shrine; Pool when it has no layout (its layouts use `CornerPillars`: the water is the centre) |
| Ring | `ColumnRing`, `CornerPillars` | Grand Atrium (unchanged) |
| Ring | `ServiceCounter` | Bar: the counter *is* the ring's centre |
| Ring | landmark | Reactor Core (hand-built) |
| Strip | `CornerPillars` | Promenade, Observation Deck, Escape Pod Bay |
| Strip | none (fallback) | Junction |
| Service | `ServiceCounter`, `CornerPillars` | Kitchen, Pharmacy |
| Service | `CornerPillars` | Engine Room, Life Support, Workshop, Water Treatment, Morgue, Power Distribution, Fuel Depot, Maintenance Hub, Laundry |
| Hall | `WidePillarGrid` | Waste Reclamation, Coolant Plant (and each layout its own: section 12) |
| Ring | `ColumnRing` | Comms Array |

Rooms left at *none* get the holding reality's fallback, or stay bare when no reality holds them.

## 3. Ship side

This dial is what makes the ship read as a cruise liner rather than a generic base.

| Side | Rooms | Size | Order | Clutter | Doors |
|---|---|---|---|---|---|
| **Guest, first class** | Atrium, casino, theatre, restaurants, pool, park | Largest | Symmetric, anchored on the centre | Low, heavy on decor | Grand, centred |
| **Guest, steerage** | Cabin rows, food court, commons, gym | Medium | Rows | Medium | Plain |
| **Crew and service** | Kitchens, engine room, storage, life support, barracks | Small | Functional | High | An extra service door on a back wall |

The same function can sit on two sides: a first-class restaurant and a crew mess share one
`RoomFunction` and differ only by side.

### How a room gets its side

- **The map section decides, where it can.** Each `MapSectionDefinition` has a side:
  Commerce is guest first class, Habitation is guest steerage, Engineering is crew.
- **Each function lists the sides it can sit on** (`RoomFunction` › *Sides*), its usual side
  first. A room takes its section's side when the function lists it, and otherwise the
  function's usual side. So a restaurant in Engineering becomes a crew mess, while an engine
  room in Commerce stays crew.
- A room with no section takes its function's usual side. Junction has no side.

### What a side changes

Each side has a `ShipSideDesign` (`Data/Level/Sides/`), applied on top of the holding
reality's design:

| | Guest, first class | Guest, steerage | Crew and service |
|---|---|---|---|
| Room size (single-cell rooms) | ×1.1 | ×1 | ×0.85 |
| Fill share | ×0.8 | ×1 | ×1.25 |
| Prop counts | ×0.85 | ×1 | ×1.2 |
| Dressing | Planters in the corners, rugs (decor) | None | A **service door** on a back wall, crates in the corners |

The service door is a placeholder prop, a closed staff door set against a wall. It is not a
passage: real doorways only come from the map graph's connections. It is there to say
"back of house".

Symmetric, centred layouts for first class are left for later; nothing in the order of
placement supports them yet.

The side dressing goes down after the function's furniture and before the room type's
cover, so a crew room's service door is never crowded out.

## 4. Placement order

Every room runs through the same steps. Each step keeps clear what later steps need, and
whatever is placed has to keep every free tile reachable from every doorway
(`RoomStructure.TryClaim`).

1. **Outline**: floor plan, size and bevels. The reality scales size and biases the shape.
2. **Doorways and walkways**: tagged first and kept clear (`Walkway`, `NearDoor`, `Centre`).
3. **Structure**: the pattern's inner walls and pillars, or the reality's when the function has none.
   Then the room's **flow** from the doorway it is entered by: the threshold and the goal (section 15).
4. **Offerings**: what the player comes for (a cache or resource node), placed in a nook in the goal.
5. **Anchor**: the one or two `Required` pieces that say what the room is (counter, reactor, operating table).
6. **Furniture**: the function's own props, placed by tile tag, zone, lattice and facing.
   Then the side's dressing, and a fight room's **foothold** in its threshold (section 15).
7. **Cover**: the room type's dressing, in the reality's own pieces (`DressingSwap`).
   Hard cover blocks movement and sight; low cover blocks movement only. Cover set
   *along* a lane makes a firing line, cover set *across* it breaks the lane up.
8. **Concealment**: soft cover. It takes no floor and hides whoever stands in it. It goes
   off the walkway but within two steps of a route, so people actually pass it (*Near
   Route*), or, for VOID's shadow pockets, into dead ends at least three steps from any
   route (*Off Route*). BIO is the exception: its reality is overgrown, so its patches
   (3–5 per 64 tiles, scaled with the room) are spread evenly over the whole floor. See
   *Routes* below.
9. **Reality props and decor**: the holding faction's dressing, then the breach faction's.

Big things go before small ones, and required things before optional ones, so clutter never
takes an anchor's spot.

### Routes (Phase 5)

A **route** is where people walk through a room: the walkways tagged from each doorway to the
centre, plus the row of floor in front of any prop placed with *Marks Route* (the crew
service door, so staff traffic counts). The distance of a tile from the routes is counted in
steps over the floor plan, around inner walls and pillars but not around props, so it stays
the same while the room is furnished (`RouteMap`).

Two placement options use it:
- **Near Route** *N*: only where a tile of the prop is within *N* steps of a route. Concealment
  patches use 2: beside the way through, never on it (they still avoid the walkway tag).
- **Off Route** *N*: only where every tile is at least *N* steps from every route: dead ends
  and back corners. VOID's shadow pockets use 3.

A room with no route (no doorway) puts no limit on either. A *Required* placement that finds
no spot drops both rules when it is relaxed, along with its tags and zone. Because the
service door is placed with the side dressing, before the room type's concealment, a crew
Stealth room's patch can gather by the staff door.

**Over low cover.** Enemies are not bound to the routes: once the NavMesh is built, every
straight run of low inner wall (low cover, `CoverHeights`) gets a link across its middle, a
few tiles wide at most (`VaultLinkPlanner`), and so does low, thin furniture such as barriers
and counters (`VaultLinkBuilder`). A link is kept only where walking round is at least 2.5×
the hop, and enemies take it with a hop (`EnemyVault`). A divider of low walls is therefore
cover from fire but not a barrier to a flank; only full-height walls shape where enemies can go.

## 5. Realities

| | BIO | VOID | TECH |
|---|---|---|---|
| **Priorities** (concealment / cover / hazards) | High / Low / Medium | Low / Medium / High | Medium / High / Low |
| **Outline** | Favours domes and rings (curved walls) | Smaller rooms (×0.8) | Favours rectangles |
| **Structure** (where the function has none) | Broken growth-column grid: a ruin grown over | Office maze: folds the room into corridors | Pylon grid and a checkpoint barrier: ordered lanes |
| **Additions** (every room it holds) | Wall remnants | Fold walls: full-height runs that pinch the floor | None: keeps the lanes open |
| **Dressing swaps** | Furniture becomes overgrown mounds; rows break up | Furniture becomes jagged shards that block sight | Clutter becomes barricades and turrets |
| **Concealment** | Many patches beside routes (×2): BIO's walls are its thickets | Few shadow pockets (×⅓) | Shadow pockets as the room type brings them (×1) |
| **Hazards** (×⅓ / ×1 / ×2 of the authored counts) | Medium: acid pools, thorn snares, spore pods | High: ice patches, frost traps, ritual circles | Low: live wiring, trip mines, jammer pylons |
| **Fill** | Medium (0.3), mostly soft | High (0.55, props ×1.4), hard | Low (0.3, props ×0.9): the lanes stay open |
| **High ground** (leaning: share of elevation picks that raise) | Low, 10%: the floor mostly sinks (pits, craters) | Medium, 30% | High, 60%: platforms and perches; enemies favour their edge (×3) |
| **Fortified entrances** (leaning: share of doorways) | Low, 10%: a low root wall | Medium, 30%: a full-height baffle | High, 60%: a low checkpoint line |
| **Loops** (leaning: share of rooms) | High, 60%: a full-height thicket wall, 3 tiles | Low, 10%: a full-height fold, 2 tiles | Medium, 30%: a 2.4 m server bank, 2 tiles |
| **Dead ends** (leaning: chance per 64 tiles) | Medium, 30%: a hollow 2 wide, 2 deep | High, 60%: a dark pocket 2 wide, 3 deep | Low, 10%: a bay 1 wide, 2 deep |
| **Places** (`FactionDesign` › *Layouts*, `RoomLayout` › *Factions*) | Favours the Grove, Orchard, Nave, Grow Hall, Garden and Command Dais; its own Larder and Tannery (Storage) and Village of the Herd (Cargo Bay) | Favours the Cabin Corridor (a motel), Dormitory, Twin Cabin, Media Lounge, Diner, Fields and Executive Suite; its own Funeral Parlour (Chapel) | Favours the Customs Hall, Waiting Lounge, Checkpoint, Capsule Hotel, Bunk Comb, General Store, Clean Rooms and Auditorium; its own Ration Point (Store) |
| **Light** (leaning: share of the floor lit) | Medium, 30%: scattered golden patches | Low, 10%: a few hard cold pools with shadows | High, 60%: an even grid of soft warm-white pools |
| **Ground cover** (leaning: who grows in a shared room) | High: dirt and moss (`BioOvergrowthProfile`) | Medium: a thin frost on the walls and corners (`VoidFrostOvergrowthProfile`) | Low: bare floor |

### Concepts and leanings: the 60-30-10 rule

A reality's character is a set of **concepts**, each set to High, Medium or Low per reality. They
come in groups of three, and within each group every reality has one High, one Medium and one Low.
The levels follow the **60-30-10 rule** (`ConceptShare`): a High concept takes 60% of the group, a
Medium one 30% and a Low one 10%. So every reality gets the same total and a Low concept is a small
accent, never absent: what one leads in, another answers. The fight-room **priorities**
(concealment, cover, hazards) are the first group, a mix every fight room aims for; the others are
**leanings** (`FactionDesign` › *Leanings*, `FactionLeanings`), where a level is how often the
concept shows.

| Group | Concept | BIO | VOID | TECH | Status |
|---|---|---|---|---|---|
| Combat | Concealment | **High** | Low | Medium | Done (priority) |
| | Cover (walls and half walls) | Low | Medium | **High** | Done (priority) |
| | Hazards | Medium | **High** | Low | Done (priority) |
| Space | High ground | Low (sinks) | Medium | **High** | Done (leaning) |
| | Headroom | **High** (tall domes) | Low (low ceilings) | Medium | Planned |
| | Clutter | Medium | **High** | Low | Exists as fill share; to become a leaning |
| Approach | Fortified entrances | Low | Medium | **High** | Done (leaning) |
| | Loops (ways round) | **High** | Low | Medium | Done (leaning) |
| | Dead ends | Medium | **High** | Low | Done (leaning) |
| Atmosphere | Light | Medium | Low | **High** | Done (leaning) |
| | Ground cover | **High** (overgrowth) | Medium (frost) | Low | Done (leaning) |
| | Anomaly (displaced, repeated, off-grid) | Low | **High** | Medium | Planned |
| Resources | Metal | Medium | Low | **High** | Done (`FactionDefinition` › *Resources*) |
| | Chemical (minerals, gases) | Low | **High** | Medium | Done |
| | Organic | **High** | Medium | Low | Done |

Walls and half walls are one concept, **cover**: somewhere to fight from, whatever its height. BIO
is Low on it because its thickets do the job of walls for it (concealment High); VOID keeps its
walls (Medium) for the narrow, haunted feel and leads in **hazards** instead. With the Approach
group done each reality leads in two finished concepts: BIO concealment and loops, VOID hazards
and dead ends, TECH cover and high ground (and fortified entrances, the Approach group's third).

**Resources** are the one group outside the build: what turns up in a reality's containers, drops
and resource nodes (`FactionDefinition` › *Resources*, `ResourceLean`; FEATURES › Loot & Drops).

**The fight-room mix.** Each trait's share of the floor is turned into units on its own scale
(`RoomTraitMeasure.FullShareOf`: 10% of the floor concealed is a full unit of concealment, 50%
with cover beside it a full unit of cover, 10% under a hazard a full unit of hazards), and a
trait's level is its part of the room's units: under 20% Low, under 45% Medium, else High (halfway
between 10, 30 and 60). Every fight room, whoever holds it, aims for the same total, one unit
(`MixBudget`), within twice or half of it (`MixSlack`). So BIO aims for about 6% of its floor
concealed, 5% beside cover and 3% under hazards; TECH 3%, 30% and 1%; VOID 1%, 15% and 6%. The
scales were set without a sweep and want retuning from one.

**High ground** (`ElevationLean`). The elevation budget (§18) tops up a room's off-level floor with
weighted options, the same amount for every reality. A reality's level is the share of those picks
that raise the floor (platforms, raised sections, perches) rather than sink it (sunken floors,
craters), by each rule's direction (`IElevationRule`): TECH 60%, VOID 30%, BIO 10%. The raising
options' weights are scaled together, and the sinking ones', so each keeps its part within its
side. A room with no design keeps the budget's own weights (about 94% raising today).

**Fortified entrances** (`EntranceBarrierStructureRule`, the design's *Entrance Barrier*). Two
tiles inside a doorway, past the floor kept clear in front of it, a line of inner wall reaches to
each side of the way in, with its gap where the route crosses. It runs after the reality's additions
and never divides the room into zones. A doorway in a corner has no clear way in and is skipped.
Each doorway gets one with the level's share as its chance: High 60%, Medium 30%, Low 10%.
- TECH (High): `TechCheckpointEntranceBarrierStructureRule`, 1.1 m, two tiles to each side: a checkpoint line to shoot over.
- VOID (Medium): `VoidBaffleEntranceBarrierStructureRule`, full height, one tile to each side: the entrance pinches to a single tile.
- BIO (Low): `BioRootEntranceBarrierStructureRule`, 1.1 m, one tile to each side: a low wall of roots.

**Loops** (`LoopStructureRule`, the design's *Loop*). A free-standing run of inner wall in the
contest, within two tiles of the main lane (§15, *The flank*), with a ring of open ground floor all
the way round it: a fight can circle it, break sight behind it and come out the other end. The
wall never crosses a route or crowds a doorway, pillar or stairs, never divides the room into zones,
and never closes the way round of a room that had one. A room with no arrival may have it anywhere.
A room gets one with the level's share as its chance: High 60%, Medium 30%, Low 10%.
- BIO (High): `BioThicketLoopStructureRule`, full height, 3 tiles: a thicket to dodge round.
- TECH (Medium): `TechServerBankLoopStructureRule`, 2.4 m, 2 tiles: a bank of racks.
- VOID (Low): `VoidFoldLoopStructureRule`, full height, 2 tiles.

**Dead ends** (`DeadEndStructureRule`, the design's *Dead End*). A pocket against the room's wall,
walled down both sides so it opens only at its mouth; in a corner the room's wall closes one side.
Its floor is ground floor off the walkways, clear of doorways, the centre, pillars and stairs, so it
lies out of the traffic: VOID's dead-end posts (§9, ×3 and held) and *Off Route* shadow pockets find
it. It never divides the room into zones. A room rolls once for every 64 tiles of floor (at least
once), each roll carving one with the level's share as its chance.
- VOID (High): `VoidDarkDeadEndStructureRule`, full height, 2 wide and 3 deep: somewhere to wait in the dark.
- BIO (Medium): `BioHollowDeadEndStructureRule`, full height, 2 wide and 2 deep: a hollow in the growth.
- TECH (Low): `TechBayDeadEndStructureRule`, full height, 1 wide and 2 deep: a storage bay.

**Light** (`RoomLightingProfile`, the design's *Lighting*; `RoomLightPlanner`, `RoomLightBuilder`).
Downlights under the ceiling of every room a reality holds: spot lights pointing down, each throwing
a pool of the profile's *Pool Radius* on the floor below (its cone reaches the floor at the pool's
edge and not much past it, so the light stays in the room rather than shining through its walls).
The level is the share of the floor lit: High 60%, Medium 30%, Low 10%, so a room gets as many pools
as cover that share (at least one, at most 24), fewer toward the frontier with the rest of the design.
The profile says how they fall: *Even* spreads them by farthest-point sampling from the middle (an
ordered grid on any shape of floor, drawing nothing by chance), *Scattered* drops them at random a
pool's width apart. Floor within 1.5 m of the lights (a high platform) gets none over it. Intensity
is given for a 4 m drop and scaled so every pool throws the same brightness on its floor. Each room
draws from its own layer of the level's `lighting` seed, so nothing else moves. The light is only a
look: nothing in the game (sight, stealth, the director) reads how lit a tile is.
- TECH (High): `TechRoomLighting`, Even, 1.5-tile pools, warm white, soft edges.
- BIO (Medium): `BioRoomLighting`, Scattered, 1.25-tile pools, golden, each ±45% bright: dappled light.
- VOID (Low): `VoidRoomLighting`, Scattered, 1-tile pools, cold blue, hard edges and hard shadows.

With the scene's sun still lighting every room, the pools read as colour and brightness on top of it;
VOID's dark only reads fully under ceilings (`LevelBuildSettings` › *Build Ceilings*).
`LevelBuildSettings` › *Light Faction Rooms* switches it off.

**Places: the rooms each reality draws** (GDD › Faction Concepts, *Rooms to draw*). A reality
also decides how the ship's places are arranged in the rooms it holds, in two ways:
- **Favoured layouts** (`FactionDesign` › *Layouts*, `LayoutPreference`): a weight multiplier on a
  place's existing layouts, like its favoured floor plans, so its rooms come out as the GDD's rooms
  more often: TECH's transit concourse (Customs Hall ×4, Waiting Lounge ×2), police box (Checkpoint
  ×4), capsule barracks (Capsule Hotel ×4, Bunk Comb ×2), ration point (General Store ×2), clean room
  lab (Clean Rooms ×4) and assembly hall (Auditorium ×2); BIO's Greenwood (Grove ×4, Orchard ×3), bone
  chapel (Nave ×3), abbey garden (Grow Hall ×3, Garden ×3) and keep (Command Dais ×4); VOID's motel
  (Cabin Corridor ×4), cabin (Dormitory ×2, Twin Cabin ×2), living room (Media Lounge ×4), diner
  (Diner ×4), farmhouse (Fields ×4) and detective's office (Executive Suite ×4).
- **Its own layouts** (`RoomLayout` › *Factions*): an arrangement only its rooms use, for a GDD room
  no shared layout fits. TECH's *Ration Point* (Store: the General Store's shelf rows behind a
  checkpoint line, a vending alcove), BIO's *Larder and Tannery* (Storage: racks of hanging carcasses
  in aisles, barrels, a butcher's table) and *Village of the Herd* (Cargo Bay: shelters among the
  pavilions, crate pens, barrels), VOID's *Funeral Parlour* (Chapel: rows of seats before the altar,
  votive candles, flowers at the doors). Each is built from the closest shared layout, so it keeps
  its structure and placement rules.

Both move toward plain with the rest of the design (§10): a favoured weight toward 1, and an own
layout's weight is multiplied by the room's design strength, so the frontier mostly keeps the
ship's arrangements. Where a place has no layouts but a reality's own, the place's plain arrangement
stays a choice. A place with no layouts for the holder rolls exactly as before (`RoomFunction.PickLayout`);
a Breach room's holder decides. The Room Gallery shows a reality's own layout in a room that reality
holds, and the Room Generator builds a pinned one in its reality's room when *Faction* is Any.

**Ground cover** (the design's *Overgrowth*, §19). BIO grows dirt and moss; VOID a thin frost
(`VoidFrostOvergrowthProfile`: 0.12 m, one or two small patches, piled against the walls and corners,
walkways bare, a pale matte slate unlike the blue of its ice hazards); TECH grows nothing. In a Breach
room where both realities grow, the one with the higher level grows, on its own side (`OvergrowthSource`),
so BIO's moss beats VOID's frost either way round and every BIO room builds as it did before.

The four leanings' walls go up in order after the reality's additions: barriers, dead ends, then the
loop, so the loop's way round is judged with the rest standing. Each draws from a stream of its own,
so nothing else in the room moves. All four thin toward the frontier with the rest of the design (§10).

**Hazards** (`FactionDesign` › *Hazards*, a `RoomDressing` of `RoomHazard` props). Each belongs to
the faction's side (`Team`), so its own enemies cross it unharmed, and it is live from the moment
the level is built. Every reality has three kinds, authored at Medium counts (per 64 tiles of
floor: 1–3 patches in drifts, 0–1 trap beside the routes, 0–1 totem) and scaled by its hazards
share: ×2 for VOID (High), ×1 for BIO (Medium), ×⅓ for TECH (Low). Any placement that rolls one
keeps at least one, so in small rooms a Low accent reads a little heavier than 10%.

| | Patch (`HazardPatch`: the shared lingering zone, never fading) | Trap (`HazardTrap`: the shared `Trap`, single use) | Totem (`HazardTotem`: a stone base with the curse grenade's totem and a zone; shoot the totem to clear it) |
|---|---|---|---|
| **VOID** | `VoidIcePatch`: frostbite (`VoidFrostEffect`: up to 40% slower and 20% less armour, wearing off once you step off; never freezes) | `VoidFrostTrap`: 0.4 s after a hostile steps near, 15 damage over 2.5 m, a 1.5 s stun and frostbite, a noise that brings VOID | `VoidRitualCircle` (60 health): a curse within 3 m, part of every hit taken is true damage |
| **BIO** | `BioAcidPool`: light damage and poison | `BioThornSnare`: snaps shut at once, restrains for 2.5 s and bleeds; shooting it only breaks it | `BioSporePod` (40 health): a poison cloud within 3 m |
| **TECH** | `TechLiveWire`: lightning damage and shock jolts | `TechTripMine`: 0.6 s fuse, 25 damage over 3 m, a short stun; shooting it sets it off | `TechJammerPylon` (60 health): no abilities within 4 m |

### Priorities and generation

The priorities say what a reality's **fight rooms** (room types with enemies) should offer.
`RoomTraitMeasure` reads each trait off the finished floor:
- **Concealment**: the share of walkable floor under a `ConcealmentZone`.
- **Cover**: the share of walkable floor with hard cover right beside it (`RoomCover`): an inner
  wall of any height, a pillar, solid furniture, the face of raised floor or a half wall along
  its ledge. The room's own walls don't count.
- **Hazards**: the share of walkable floor under a hazard (a prop with a `RoomHazard`).

Each trait's level is its part of the room's mix (above, *The fight-room mix*).

The measure also keeps how narrow the room is (floor at most 2 tiles across) and its longest
open lane with whether cover stands beside it. They set no level any more; the Room Lab still
warns of a long lane with nothing beside it in a room no faction holds, and the sweeps chart both.

Generation follows the priorities in two ways (Phase 1):
- **Steering.** Concealment placements are scaled by the concealment priority's share against
  Medium's (`ConceptShare.ScaleOf`): ×⅓ for Low, ×1 for Medium, ×2 for High. A design's *Hazards*
  dressing is placed in its fight rooms only, scaled the same way by its hazards priority and by
  the room's design strength.
- **Pick the best fit.** A fight room's structure, and then its furnishing, are each tried
  from several seeds (`LevelBuildSettings` › *Priority Tries*). The try whose measured levels
  are closest to the priorities is kept.
  - Try 0 is the seed the room always had, and another try is kept only if it fits strictly
    better. So a room that already fit doesn't change.
  - The structure step is scored on its cover's amount only, against what the cover's share
    of the budget asks for (within twice or half), because concealment and hazards come from props.
  - The furnishing is scored on the mix's levels, and one more when the total is outside the budget.
- **Refine by moving.** A furnishing that still misses is not thrown away for another seed: it
  is fitted by hill climbing (`RoomPlanRefiner`). The loose cover and clutter a room type and
  a faction add (their dressing, not the function's furniture, offerings, anchor, foothold or
  side dressing) can each be moved. A step picks one such prop and puts it on another spot its
  placement allows (the same tags, zone, spacing and facing as when it was placed, and a room
  that stays whole), then keeps the move only if the room is closer to the priorities.
  - **The score is smooth.** `RoomTraitFit.Miss` counts levels off, which a single prop rarely
    changes, so the search follows `RoomTraitFit.Gap`: for a trait off its level, how far its
    score has got toward the wanted level (`RoomTraitReading.PositionOf`: Low is 0–1, Medium
    1–2, High 2–3). It is 0 exactly when `Miss` is 0. A lost flank costs 1.
  - **What can't move.** Required pieces, groups, twins, anything keyed or set Near another,
    anything that keeps floor in front of it or marks a route, and anything placed as a cluster,
    line, showcase or centred block (`RoomPropPlacement.CanRelocate`).
  - **A fitting room is left alone.** A try that fits makes no moves, and a move never makes a
    room worse. Each try refines from its own stream, so planning draws are unchanged.
  - *Refine Steps* (`LevelBuildSettings`) is how many moves a try gets; 0 turns it off.
    A step costs a trait reading, far less than another try's whole structure and furnishing.

Concealment a room *type* needs whoever holds it (a Stealth room's `ExtraDressing`) is never
scaled. The Room Lab shows what each trait wants and what the room has, which furnishing
try was kept and how many props were moved to fit. Where no try fits, the check names the
setting to change.

## 6. Breach rooms (Phase 6)

A Breach room (and a Rift, the other room type held by two realities) is **split by zone**:
the reality that holds it and the one breaching it each dress their own side.

1. **Building.** The holder's design builds the room, as for any room it holds: the
   function's structure (or the holder's), then the holder's additions.
2. **Breach divider.** If the room is still one zone after that, the breaching reality's
   *Breach Divider* (`FactionDesign` › *Structure*) goes across it, a `PartitionStructureRule`
   two-fifths to halfway along the longer side, with openings where walkways cross:
   - BIO: a low root wall (1.1 m, 2-tile openings).
   - TECH: a low checkpoint line (1.1 m, 3-tile openings).
   - VOID: a full-height fold (2-tile openings).
   A room too small for two 8-tile sides stays whole.
3. **Who gets which zone** (`BreachSplit`). A *breach doorway* is one whose corridor comes
   from a room the breaching reality holds. The breaching reality takes every zone with a
   breach doorway, and the holder takes the rest. If no zone has one, or every zone does,
   the holder keeps the largest zone and the breaching reality takes the others.
4. **Dressing by side.** On each side:
   - The room type's cover goes down in that reality's pieces (its *Dressing Swaps*).
   - Then the reality's own props follow.
   - Counts that scale by room size read that side's floor alone.
   Everything before that is shared: the offerings, the function's furniture, the side
   dressing and the room type's *Extra Dressing*. The fill share and prop scale stay the
   holder's.
5. **A room that stays whole** is dressed as before: the holder's cover everywhere, and both
   realities' props anywhere.

The Room Lab shows the split. Its report has a *Breach* row naming each side's zones, and the
tile readout names the side. A Recipe Breach room's first doorway comes from the breaching
reality's territory.

A gradient from the breach doorway (swaps get more likely closer to it) would look more
natural but is harder to read and tune. It stays a possible follow-up.

## 7. Placeholder kit

Until there is art, every structure piece, anchor and prop is a prefab built from Unity's
primitives (cubes, cylinders, spheres, capsules), like the setups in the AISimulator and ShootingRange
scenes. Each one is coloured by its role with the Gridbox prototype materials, so a room reads
at a glance in play and in the Room Lab. When a real model arrives, it replaces the
placeholder inside the same prefab, so no rule or asset has to change.

| Role | Colour (Gridbox material) | Examples |
|---|---|---|
| Columns and neutral structure | White, Grey 1 | Round and square columns |
| Built inner walls and pillars | The level's wall material; low cover in its low-cover material | Rows, dividers, counters |
| BIO pieces | Green 1–3 | Growth column, root mound |
| TECH pieces | Cyan, Blue 1–3 | Console, barricade |
| VOID pieces | Purple, Magenta | Shard, fold |
| Anchors | Orange | Bar counter, operating table, reactor (Phase 3) |
| Furniture | Brown, Grey 3 | Shelves, pews, beds (Phase 3) |
| Machines | Yellow, Grey 4 | Turbines, pumps, conveyors (Phase 3) |
| Concealment | Green (decor, no collider); VOID dark violet | Existing `ConcealmentPatch`, `GrassPatch`, `MossPatch`; `ShadowPocket` (Phase 5) |
| Ship operations | Orange marks the place's main machine; Yellow machinery and hazard; Red fuel and danger; Blue 2 coolant; Green 2 waste; Cyan live power and screens; Grey 3/4 housings | `Transformer`, `Compactor`, `FuelTank`, `HeatExchanger`, `Pump`, `HazardBarrier` |

The colours are one asset, `Data/Level/Placeholders/DefaultPlaceholderPalette`: each swatch
names its role (Anchor, Machinery, Danger, Coolant, Waste, Screen…). Every part of every prop
and structure piece uses one of its swatches (`PlaceholderKitTests`), so a new colour is added
there first, with what it means.

**Placeholder Prop Builder** (Window › CGD › Placeholder Prop Builder) makes a kit prop:
up to three parts (box, cylinder or sphere), each a palette colour, sized in metres, shown from
above against the footprint it will take with its front edge marked, and warned about when it
sinks into the floor, reaches past its footprint or has nothing solid. *Start from* gives a
wall cabinet, machine, tank or console sized to the footprint. *Rework prop* loads an existing
prop; saving rebuilds it in place, so its root keeps its identity and everything that places it
keeps working.

Rules for placeholder prefabs:
- **At most three primitives**, each in the colour of its role: a body and one or two
  details that say what it is (a desk and its chair, a sofa's seat and back). No legs,
  handles, LEDs or drawer fronts. `PlaceholderKitTests` checks it.
- **Origin** at the base. For props, the origin is the centre of the footprint and +Z is the front.
- **Pillar prefabs** (`_pillarPrefab` on the structure rules) are 1 m wide and 1 m tall. The
  builder stretches each one to its pillar's width and height, so one column prefab fits any
  room height, and broken columns too.
- **Prop size** matches the placement's footprint in tiles (3 m a tile).
- **Colliders:** a collider on every solid part; none on decor.
- **Location:** `Prefabs/Environment/Structure/` for structure pieces, `Prefabs/Environment/Props/` for props.

### Furnishing rules (Phase 3)

These are how each card becomes a function's `_props` list:
- **Anchor first.** It is `Required` and placed before any furniture, against a wall
  (`AgainstWall`) with a tile of floor in front of it. The middle of the room belongs to the
  room type's centrepiece (a chest, a boss, a terminal), so anchors stay off it.
- **Furniture after it.** Counts scale with the room's size (`ScaleByRoomSize`) and stay
  modest, because the room type's cover dressing comes next and needs floor too. The
  faction's fill share caps everything.
- **Aisles rooms** put their furniture against the rows (`AgainstWall` with no `On` tag finds
  inner walls too), so shelves line the shelving rows and seats line the seat rows.
- **Reuse before making.** Props that already exist (`Table`, `Bed`, `Chair`, `Sofa`,
  `OfficeDesk`, `ServerRack`, `ProductionLine`, `Planter`, `StreetLamp`, `CabinetBank`,
  `Crate`) are used where they fit. New placeholders are added only for what is missing.
- **Already furnished** places keep their props: Restaurant, Quarters, Park, Grand
  Atrium, Cargo Bay, Docking Bay and Storage. Lobby gains its reception desk. Casino, Library
  and Pool are furnished by layout (section 12).
- **Something to do.** A piece idle enemies would use gets an *Activity* (`InterestKind`):
  consoles are operated, machines serviced, storage rummaged, planting fed at, seats and
  beds lounged on. The kind says which factions come (TECH operates and services, VOID
  rummages and lounges, BIO feeds), so the same room is lived in differently by each holder.
- **Sets, not scatter.** Pieces that belong together are one placement with *Members* (a table
  and its chairs), and pieces that serve another stand *Near* it (section 12).

## 8. Room cards

One line per function. A card is the spec its asset is built to; a room that can't be
described in one line has no clear identity yet. Columns:
- **Side**: G1 is guest first class, G2 guest steerage, C crew and service.
- **Anchor**: the `Required` piece, placed before anything else.
- **Plays as**: what a fight there should feel like before a reality changes it.

The *Now* column says what the asset has today: S is its own structure, P is props, L layouts, K shared kits (section 12). Park and
Farm take the holding reality's structure unless a layout brings its own; Junction stays bare on purpose.

| Room | Category | Side | Pattern | Anchor | Furniture | Plays as | Now |
|---|---|---|---|---|---|---|---|
| Grand Atrium | Entertainment | G1 | Ring | Central fountain or statue | Benches round the ring, planters | Circle the centrepiece; balcony-like edges | S, P, L |
| Casino | Entertainment | G1 | by layout | Cashier cage on a wall | Slot banks, card-table pits, roulette, bar with stools, sofas | Lanes between slot banks; tables as cover at crossings | S, P, L |
| Theatre | Entertainment | G1 | Aisles | Stage (placed by each layout) | Seat rows facing the stage | Lanes down the aisles, stage as high ground | S, P, L |
| Exhibit Hall | Entertainment | G1 | Hall | Centre display | Display cases on a lattice | Open hall, cases as waist cover | S, P, L |
| Bar | Entertainment | G2 | Ring | Bar counter (placed by each layout) | Stools, booths along walls | Counter splits the room; booths for close range | S, P, L |
| Restaurant | Commercial | G1 | Cells | Kitchen wall (divider) | Tables in the dining zone, ovens in the kitchen | Open dining room, tight kitchen | S, P, L |
| Food Court | Commercial | G2 | Hall | Kiosk island | Table clusters, kiosks on walls | Many low cover pieces, no long lanes | S, P, L |
| Kitchen | Commercial | C | Service | Cooking line along a wall | Prep tables, shelves | Narrow gaps between counters | S, P, L |
| Promenade | Commercial | G1 | Strip | — | Shopfronts on the walls, planters down the middle | Long lane broken by planters | S, P, L |
| Cabin Row | Residential | G2 | Cells | — | Bunk, locker per cabin | Corridor with cabin doors; close range | S, P, L |
| Quarters | Residential | G1 | Cells | Divider wall | Bed, desk, wardrobe | Two zones, a doorway between | S, P, L |
| Commons | Residential | G2 | Hall | Seating island | Sofas, tables | Medium cover all round | S, P, L |
| School | Residential | G2 | Aisles | Teacher's desk | Desk rows | Low cover rows facing one wall | S, P, L |
| Pool | Recreation | G1 | by layout | The pool basin (grows with the room) | Lounger pairs facing it, jacuzzis, slide, pool bar, palms | Open water, cover only round the edge | S, P, L |
| Park | Recreation | G1 | Hall | Central tree | Hedges, benches, paths | Hedges hide; long views across lawns | P, L |
| Gym | Recreation | G2 | Aisles | — | Machine rows | Rows of hard cover | S, P, L |
| Observation Deck | Recreation | G1 | Strip | Window wall | Telescopes, benches facing out | Open lane along the window | S, P, L |
| Wellness Center | Recreation | G1 | Cells | Divider wall | Treatment beds, steam booths | Small rooms, soft light | S, P, L |
| Medical Bay | Medical | C | Cells | Operating table | Beds along walls, trolleys | Curtained bays | S, P, L |
| Ward | Medical | C | Aisles | — | Bed rows | Rows of beds as low cover | S, P, L |
| Pharmacy | Medical | G2 | Service | Counter | Shelf rows | Counter in front, shelves behind | S, P, L |
| Laundry | Residential | C, G2 | Service | Bank of washers on a wall | Linen carts, laundry bags, a utility sink | Machines along the walls, a cramped centre; rows of garment racks to slip between | S, P, L, K |
| Store | Commercial | G2, G1, C | by layout | Till past the doorway | Shelves, displays, boxes | Aisles of gondola shelving, or an open floor round display islands | S, P, L, K |
| Morgue | Medical | C | Service | Drawer wall | Slabs on a lattice | Cold, narrow gaps | S, P, L |
| Security Office | Security | C | Cells | Checkpoint barrier | Desks, lockers | Checkpoint funnels in | S, P, L |
| Armory | Security | C | Aisles | Weapon rack wall | Rack rows, crates | Narrow aisles, hard cover | S, P, L |
| Barracks | Security | C | Aisles | — | Bunk rows, lockers | Rows across the room | S, P, L |
| Engine Room | Engineering | C | Service | Turbine block on a wall (*Plant*) | Control station, pipe run; nozzles, pumps, radiators, hazard cordon by layout | Narrow gaps, hazard in the centre | S, P, L, K |
| Reactor Core | Engineering | C | Ring | Reactor | Consoles round it | Circle the core; no sight across | Landmark |
| Life Support | Engineering | C | Service | Scrubber on a wall (*Plant*) | Pipe run; tanks, pumps, scrubber ring, grow racks by layout | Cramped, machine noise | S, P, L, K |
| Workshop | Engineering | C | Service | Workbench line | Tool racks, crates | Medium clutter | S, P, L |
| Processing Plant | Engineering | C | Aisles | Conveyor line (*Plant*) | Service corner; machines on a lattice, smelters by layout | Production lines as lanes | S, P, L, K |
| Power Distribution | Engineering | C | Service | Transformer standing free (*Plant*) | Breakers, control station; breaker walls, capacitor rows, transformer ring by layout | Live panels round the walls, one big block in the middle | S, P, L, K |
| Waste Reclamation | Engineering | C | Hall | Compactor on a wall (*Plant*) | Recycling bins by it, service corner; sorting belt, hoppers, incinerators by layout | Bins and machines as scattered hard cover | S, P, L, K |
| Fuel Depot | Engineering | C | Service | Fuel tank on its side, back to a wall (*Plant*) | Fuel pumps by it, hazard cordon, pipe run; tank rows, bunkers, pump grid by layout | Long tanks make lanes; don't fight near them | S, P, L, K |
| Coolant Plant | Engineering | C | Hall | Heat exchanger on a wall (*Plant*) | Pumps round it, pipe run, control station; radiator rows, pump grid, radiator ring by layout | Radiator rows block sight, pumps as waist cover | S, P, L, K |
| Maintenance Hub | Engineering | C | Service | Tool rack on a wall (*Plant*) | Breakers, pipe run; crates, shelves, workbenches by layout | Small and cluttered; where the crawlways meet | S, P, L, K |
| Bridge | Command | C | Ring | Captain's chair and command table | Console arc | Arc of consoles facing the front | S, P, L |
| Control Room | Command | C | Aisles | Main screen wall | Console rows | Rows facing one wall | S, P, L |
| Comms Array | Command | C | Ring | Transmitter mast standing free (*Plant*) | Breakers; console rows, signal racks, big screen by layout | Racks round the walls, the mast in the middle | S, P, L, K |
| Offices | Command | C | Cells | — | Desks, cubicle walls (`OfficeMaze`) | Maze of short walls | S, P, L |
| Hydroponics Bay | Agriculture | C | Aisles | — | Grow racks on a lattice | Lanes between racks | S, P, L |
| Farm | Agriculture | C | Hall | — | Crop beds, irrigation | Low cover, long views | P, L |
| Water Treatment | Agriculture | C | Service | Tank on a wall (*Plant*) | Pipe run; tank grid, filters, settling basins, pump grid by layout | Hard cover, narrow gaps; open water in the settling hall | S, P, L, K |
| Laboratory | Science | C | Cells | Lab bench island | Benches, fume hoods on walls | Bench islands as cover | S, P, L |
| Data Center | Science | C | Aisles | — | Server racks on a lattice | Narrow aisles of tall racks | S, P, L |
| Library | Science | G1 | by layout | Front desk by the way in | Shelving, reading tables with chairs, carrels, sofas and lamps, card catalogue | Shelves block sight; reading area open | S, P, L |
| Chapel | Worship | G2 | Aisles | Altar | Pew rows | Pews as low cover facing the altar | S, P, L |
| Shrine | Worship | G2 | Ring | Shrine object | Candles, mats | Small, one centrepiece | S, P, L |
| Lobby | Transit | G1 | Hall | Reception desk | Seating, planters | Open hall with a desk | S, P, L |
| Junction | Transit | — | Strip | — | — | A crossing of routes; keep it bare | — |
| Cargo Bay | Transit | C | Hall | Dock door | Container stacks | Dense pillar grid of crates | S, P, L |
| Docking Bay | Transit | C | Hall | Airlock | Cargo, fuel lines | Wide grid, long lanes | S, P, L |
| Hangar | Transit | C | Hall | Shuttle | Tool carts, crates | Huge, one big obstacle | S, P, L |
| Escape Pod Bay | Transit | C | Strip | Pod row on a wall | Lockers | Long lane along the pods | S, P, L |
| Storage | Transit | C | Aisles | Shelf wall | Crate stacks | Narrow aisles | S, P, L |

---

## 9. Agents in the room

The map paints faction territory, room generation builds each faction's rooms to its
priorities, and the faction AI fights in them. This section is the seam between the last
two: where a room's enemies stand when it is built, and who patrols and who holds a post.
Before it, enemies stood on random free tiles and patrolled the room's four outermost corners,
whatever the room was made of, and a Breach room's two factions were mixed across both sides.

### Post kinds

Once a room is furnished, every floor tile an enemy may start on (inside the spawn margin,
off pillars, props, doorways and the centre spot) is read for what it offers (`RoomPostMap`):

| Kind | Where | Reads |
|---|---|---|
| **Concealed** | Under a concealment prop (patch, shadow pocket) | Hidden until someone is close |
| **Overwatch** | On a lane of at least 6 open tiles, with hard cover beside it | A firing position down a line of fire |
| **Choke** | At most 2 open tiles across one way | A corridor, aisle or gap between pillars |
| **Dead end** | 3 or more steps from every route | Out of the traffic, a back corner |
| **Route** | On or beside a walkway (doorways to the centre) | Where everyone passes |

A tile can be several kinds at once.

### Who stands where

Each `FactionDesign` has *Posts* (`PostPreference`):
- a **weight** for each kind: how much likelier a tile of that kind is than plain floor (weight 1);
- the kinds that make an enemy **hold** its post (stand guard, scanning) instead of patrolling.

| | BIO | VOID | TECH |
|---|---|---|---|
| Favours | Concealed ×4, choke ×1.5 | Dead end ×3, choke ×2.5 | Overwatch ×4, route ×1.5 |
| Holds on | Concealed: an ambush in the bushes | Dead end: waiting in the dark | Overwatch: covering the lane |

So the priorities a room is built to (section 5) are the ones its enemies use: BIO rooms get
concealment and BIO enemies wait in it.

`RoomEnemyPlanner` picks the posts. It is shared by the level and the Room Lab, like the furnisher.
- **Picking.** Spawns are picked one by one, at random in proportion to their weights, at least
  two tiles apart where the room allows. They come from the room's own seed, so the same seed
  puts enemies in the same places.
- **Breach rooms split by zone** (section 6) put each faction's enemies on its own side, with
  its own preference.
- **Patrols.** No enemy placed at build time is given a route: each explores from its post as
  its faction does (`PatrolDoctrine`), learning the room as it goes. The plan still draws a loop
  through the outermost walkable tiles of each side (never a pillar or a prop); an encounter's
  reinforcements walk the holder's.
- **Fallback.** A room without a design, or with no tile of the favoured kinds, spreads its
  enemies over plain floor as before.

The Room Lab's **Posts** layer paints the kinds and marks each planned spawn: a ring for one
holding its post, a dot for a patroller, with the patrol loop drawn per side.

### Next steps for the ecosystem

- **Territory depth.** Done: see section 10.
- **Agents using places at runtime** and **watching from their post**: done, but from each
  enemy's own experience rather than the room's post map. See section 11.

## 10. Territory depth (Phase 9)

The map's faction painter grows each territory out from an origin room. Each room gets an
*influence*: 1 at the origin, ×0.85 for every room further out, never below 0.35. Rooms an
anomaly flipped get 0.5. Room generation turns influence into how strongly the holding
faction's design shows, its **strength** (`LevelBuildSettings` › *Territory Depth*):

| Influence | Strength | Reads as |
|---|---|---|
| 0.7 and up (origin and the first two rings) | 1 | **Core**: the faction's architecture at its purest |
| between | rises evenly | **Held** |
| 0.35 and below | 0.4 | **Frontier**: the ship showing through, the faction thinning out |

A room whose node has no influence (0, as in old graphs) is built at full strength.

What strength does (`FactionStyle`, a design at a strength). Each number moves from the
neutral value toward the design's by the strength:
- **Floor plan.** Room size scale and shape weights. A shape the design never uses (weight 0)
  stays unused.
- **Structure.** The design's fallback structure is always built. Each of its *Additions*
  (wall remnants, fold walls) is built with chance equal to the strength.
- **Dressing.** Fill share, prop scale and the concealment step all blend. The room type's
  cover is swapped for the faction's version with chance equal to the strength, decided once
  per room. The faction's own props come in at the strength times their count.
- **Agents.** Post preferences move toward plain floor (×4 at core is ×2.2 at strength 0.4).
  Holding stays as it is.
- **Leanings.** The raising share of elevation picks moves back toward the budget's own, and the
  share of fortified doorways scales by the strength (TECH's 60% is 24% on its frontier).

Rooms at full strength draw no extra random numbers, so core rooms build exactly as before
from the same seed. A Breach room's breaching side is always at full strength: it is the
other reality bleeding in. The Room Lab's recipe has an *Influence* slider, and the report
shows the room's depth and strength.

## 11. Enemies learn their ground (Phase 10)

Section 9 places enemies when a room is built, from the room's own data. What they do
afterwards must come from what *they* know. An enemy is never handed the room's post map.
It learns the ground it walks, the way it already learns cover (`CoverKnowledge`): by being
there and looking. The longer it roams a room, the better it knows it, and it fights from
what it knows.

### What an enemy learns (`EnemyGround`, `PlaceMemory`)

About once a second, while it moves about, an enemy takes stock of where it stands. It sends
eight rays out at eye height (`GroundSense`) and reads the spot:

| Trait | How it tells | Means |
|---|---|---|
| **Hidden** | It is standing inside a concealment zone | A place to lie in wait |
| **Vantage** | One ray runs 15 m or more, and something solid stands within 1.5 m beside it | A firing position down a lane, with cover to duck behind |
| **Tight** | Some pair of opposite rays adds up to 4.5 m or less | A corridor or aisle |

It also spots concealment zones it can see from up to 20 m, and remembers them as hidden
places before it has been in them.

Each place is remembered by a 2.5 m cell, with:
- its traits;
- the way its longest ray ran (a vantage's lane);
- a **familiarity**. Each visit adds 0.25, a sighting from afar 0.15, and it never goes above 1.
  The ground an enemy walks every day becomes the ground it trusts;
- a **danger** level. It is set where the enemy was hurt and where it saw an ally fall, and
  fades over 30 s.

An enemy keeps at most 48 places and forgets the least familiar first. It forgets everything
when it is pooled and spawned again. Kin within 6 m pass on what they know well (familiarity
0.5 and up) every few seconds, at half the familiarity: a patrol that walked the east wing
tells the guard at the door.

### What it does with it

Each faction values the traits differently (`FactionDoctrine` › *Ground*):

| | BIO | VOID | TECH |
|---|---|---|---|
| Hidden / Vantage / Tight | 3 / 0.5 / 1 | 1 / 0.5 / 3 | 0.5 / 3 / 1 |
| Falls back to known ground | yes | yes | yes |
| Danger aversion | 1 | 0.5 | 1.5 |

- **Falling back.** When its morale breaks, an enemy whose doctrine says so runs to the best
  place it knows. A place's score is its value to the faction × familiarity × (1 − danger ×
  aversion) − distance / 25 m. Fresh danger at aversion 1 makes a place worthless until it fades. Only places within 25 m count, at least 6 m from the threat
  and no closer to it than the enemy is now. It holds there as it would in cover. With nothing
  good known, it falls back as before (cover, kin or its post).
- **Watching from its post.** A guard whose post it knows as a vantage faces down that lane
  instead of the way it happened to spawn.

Nothing here reads the level's tile data. A room built with concealment and lanes (sections
5 and 9) is simply ground worth learning: a BIO enemy that has walked its room knows where the
patches are, and one that wandered in from elsewhere doesn't yet.

The spectator's *Paths & plans* overlay shows the inspected agent's known places. Green
means hidden, red vantage, orange tight; larger means more familiar, and a cross marks danger.

### Next

- **Searching from memory.** A belief search could weigh the hidden places it knows (the
  target may be lying where *it* would).
- **Ambush from memory.** BIO hunters could set up in a known hidden place along the
  target's path instead of only where they spawned.

## 12. Layouts and set pieces (Phase 11)

A place should come out in many shapes, sizes and arrangements and still read as that place.
Two things make that work:
- **Layouts** give a place several arrangements.
- **Set pieces** keep each arrangement recognisable at any size.

### Layouts

A `RoomFunction` can list `RoomLayout`s (*Layouts*), and each room of that function picks one
by weight. The pick has its own seed layer, so places without layouts roll exactly as before.
The room's holder joins in: its own layouts become candidates and its favoured ones weigh more (§5,
*Places*).
A layout overrides only what it sets: floor plans, cells, size and structure. It also adds its
own set pieces. The function keeps what every arrangement of the place shares. The rule is:

> **The function says what the place is; the layout says how this one is arranged.**

Props go down in this order:
1. The function's anchor: its *Required* pieces, the same in every layout (the casino's
   cashier cage, the library's front desk). They go first so the layout's pieces can stand
   *Near* them and face them (desks facing the teacher, the catalogue beside the desk). Where
   the anchor's place is what tells the arrangements apart, each layout places its own as
   its first, *Required* set piece instead: the theatre's stage (on a wall, in the round,
   anywhere in a black box) and the bar's counter (on a wall, an island in the middle).
2. The layout's set pieces: what the arrangement is built around (the pool basin, the
   card-table pits, the seat rows).
3. The function's other props, the same in every layout (the pool's loungers round whatever
   water the layout put down).
4. The function's shared kits (*Sets*, below), the same in every layout. A layout's own
   kits go down right after its set pieces.
5. Everything after that, as before: side dressing, room type cover, faction props.

A function with no layout places its props in their own order.

Every generated place has three or four layouts. Junction stays bare on purpose, and the
Reactor Core is a hand-built landmark. Casino, Library and Pool are written out in full below
as worked examples; the layout assets in `Data/Level/Functions/Layouts/<Place>/` hold the rest.

| Place | Layouts (cells or size · structure) |
|---|---|
| Quarters | **Suite** (9–11 tiles · DividerWall); **Twin Cabin** (7–9 tiles · CornerPillars); **Penthouse** (2×1 · CornerPillars); **Studio** (7–9 tiles · CornerPillars); **Connecting Rooms** (9–11 tiles · DividerWall) |
| Cabin Row | **Cabin Corridor** (2×1 · OfficeMaze); **Dormitory** (10–12 tiles · LowRows); **Capsule Hotel** (9–11 tiles · LowRows); **Open Berthing** (9–11 tiles · LowRows) |
| Commons | **Lounge** (11–12 tiles · CornerPillars); **Rec Room** (2×1 · WidePillarGrid, GuestPavilions); **Hearth** (10–12 tiles · ColumnRing); **Common Kitchen** (10–12 tiles · CornerPillars); **Media Lounge** (10–12 tiles · CornerPillars) |
| School | **Classroom** (9–11 tiles · CornerPillars); **Lecture Hall** (2×1 · AcrossLowRows); **Study Room** (8–10 tiles · CornerPillars); **Horseshoe Classroom** (9–11 tiles · CornerPillars); **Seminar Room** (8–10 tiles · CornerPillars) |
| Park | **Garden** (2×1 · the faction’s · Open Floor); **Grove** (2×1 · the faction’s · Open Floor); **Plaza Garden** (10–12 tiles · CornerPillars, HubRing); **Sunken Garden** (2×1 · SunkenFloorElevation · Open Floor); **Rolling Lawn** (2×1 · MoundElevation · Open Floor) |
| Gym | **Weight Room** (10–12 tiles · LowRows); **Fitness Hall** (2×1 · WidePillarGrid, GuestPavilions); **Studio** (9–11 tiles · CornerPillars) |
| Observation Deck | **Window Gallery** (2×1 · CornerPillars); **Star Lounge** (10–12 tiles · ColumnRing); **Stargazing Dome** (10–12 tiles · ColumnRing); **Conversation Pit** (2×1 · CornerPillars, SunkenFloorElevation) |
| Wellness Center | **Treatment Suites** (9–11 tiles · OfficeMaze); **Spa Lounge** (9–11 tiles · CornerPillars); **Thermal Suite** (9–11 tiles · OfficeMaze) |
| Pool | **Lap Pool** (2×1 · CornerPillars, GuestPerimeterPavilions · Open Floor); **Lagoon** (2×2 · CornerPillars, GuestPerimeterPavilions · Open Floor); **Spa Terrace** (8–11 tiles · CornerPillars) |
| Theatre | **Auditorium** (2×1 · AcrossLowRows); **Cabaret** (10–12 tiles · CornerPillars); **Amphitheatre** (2×1 · AcrossLowRows); **Theatre in the Round** (10–12 tiles · ColumnRing); **Black Box** (8–10 tiles · CornerPillars) |
| Bar & Lounge | **Lounge Bar** (8–10 tiles · ServiceCounter); **Pub** (9–11 tiles · CornerPillars); **Cocktail Club** (9–11 tiles · ColumnRing); **Island Bar** (10–12 tiles · CornerPillars); **Sunken Lounge** (9–11 tiles · SunkenFloorElevation, CornerPillars) |
| Casino | **Slot Hall** (2×1 · LowRows); **Table Pits** (10–12 tiles · ColumnRing, CornerPillars); **High-Roller Salon** (7–9 tiles · CornerPillars); **Playground Floor** (2×1 · CornerPillars, SunkenFloorElevation) |
| Exhibit Hall | **Gallery** (10–12 tiles · ThreeLanes); **Sculpture Court** (10–12 tiles · HubRing); **Enfilade** (10–12 tiles · OfficeMaze); **Loop Gallery** (10–12 tiles, Ring · CornerPillars); **Exhibit Maze** (10–12 tiles · FoldWalls) |
| Grand Atrium | **Fountain Court** (2×2 · CornerPillars, HubRing · Open Floor); **Galleria** (2×2 · LowThreeLanes · Open Floor); **Sunken Court** (2×2 · SunkenCourtTerraces, Overpass · Open Floor); **Centrum** (2×2 · CornerPillars, MezzanineElevation · Open Floor) |
| Restaurant | **Dining Room** (10–12 tiles · DividerWall); **Bistro** (8–10 tiles · DividerWall); **Banquet Hall** (12–14 tiles · DividerWall, BanquetDaisElevation · Open Floor); **Diner** (9–11 tiles · DividerWall); **Open Kitchen** (10–12 tiles · ServiceCounter); **Buffet Hall** (10–12 tiles · DividerWall); **Terrace Dining** (10–12 tiles · DividerWall, MezzanineElevation) |
| Food Court | **Food Hall** (2×1 · WidePillarGrid, GuestPavilions · Open Floor); **Kiosk Ring** (2×1 · ColumnRing); **Night Market** (2×1 · LowThreeLanes · Open Floor); **Cafeteria** (2×1 · WidePillarGrid); **Scatter Servery** (2×1 · WidePillarGrid · Open Floor); **Seating Deck** (2×1 · RaisedMiddleTerraces, CornerPillars · Open Floor) |
| Kitchen | **Galley** (8–10 tiles · ServiceCounter, CornerPillars); **Line Kitchen** (9–11 tiles · LowRows); **Island Kitchen** (9–11 tiles · CornerPillars); **Zone Kitchen** (9–11 tiles · DividerWall); **Assembly Line** (8–10 tiles · CornerPillars) |
| Promenade | **Arcade** (2×1 · CornerPillars · Open Floor); **Boulevard** (2×1 · LowThreeLanes · Open Floor); **Terraced Walk** (2×1 · RaisedWalksTerraces, Overpass, CornerPillars · Open Floor) |
| Medical Bay | **Surgery** (9–11 tiles · DividerWall); **Clinic Bays** (2×1 · OfficeMaze) |
| Ward | **Long Ward** (2×1 · LowRows · Open Floor); **Bay Ward** (2×1 · OfficeMaze); **Racetrack Ward** (2×1 · ColumnRing · Open Floor) |
| Pharmacy | **Counter Shop** (6–8 tiles · ServiceCounter, CornerPillars); **Dispensary Aisles** (8–10 tiles · ShelfRows); **Compounding Room** (8–10 tiles · DividerWall) |
| Laundry | **Wash Hall** (2×1 · CornerPillars, PlatformElevation); **Launderette** (6–8 tiles · CornerPillars); **Pressing Room** (8–10 tiles · CornerPillars) |
| Store | **General Store** (9–11 tiles · ShelfRows, StoreStockroom); **Boutique** (9–11 tiles · CornerPillars); **Duty-Free Hall** (10–12 tiles · CornerPillars) |
| Morgue | **Cold Room** (7–9 tiles · CornerPillars); **Autopsy Suite** (8–10 tiles · DividerWall); **Drawer Gallery** (8–10 tiles · ShelfRows) |
| Security Office | **Checkpoint** (10–12 tiles · CheckpointBarrier); **Holding Cells** (10–12 tiles · OfficeMaze); **Surveillance Room** (9–11 tiles · CornerPillars) |
| Armory | **Rack Aisles** (8–10 tiles · ShelfRows); **Vault** (6–8 tiles · CornerPillars); **Issue Counter** (9–11 tiles · ServiceCounter) |
| Barracks | **Bunk Rows** (10–12 tiles · LowRows); **Bunk Bays** (2×1 · OfficeMaze) |
| Workshop | **Fab Shop** (10–12 tiles · CornerPillars); **Assembly Bay** (2×1 · ThreeLanes); **Tool Crib** (9–11 tiles · ServiceCounter) |
| Processing Plant | **Line Hall** (2×1 · LowRows · Open Floor); **Sorting Floor** (2×1 · ThreeLanes · Open Floor); **Smeltery** (2×1 · WidePillarGrid · Open Floor) |
| Life Support | **Scrubber Hall** (10–12 tiles · CornerPillars); **Plant Room** (9–11 tiles · DensePillarGrid); **Atmosphere Processor** (10–12 tiles · ColumnRing); **Air Garden** (10–12 tiles · WidePillarGrid) |
| Engine Room | **Turbine Hall** (2×1 · CornerPillars); **Drive Gallery** (2×1 · LowRows); **Thruster Bay** (2×1 · CornerPillars); **Drive Core** (2×1 · ColumnRing); **Catwalk Hall** (2×1 · CornerPillars, MezzanineElevation) |
| Power Distribution | **Switchgear** (9–11 tiles · CornerPillars); **Capacitor Hall** (2×1 · LowRows · Open Floor); **Substation** (10–12 tiles · ColumnRing) |
| Waste Reclamation | **Sorting Line** (2×1 · LowRows · Open Floor); **Compactor Bay** (10–12 tiles · CornerPillars); **Incinerator Hall** (2×1 · WidePillarGrid, ServicePavilions · Open Floor) |
| Fuel Depot | **Tank Row** (2×1 · CornerPillars · Open Floor); **Pump Room** (9–11 tiles · DensePillarGrid); **Bunkers** (2×1 · CornerPillars · Open Floor) |
| Coolant Plant | **Radiator Gallery** (2×1 · ShelfRows); **Pump Hall** (2×1 · WidePillarGrid · Open Floor); **Cryo Loop** (10–12 tiles · ColumnRing) |
| Maintenance Hub | **Crawlway** (7–9 tiles · CornerPillars); **Parts Store** (8–10 tiles · ShelfRows); **Repair Bay** (9–11 tiles · CornerPillars) |
| Comms Array | **Signal Room** (9–11 tiles · AcrossLowRows); **Antenna Gallery** (10–12 tiles · ColumnRing); **Relay Closet** (7–9 tiles · CornerPillars) |
| Bridge | **Command Deck** (2×1 · ColumnRing · Open Floor); **Flight Bridge** (2×1 · AcrossLowRows · Open Floor); **Horseshoe Bridge** (2×1 · CornerPillars · Open Floor); **Command Dais** (2×1 · CornerPillars, PlatformElevation · Open Floor) |
| Control Room | **Operations** (9–11 tiles · AcrossLowRows); **Monitoring Ring** (10–12 tiles · ColumnRing); **Situation Room** (10–12 tiles · CornerPillars) |
| Offices | **Cubicles** (9–11 tiles · OfficeMaze); **Open Plan** (2×1 · LowThreeLanes); **Executive Suite** (9–11 tiles · DividerWall) |
| Hydroponics Bay | **Rack Rows** (2×1 · ShelfRows); **Grow Hall** (2×1 · LowThreeLanes · Open Floor); **Aquaponics Bay** (2×1 · WidePillarGrid · Open Floor) |
| Farm | **Fields** (2×1 · the faction’s · Open Floor); **Orchard** (2×1 · the faction’s · Open Floor) |
| Water Treatment | **Tank Farm** (2×1 · CornerPillars · Open Floor); **Filter Gallery** (2×1 · LowRows · Open Floor); **Settling Pools** (2×1 · CornerPillars · Open Floor); **Pump Station** (9–11 tiles · DensePillarGrid) |
| Laboratory | **Wet Lab** (9–11 tiles · DividerWall); **Clean Rooms** (2×1 · OfficeMaze); **Island Benches** (10–12 tiles · CornerPillars) |
| Data Center | **Server Aisles** (8–10 tiles · ShelfRows); **Core Vault** (9–11 tiles · ColumnRing); **Rack Pods** (9–11 tiles · CornerPillars) |
| Library | **Stacks** (10–12 tiles · ShelfRows); **Reading Hall** (2×1 · WidePillarGrid); **Rotunda** (10–12 tiles · ColumnRing); **Mezzanine Stacks** (10–12 tiles · CornerPillars, MezzanineElevation) |
| Chapel | **Nave** (9–11 tiles · AcrossLowRows); **Round Chapel** (9–11 tiles · ColumnRing); **Meditation Room** (7–9 tiles · CornerPillars); **Raised Chancel** (9–11 tiles · PlatformElevation) |
| Shrine | **Alcove Shrine** (6–8 tiles · ColumnRing); **Garden Shrine** (7–9 tiles · CornerPillars); **Lantern Walk** (6–8 tiles · CornerPillars) |
| Lobby | **Reception Hall** (1×1 · CornerPillars, HubRing); **Waiting Lounge** (9–11 tiles · LowRows); **Rotunda Lobby** (10–12 tiles · ColumnRing) |
| Cargo Bay | **Container Yard** (2×1 · DensePillarGrid, ServicePavilions · Open Floor); **Loading Dock** (2×1 · ThreeLanes · Open Floor); **Dock Neck** (2×1, Waist · WidePillarGrid · Open Floor); **Split Deck** (2×1 · SplitLevelTerraces · Open Floor); **Ro-Ro Deck** (2×1 · LowThreeLanes · Open Floor); **Logistics Module** (7–9 tiles · CornerPillars); **Loading Platform** (2×1 · CornerPillars, PlatformElevation · Open Floor) |
| Docking Bay | **Airlock Hall** (1×1 · WidePillarGrid, ServicePerimeterPavilions); **Fuel Dock** (1×1 · CornerPillars); **Customs Hall** (1×1 · CheckpointBarrier) |
| Hangar | **Flight Deck** (2×2 · CornerPillars, ServicePerimeterPavilions · Open Floor); **Maintenance Bay** (2×1 · CornerPillars, ServicePavilions · Open Floor); **Launch Bay** (2×1 · ThreeLanes); **Service Pit** (2×1 · BridgedSunkenFloorElevation, CornerPillars · Open Floor) |
| Escape Pod Bay | **Pod Gallery** (8–10 tiles · CornerPillars); **Muster Station** (9–11 tiles · LowRows); **Launch Ring** (9–11 tiles · ColumnRing) |
| Storage | **Shelf Aisles** (8–10 tiles · ShelfRows); **Crate Stacks** (8–10 tiles · WideShelfRows); **Aisle Comb** (8–10 tiles, Comb · ShelfRows); **Cage Store** (9–11 tiles · StorageCages); **High Bay** (9–12 tiles · PalletRackRows) |

**Worked examples.**

| Place | Layout | Cells / size | Shapes | Structure | Set pieces |
|---|---|---|---|---|---|
| Casino | **Slot Hall** | 2×1 | Rectangle, Long Hall, Stepped | `LowRows` (slot banks) | Slot machines lining both faces of the rows, bar (110+ tiles), lounge stage (250+), roulette (200+) |
| | **Table Pits** | 10–12 | Rectangle, Dome, Cross, Bays | `ColumnRing`, `CornerPillars` | Card tables on a 2×2 lattice, mirrored; roulette (90+); rugs among the pits; bar (110+) |
| | **High-Roller Salon** | 7–9 | Rectangle, Dome, Bays | `CornerPillars` | One or two card tables, a bar, sofas with rug and lamp, planters |
| Library | **Stacks** | 10–12 | Rectangle, Long Hall, L | `ShelfRows` | Shelves lining the rows, study carrels on the walls, a reading nook off the routes |
| | **Reading Hall** | 2×1 | Rectangle, Bays, Long Hall | `WidePillarGrid` | Shelves round every wall, reading tables on a 2×3 lattice, mirrored; lamps and rugs among them |
| | **Rotunda** | 10–12 | Dome, Ring | `ColumnRing` | Shelves round the dome, reading tables, sofas facing the middle |
| Pool | **Lap Pool** | 2×1 | Rectangle, Long Hall | `CornerPillars`, `GuestPerimeterPavilions` | A basin 60% × 30% of the hall (it may cross the walkways), one or two jacuzzis by it |
| | **Lagoon** | 2×2 | Dome, Rectangle, Cross | `CornerPillars`, `GuestPerimeterPavilions` | A basin half the room each way, a children's pool (400+), a slide into the water (150+), jacuzzis, palms |
| | **Spa Terrace** | 8–11 | Rectangle, Bays, Dome | `CornerPillars` | A plunge pool, two or three jacuzzis |

What each place keeps in every layout:
- **Casino**: a required cashier cage on a wall, and slot machines along the walls.
- **Library**: a required front desk on a wall within a step of a route (by the way in), and the card catalogue beside it.
- **Pool**: pairs of loungers under a parasol facing whatever is keyed *Pool* (basins and jacuzzis), the pool bar (100+ tiles) and palms in the corners.

In the worked examples, the numbers in brackets are *Min Room Tiles*. A multi-cell layout falls back to one cell
where its neighbours leave no room, and its set pieces still fit, because they grow with the
room or are left out by size.

### Researched places

#### Cargo Bay and Storage

The first places rebuilt from how real ones are laid out (warehouse flow and racking,
ship holds and ro-ro decks, the station's logistics modules, self-storage halls). The
rest of the catalogue follows the same way, a place at a time.

**Cargo Bay.** A cargo bay is organised round where goods come in: the place's anchor is
now one or two **dock doors** (`ServiceDoor`, *Key* `Dock`, *Marks Route*), and the layouts
stage their cargo in front of them. Its layouts follow the three warehouse flows and the
ship's holds:
- **Container Yard**: containers in bays on a 3×2 lattice, the way a hold stows them, a
  forklift working the stacks (*Key* `Stack`) and loose freight on the walls.
- **Loading Dock**: a U-shaped dock, more doors along the walls with pallets staged in front
  of each and forklifts working them.
- **Dock Neck**: the L-shaped flow on the Waist shape, a receiving hall where pallets wait by
  the dock and pallet racks at the back, off the routes, through the neck.
- **Split Deck**: on-deck and under-deck: heavy containers in the middle, crates and light
  stowage bags round them.
- **Ro-Ro Deck**: a roll-on, roll-off vehicle deck: low lane dividers, vehicles and trailers
  parked nose to tail down the lanes, fuel drums in the corners.
- **Logistics Module**: a cramped one-cell module like the station's supply modules, racks on
  every wall and stowage bags strapped in front of them.

**Storage.** A storeroom is about how goods are racked, so its layouts follow the main
storage systems:
- **Shelf Aisles**: selective shelving, every shelf reachable from an aisle, a picking cart.
- **Crate Stacks**: block stacking: pallets packed along wide rows, few aisles.
- **Aisle Comb**: shelving bays off a spine.
- **Cage Store**: a self-storage hall: a corridor one tile wide with narrow units opening on
  both sides (`StorageCagesStructureRule`, an Office Maze with 2-deep, 1–2-wide units and no
  suites), each unit holding a stack of crates and perhaps a shelf.
- **High Bay**: narrow-aisle pallet racking: full-height rows three tiles apart in long runs
  (`PalletRackRowsStructureRule`), pallet racks lining every face, a forklift in the aisles and
  pallets waiting just inside the way in.

New pieces for them: `PalletRack` (two levels of loads with an orange beam, high cover),
`Pallet` (a wrapped load, low cover) and `CargoBag` (a strapped stowage bag), with
`CargoContainer`, `Forklift` and `ServiceDoor` back from the cut.

#### Entertainment

The guest halls kept their layouts where they already matched how such rooms are planned,
got the real pieces back (`SlotMachine`, `CashierCage`, `RouletteTable`, `Stage`, `Fountain`
in place of lockers, counters, tables and rubble) and gained the arrangements that were missing:
- **Casino.** The two schools of casino planning: Friedman's *maze* (dense slot banks, short
  sightlines, no central aisle) is the **Slot Hall**; the *playground* that replaced it (open
  floor under a high ceiling, slots in islands, a table pit and a feature in view) is the new
  **Playground Floor**: card tables on a lattice in a sunken pit, roulette beside them, slot
  machines clustered in islands, a fountain in view of the way in (150+ tiles) and a bar on a
  wall (110+). Slots outnumber tables, as on real floors.
- **Theatre.** The stage forms: **Auditorium** is the proscenium (rows facing a stage on one
  wall), **Amphitheatre** the thrust (benches wrapped round three sides), **Cabaret** tables
  facing the stage; new are **Theatre in the Round** (the stage in the middle, seat rows all
  round it) and the **Black Box** (a small bare room, the stage wherever the show puts it,
  loose chairs facing it and flight cases in the corners). The stage moved from the place into
  each layout to allow it.
- **Bar & Lounge.** The bar shapes: a straight bar on a wall (**Lounge Bar**, **Pub**,
  **Cocktail Club**) and the new **Island Bar** (the counter in the middle with stools on both
  faces, banquettes on the walls, high tables round it), plus the **Sunken Lounge**: a lounge pit
  of sofas round low tables, the bar on a wall. The counter moved into each layout too.
- **Grand Atrium.** The cruise-ship centrum: the new **Centrum** has a mezzanine, a stage with
  benches facing it, one or two glass lifts (`GlassLift`), a bar at the foot, shopfronts round the
  walls and a tree in the middle.
- **Exhibit Hall.** The museum circulation types: open plan (**Gallery**), core and satellites
  (**Sculpture Court**), linear procession (**Enfilade**), and now the **Loop Gallery** (cases
  along a ring that brings visitors back to the way in, an information lectern there) and the
  **Exhibit Maze** (a labyrinth of fold walls with cases spread through it).

#### Residential

The crew and passenger rooms gained the arrangements their real counterparts are known by:
- **Quarters.** Hotel room types: the **Suite** (bedroom and living room behind a divider),
  **Twin Cabin** and **Penthouse** were there; new are the **Studio** (one open room: the bed,
  a kitchenette counter with a sink beside it, a table for two near it, a sofa on a rug) and
  **Connecting Rooms** (a divider wall with a doorway splits the room in two, each half with
  its own bed, locker and lamp).
- **Cabin Row.** Beside the cabin corridor, dormitory and capsule hotel, **Open Berthing** is a
  ship's crew berthing: bunks along every wall, low locker rows down the middle, a mess table
  with stools.
- **Commons.** A shared lounge is zoned by activity, the loud kitchen apart from the quiet seats:
  the **Common Kitchen** has counters and a sink on a wall with a vending machine, dining tables
  near it and sofas away from the routes; the **Media Lounge** has a screen on a wall
  (*Key* `Screen`) with sofas facing it, a rug in front and, in a big room, a card table.
- **School.** The classroom seating plans: rows facing the teacher (**Classroom**), tiered rows
  (**Lecture Hall**) and group pods (**Study Room**) were there; new are the **Horseshoe
  Classroom** (desks along the walls facing the middle, the lectern by the teacher's desk) and
  the **Seminar Room** (one round table, chairs on both sides, shelves and a screen on the walls).
- **Restroom.** It furnishes rooms in buildings and pavilions, which don't pick layouts, so it
  stays one arrangement, now planned like a public washroom: the toilets (`Toilet`, back from the
  cut) as a stall row along one wall and the sinks in a row of their own.

#### Food

The galley line (`KitchenLine`: a counter with a hob and an extractor hood) is back from the cut
as the Kitchen's and Restaurant's anchor, and the food places gained the layouts their trade
plans by:
- **Kitchen.** The commercial kitchen layouts: galley, island and line were there; new are the
  **Zone Kitchen** (a divider splits the cooking and prep side from a scullery of sinks and
  store shelves) and the **Assembly Line** (a second range near the place's cooking line, then
  the pass counter, *Key* `Pass`, with a trolley beside it: food moves one way down the wall).
- **Restaurant.** The kitchen stays behind the dining room in the back zone. New are the
  **Diner** (booths nose to tail along the walls, a counter with stools, a few tables), the
  **Open Kitchen** (the kitchen wall is a low service counter diners see over, tables on a
  lattice and a chef's counter with stools) and the **Buffet Hall** (buffet counters end to
  end down the middle, *Key* `Buffet`, a trolley by them and tables round them).
- **Food Court.** Beside the food hall, kiosk ring and night market: the **Cafeteria**, a crew
  mess with a serving line along one wall (*Key* `Servery`), long tables on a lattice with six
  chairs each and tray bins by the routes; and the **Scatter Servery**, the modern cafeteria
  that breaks the queue up into free-standing stations (*Key* `Station`) with table clusters
  between them.

#### Raised and sunken floor

Layouts built round a level of their own, with *Floor* keeping their pieces on it, and three
kits that only go up or down (Pit Lounge, Mezzanine Tables, Dais). Each falls back to the
ground floor where the room gets no platform or pit, so it never comes up bare:
- **Chapel › Raised Chancel**: the sanctuary of a church, up steps from the nave: the altar and
  a lectern on a stage against the far wall (`StageElevation`), pews below facing it. The
  altar moved from the place into each layout to allow it.
- **Bridge › Command Dais**: the command table and the captain's chair up on a dais, consoles
  on the floor round it and the main screen on a wall. The command table moved into each layout.
- **Cargo Bay › Loading Platform**: a dock platform at the height of a vehicle's bed, pallets
  staged on it, a forklift and containers on the floor below.
- **Restaurant › Terrace Dining**: a railed gallery of tables for two above the dining room
  (`MezzanineElevation`), the kitchen behind its wall as usual.
- **Library › Mezzanine Stacks**: shelves along the gallery, reading tables on the floor.
- **Park › Sunken Garden**: a sunken garden: a fountain and planters down in the hollow,
  benches round the rim facing it.
- **Observation Deck › Conversation Pit**: a lounge well of sofas round a table, the telescopes
  on the walls.
- **Engine Room › Catwalk Hall**: consoles and pipe runs up on a gallery above the plant.
- **Grand Atrium › Centrum** gained Mezzanine Tables on its mezzanine.

#### Laundry and Store

Two places the ship needs to read as a lived-in liner, built from how real ones work and from
the films and games that set scenes in them.

- **Laundry** (Residential; crew, then steerage; prefers Habitation). A real cruise-ship laundry
  is a crew space below the guest decks, packed tight: a tunnel washer, washer-extractors and
  dryers, then flatwork ironing and folding lines, linen moved on carts and conveyors because
  there is no room to walk behind the machines (MSC World Europa's laundry drops washed linen to
  a lower deck for ironing). Every Laundry keeps a bank of washers on a wall, linen carts by them
  and bags of laundry in piles. Its layouts:
  - **Wash Hall** (2×1): the industrial laundry. Washers nose to tail down the hall (the tunnel
    line), ironing and folding counters with carts by them, linen shelved along the walls, and
    bags of soiled linen sorted up on a raised platform when the room gets one.
  - **Launderette** (6–8 tiles): the guests' self-service room. Dryers stacked beside the washers,
    a folding table in the middle, benches for the wait and a change machine. The horror games set
    in late-night laundromats (Bloodwash, Laundry Night) get their dread from that wait between
    cycles in a harshly lit, empty room.
  - **Pressing Room** (8–10 tiles): first class's valet and dry cleaning. The dry cleaner's rail of
    pressed clothes as rows of garment racks with aisles between them (racks hide anyone behind
    them, so it is a sneaking room), pressing tables on the walls and the valet's desk just inside
    the way in.
- **Store** (Commercial; steerage, first class, crew; prefers Commerce). Called a store so that it is
  never mistaken for the map's Shop rooms, where the player trades. Cruise retail moved from small
  hidden shops of trinkets, duty-free liquor and cigarettes to boutiques along the promenades, with
  tasting islands, fragrance bars and glass cases; *Passengers*' Avalon has a whole concourse where
  colonists buy what their new homes will need. Every Store keeps its till past the doorway (the
  first steps inside are where shoppers still take the room in, the "decompression zone") and
  boxes of stock by the walls. Its layouts:
  - **General Store** (9–11 tiles): the colonists' commissary. Gondola aisles (Shelf Rows, lined
    with shelving units as in Storage's Shelf Aisles), displays at the aisle ends where people pass, staples on the back wall so they walk the
    aisles to them, and a walled **Stock Room** at the back: shelves, boxes and a pallet. A store
    to hole up in with a back room to fall back to, as in *Dawn of the Dead*.
  - **Boutique** (9–11 tiles): first class. Glass cases of watches and jewellery on the open floor,
    clothes on rails round the walls, a sofa by the fitting rooms at the back, planters at the door.
  - **Duty-Free Hall** (10–12 tiles): a tasting bar in the middle with stools round it, bottles and
    perfume on shelves along every wall, cases in view of the way in. The floor circles the bar.
- **Corner Store**: a Town Square building (lot weight 2, the House 3, the others 1): a shop floor
  by the front door, furnished as a General Store, with its stock room across the back.
- New props, each used in more than one place: **Washer** (a front-loading machine, searchable:
  the Laundry's washers and dryers, the Dish Pit's dishwasher) and **Garment Rack** (a rail of
  hanging clothes: Laundry, Store and the Lobby's Cloakroom, whose coat rails it now is).

Sources: [Girbau, MSC World Europa laundry](https://www.girbau.com/en-gb/success-cases/msc-world-europa-sails-with-a-girbau-laundry-on-board/),
[Milnor, cruise ship laundries](https://www.milnor.com/industry-solutions/on-premise-laundry/cruise-ship/),
[Cruise & Ferry, the evolution of onboard retail](https://www.cruiseandferry.net/articles/tracking-the-evolution-of-onboard-retail-on-cruise-ships),
[ShipUniverse, experience-led cruise retail](https://www.shipuniverse.com/cruise/cruise-retail-is-moving-from-basic-duty-free-toward-higher-margin-experience-led-selling/),
[Shopify, retail store layouts](https://www.shopify.com/retail/the-ultimate-guide-to-retail-store-layouts),
[Space.com, designing the Passengers starship](https://www.space.com/34909-passengers-movie-starship-design-qanda.html),
[PC Gamer, Bloodwash](https://pcgamer.com/a-laundromat-becomes-a-blood-soaked-nightmare-in-bloodwash),
[Dawn of the Dead (1978)](https://wikiwand.com/en/articles/Dawn_of_the_Dead_(1978_film)).

### Set pieces

These options on `RoomPropPlacement` (every function, dressing and layout has them) keep a
place recognisable at any size:
- **Groups** (*Members*): pieces set round each prop on its tiles, turning with it, each with
  its own chance. Examples are two to four chairs round a card table, stools along a bar and a
  rug and lamp with a sofa. A group with no prefab of its own is just its members, like a pair
  of loungers and a parasol.
- **Relations** (*Key*, *Near*, *Near Distance*, facing *Toward Near*): a placement names what
  it put down, and later ones stand within a few steps of it and can face it. Loungers face the
  pool, the slide runs into the water and the catalogue stands beside the desk. If the key put
  nothing down, nothing is placed; a *Required* one is still placed anywhere.
- **Features that grow** (*Grow*, *Stretch*): the footprint is a share of the room's longer and
  shorter side, tried a few sizes smaller where it doesn't fit. The prefab is built for one tile
  and stretched to the footprint, so one basin fits every pool. Such a feature is part of the
  room's plan: it neither stops at nor uses up the fill share, so the furniture round it keeps
  its share.
- **Floor level** (*Floor*: Ground, Raised, Sunken): kept to the doorways' floor, to a platform,
  stage, mezzanine or upper terrace, or down in a pit, crater or lower terrace, every tile of
  the piece. A room that got no such floor (the rule found no room for it, or the level's
  settings allow no levels) puts those pieces anywhere instead, so it keeps its furniture.
  The Playground Floor's card tables stand in its pit and the Sunken Lounge's sofas in its well.
- **Pieces for big rooms** (*Min Room Tiles*): left out of a smaller room (or Breach side). That
  is not reported as a shortfall.

### Shared kits (prop sets)

A `RoomPropSet` (`Data/Level/Functions/Sets/`) is a named list of placements that several
places and layouts list under *Sets*, so a kit is tuned once and reads the same in every room
that has it. A kit's pieces can stand *Near* a key the room set before them, so a kit can
gather round whatever a place is built round.

| Kit | What it puts down | Used by |
|---|---|---|
| **Control Station** | One or two consoles facing the *Plant* within 4 steps, each with its chair behind | Engine Room, Power Distribution, Coolant Plant; Life Support's Atmosphere Processor |
| **Pipe Run** | Two to four pipe stacks in a line along a wall | Engine Room, Fuel Depot, Coolant Plant, Maintenance Hub, Life Support, Water Treatment; Kitchen, Laboratory, Hydroponics Bay, Pool, Escape Pod Bay |
| **Hazard Cordon** | Two to four barriers within a step of the *Plant*, facing it (72+ tiles) | Fuel Depot; Engine Room's Drive Gallery and Drive Core, Power's Substation, Processing's Smeltery |
| **Service Corner** | A tool rack on a wall, crates in a corner, perhaps a trolley | Waste Reclamation, Processing Plant; Workshop, Hangar, Docking Bay, Cargo Bay, Storage |
| **Breakers** | One to three breaker panels on the walls | Power Distribution, Maintenance Hub, Comms Array; Control Room, Bridge, Data Center, Security Office, Docking Bay, Hangar |
| **Terminal Bank** | One or two consoles against the walls, floor kept free in front | Control Room, Bridge, Data Center, Offices, Security Office, Laboratory, Docking Bay, Hangar |
| **Supply Stack** | Crate piles in corners and along walls, perhaps a trolley | Storage, Cargo Bay, Docking Bay, Hangar, Armory, Workshop, Kitchen, Pharmacy, Escape Pod Bay, Barracks, Laundry (Wash Hall), Store (General Store) |
| **Locker Row** | Two to four lockers nose to tail along a wall | Barracks, Gym, Security Office, Armory, Quarters, Cabin Row, Workshop, School, Pool, Wellness Center |
| **Seating Nook** | One or two benches against the walls with floor in front | Lobby, Promenade, Commons, Observation Deck, Wellness Center, Grand Atrium, Food Court, Medical Bay, Docking Bay |
| **Greenery** | One to three planters in corners and along walls | Grand Atrium, Lobby, Promenade, Commons, Offices, Restaurant, Wellness Center, Observation Deck, Chapel |
| **Vending Alcove** | One or two vending machines on the walls within two steps of a route, floor kept in front | Commons, Gym, Lobby, Promenade, Food Court, Barracks, Docking Bay, Escape Pod Bay, Medical Bay, School, Observation Deck, Hangar, Laundry (Launderette) |
| **Waste Point** | One or two recycling bins spread along the walls | Food Court, Kitchen, Promenade, Restaurant, Cargo Bay, Workshop, Commons, Lobby, Bar & Lounge, Hangar |
| **Corner Lamps** | One to three floor lamps in the corners | Quarters, Commons, Bar & Lounge, Casino, Library, Lobby, Offices, Observation Deck, Wellness Center, Restaurant, Theatre, Store (Boutique) |
| **Wash Station** | One or two sinks side by side on a wall, floor kept in front | Kitchen, Laboratory, Medical Bay, Morgue, Gym, Wellness Center, Ward, Pharmacy, Barracks, Laundry |
| **Study Desk** *(Residential)* | A desk on a wall with its chair in front and perhaps a lamp | Quarters, Cabin Row, School, Library |
| **Sun Deck** *(Recreation)* | One or two pairs of loungers under a parasol, facing the middle | Observation Deck, Park, Wellness Center |
| **Lounge Set** *(Entertainment)* | A sofa on a wall with a rug in front and a lamp beside it | Bar & Lounge, Casino, Theatre, Grand Atrium, Lobby, Observation Deck |
| **Pit Lounge** *(Sunken)* | Two to four sofas facing the middle with rugs, a low table among them, down in the pit | Observation Deck's Conversation Pit |
| **Mezzanine Tables** *(Raised)* | One to three tables for two up on the mezzanine, a lamp in its corner | Grand Atrium's Centrum, Restaurant's Terrace Dining |
| **Dais** *(Raised)* | Planters in the corners of the platform and candles clustered on it | Chapel's Raised Chancel |
| **Café Tables** *(Commercial)* | One to three tables with two to four chairs each, spread over the floor | Food Court, Promenade, Grand Atrium, Commons, Bar & Lounge |
| **Market Kiosks** *(Commercial)* | One or two kiosks facing the middle, floor kept round them (90+ tiles) | Promenade, Food Court, Grand Atrium |
| **Treatment Bay** *(Medical)* | One or two beds on the walls, each with an instrument trolley | Medical Bay, Ward, Wellness Center |
| **Guard Post** *(Security)* | A console and chair just inside the way in, by the route | Security Office, Armory, Data Center, Docking Bay, Hangar, Cargo Bay |
| **Rack Wall** *(Security)* | One to three weapon racks nose to tail along a wall | Security Office, Barracks |
| **Briefing Table** *(Command)* | A command table in the middle with up to six chairs (60+ tiles) | Control Room, Security Office, Offices |
| **Grow Station** *(Agriculture)* | Two to four grow racks in a line along a wall | Hydroponics Bay, Farm |
| **Lab Bench** *(Science)* | One or two workbenches on the walls with stools in front | Laboratory, Workshop, Maintenance Hub, School |
| **Showcase** *(Science)* | One to three display cases in plain view of the way in (60+ tiles) | Library, Lobby, Grand Atrium, School, Store (Duty-Free Hall) |
| **Waiting Seats** *(Transit)* | One or two seat rows on the walls | Lobby, Docking Bay, Escape Pod Bay, Medical Bay, Pharmacy |
| **Votive Candles** *(Worship)* | Two to four clusters of candles round the *Altar* | Chapel, Shrine |

The first five are tuned for the operations places (the Control Station, Hazard Cordon and the
operations Service Corner gather round the *Plant*); Terminal Bank to Wash Station stand Near nothing, so any
place may list them; the kits marked with a category are built for the places of that
category, and the Votive Candles gather round the *Altar* a chapel or shrine sets. Every kit's counts scale with the room (`ScaleByRoomSize`) where it is a
filler, so a closet and a hall are equally furnished.

**Growing the ecosystem.** To add a kit: make the asset under `Sets/` (copy one, give it a new
GUID in its `.meta`), then list it under *Sets* on each place or layout that wants it; the Room
Lab and *Check layouts* show it as a *Kit* piece. To add a place: a function, 2+ layouts in
`Layouts/<Place>/`, kits from the table, and its row in section 8. `PropSetTests` keeps the
books: every kit is listed somewhere, no place lists one twice, every generated place has two
layouts, and nothing stands Near a key that isn't set before it.

**Shapes in the wider ship.** Waist and Comb are no longer operations-only: Storage's Aisle
Comb, Barracks' Bunk Comb (bays off a spine) and Cargo Bay's Dock Neck (two halls joined by a
neck) use them, copies of an existing layout of the place on the new shape. A layout that only
changes the shape is the cheapest new arrangement: *Duplicate* it and swap the shape.

### Ship operations

The places that keep a colony ship flying, lit, breathing, watered and clean follow one
convention, so kits and new layouts fit any of them:
- **The main machine is keyed *Plant*.** Each place's Required piece (turbine, transformer,
  compactor, fuel tank, heat exchanger, tool rack, mast, scrubber, tank, conveyor) has *Key*
  `Plant`, and the kits stand *Near* it. A new operations place keys its machine the same way
  and lists the kits it wants.
- **Wall machines, floor machines.** A machine with a back (a compactor, an exchanger) goes
  against a wall; one you walk round (a transformer, a mast) stands free in the largest open
  area with a tile of floor round it.
- **Three or more layouts each**, from a cramped one-cell room to a two-cell hall: rows (aisle
  fights), a grid (scattered hard cover) and a ring or a bay (circling). The *Waist* shape (two
  halls joined by a neck) and the *Comb* shape (bays off both sides of an aisle) are for these.

`PropSetTests` holds them to it: every operations place keys its machine *Plant*, has a kit and
three layouts, and nothing anywhere stands *Near* a key that isn't set before it.

### Authoring helpers

- **New layout**: on a place's Inspector, type a name and *Create*. The layout is made in
  `Data/Level/Functions/Layouts/<Place>/<Name>RoomLayout.asset` and added to the place's list.
  On a layout's Inspector, *Duplicate* makes a variant of it the same way.
- **Check**: on a layout's Inspector, *Check* builds it over a run of seeds (4–48) through the
  level's own pipeline and lists every piece it can get: where it comes from (anchor, set piece,
  kit, place), how often it went down and how many of what it asked for. A piece that sometimes
  goes missing is red; hover it for why. The verdict flags failed rooms, a missing Required
  piece, floor cut off and a set piece that fits less than half the time, as `RoomLayoutTests`
  would. On a place's Inspector, *Check layouts* does every layout at once, one line each.
- **Placeholder props**: the Placeholder Prop Builder (section 7).

### Seeing it

- The **Room Lab** has a *Layout* choice under *Place*. *Open in Room Lab* on a layout asset
  opens its place in it, and the report names the layout.
- The **Map Graph** side panel pins a layout under a pinned place, and regeneration keeps it.
- The **Room Gallery** builds a room per layout (*Every Layout*), and the placard names the layout.

### Next

- Let a faction prefer layouts: VOID the salon's tight cells, TECH the hall's long lanes. That
  could be a weight multiplier per layout on `FactionDesign`, like its shapes.
- Let the check also report the room's traits per layout, so a layout can be tuned toward the
  fight it should play as.
- Placeholders are stretched boxes, so a pool's deck rim thickens with its size. Real art
  needs a basin that can be built to any footprint, or nine-sliced.

## 13. Buildings and towns (Phase 13)

A building (a school, a hospital, a library) has the same interior wherever it stands: a hall
with walled rooms, each furnished by its own place. In a ship room it is one arrangement of the
ordinary place (`School Floor`, `Hospital Floor`, `Library Floor` layouts, whose structure is a
`BuildingStructureRule`); in a town it stands on a lot with a shell, a front door and a roof. A
town is one room (the Town Square place) holding several buildings among open streets. All of
it is made from the pieces every room uses: inner walls, doorways and zones. Nothing changes in
the map graph or the corridor router.

| Piece | Role | Where |
|---|---|---|
| `BuildingPlan` | Data: hall width, the rooms wanted (place, count, width, placement) | `Data/Level/Buildings/` |
| `BuildingLayoutPlanner` | Plain C#: tiles a lot with the hall and rooms, returns a `BuildingBlueprint` (rectangles, doors, front door, rooms that didn't fit) | `Scripts/Level/Buildings/` |
| `BuildingBlueprintWriter` | Writes a blueprint into a `RoomStructure`: a wall between any two spaces, a lintel doorway at each door, each space registered with its place | same |
| `BuildingStructureRule` | The room is the building (a layout's structure) | `Data/Level/Structure/` |
| `TownStructureRule` | The room is streets with a grid of lots, each a walled, roofed building | same |

**Layout.** The hall runs in from the front door, `Entrance` rooms first beside it, then the
required rooms, then the optional, each on whichever side has more frontage left; leftover
frontage is filled by `Fills` rooms or the last room grows. A `Back` room closes the far end.
The plan tiles the whole lot (no floor is left unassigned), and a lot too small for a hall and
a room gets no building.

**Zones and furnishing.** Doorways through a building's walls are added with
`RoomStructure.AddOpening(…, separatesZones: true)`, so each room, the hall and the streets
are zones of their own. Each space is recorded (`RoomStructure.Spaces`) with a tile and its
place; `RoomFurnisher` then furnishes each space from that place's props in its own zone only,
through the same zone argument a Breach room uses. A space's place gives its furniture, not
its own structure rules.

**Safety.** The walls go in through `TryAddPartition`: if they would cut any floor off from the
room's doorways, nothing is built (the Room Lab warns). In a town, lots that would swallow a doorway, the centre spot
or an earlier structure are left as plazas.

**Open items.**
- A room's layout (`BuildingSpaceSpec` › `_layout`, or `_pickLayout`) furnishes it with the
  layout's set pieces and sets; the layout's structure rules (rows of seats built as walls)
  are not applied inside a room. Zone rules in its props are read against the room alone
  (`RoomPropPlacement.ForSingleZone`: "main space" is the whole room, "others" are skipped).
- The Corner Store plan is a shop floor (the Store's General Store set pieces, no shelf rows) and a
  stock room across the back (Stock Room, weight 0).
- The Restroom place (`Data/Level/Functions/`, not in the build settings' list) is used by the
  School, Hospital, Library and House plans; its toilets stand in a row along a wall (no stall walls: structure isn't built inside a building's rooms), with a row of sinks and a bin.
- A town's room is open-air: it sits under a sky dome (`SkyDomeBuilder`, shared with parks,
  *Sky domes* in the build settings). Its buildings are roofed (`StructureSpace.Roofed`, set
  by a shell-walled blueprint; `LevelGeometryBuilder.BuildCeilings` roofs those tiles even
  when ceilings are off) and lit by `BuildingLightBuilder`. The town has no sun light or sky
  ambience yet, only the dome to look at.
- The Town Square is in the build settings' place list at a low weight and `_unique`, so the
  ordinary weighted pick gives a map a town only sometimes. Tune the weight from Room Sweep
  and map runs.
- A building in a ship room is the ordinary room behind a door in a corridor wall. A distinct
  frontage on the corridor side (a facade matching the place) is not built: the doorway signs
  already name the place.
- A room with a building layout skips its place's own props (they would land in a hall), and
  a building layout has no set pieces of its own, so the layout tests that count set pieces
  skip it. The Room Lab reports a building that wasn't built (room too small, or its walls
  would cut floor off), the rooms a plan had no space for (`RoomStructure.LeftOut`) and any
  room too small for a piece.
- Not compiled or run in Unity (see the roadmap).

## 14. Composition and props in sets (Phase 14)

A room should read clearly from its floor plan alone, with even the plainest props. Two rules
make that work:
- **Composition comes from structure.** A big open room gets a known map pattern, not just a
  grid of pillars.
- **Props come in sets.** Every piece stands with the pieces it belongs to, or faces what it
  serves. Nothing is strewn about singly at a random angle.

### Composition patterns

| Pattern | Rule | How it plays | Layouts |
|---|---|---|---|
| **Three lanes** | `ThreeLanes` (2.4 m), `LowThreeLanes` (1.1 m) | Two walls down the room: a wide, exposed middle lane and two flanking lanes, joined at the ends and through one or two crossings | Boulevard, Galleria, Open Plan, Grow Hall (low); Gallery, Loading Dock, Assembly Bay, Sorting Floor (high) |
| **Hub** | `HubRing` (1.1 m rail) | A court round the centrepiece, a gap in each side, a loop round it: fights circle the court | Fountain Court, Sculpture Court, Reception Hall, Plaza Garden |
| **Pavilions** | `GuestPavilions`, `ServicePavilions` (anywhere); `…PerimeterPavilions` (along the walls) | Walled blocks you walk round break a hall into pockets; along the walls they make alcoves off an open middle | Food Hall, Rec Room, Fitness Hall, Container Yard, Maintenance Bay, Incinerator Hall (anywhere); Lap Pool, Lagoon, Flight Deck, Airlock Hall (perimeter) |
| **Two halves** | `DividerWall` (existing) | A main floor and a side room through two openings | Restaurant, Medical Bay, Laboratory and others (section 2) |

Rules for authoring them:
- **Lanes replace pillars.** A wall stays open beside a pillar, so a pillar grid would punch
  holes all along the lane walls. A lane layout lists the lane rule *instead of* its grid.
- **Pavilions go after pillars.** A pavilion only stands on open floor, with free floor all
  round it and nothing solid in its margin. List it after the room's pillar rules, so no
  pillar lands inside one.
- **A pavilion is an annex.** It is walled in with one doorway facing the room's middle and
  recorded as a space (`StructureSpace.Annex`). Its kind's place furnishes the inside alone: a
  Restroom Block gets toilets and sinks, a Bar Hut a counter, a Store Shed shelves. The room's
  own furniture, side dressing, cover, concealment and faction props go only on the floor round
  it (`RoomStructure.ZonesOutsideAnnexes`). A room's set pieces, like a pool basin, never
  straddle a pavilion's wall.
- All three keep every walkway and doorway open, and their walls go in through
  `TryAddPartition`, so the room stays one connected space. None of them divides zones, except
  that each pavilion is a zone of its own.

| Pavilion | Kinds (place) | Size |
|---|---|---|
| Guest | Restroom Block (Restroom), Bar Hut (Bar), Kiosk (Pharmacy) | 2×3–3×3, 3×3–3×4, 2×2–2×3 |
| Service | Store Shed (Storage), Guard Booth (Security Office), Tool Shed (Workshop) | 2×3–3×3, 2×2–2×3, 2×3–3×3 |

A room gets one or two, one for every 90 floor tiles at most, 2.6 m walls (high cover).

### Props in sets

The faction dressings, which every room a faction holds gets, are written as sets:

| Reality | Sets |
|---|---|
| **VOID** | Office desks in a **row** along a wall (`Line`), each with a desk lamp half the time; filing cabinets in **runs**; a **sofa** against a wall on a rug, with a lamp; an **interrogation table** with two or three chairs pushed back, and a **street lamp** standing over it (*Near* `VoidTable`, facing it); a safe in a corner |
| **TECH** | Server racks in mirrored **banks** along the walls (`Line`, keyed `TechRack`); an operator's **console** facing each bank with its chair behind (*Near* `TechRack`); a **sentry post** at each doorway behind its own barrier; production lines nose to tail |
| **BIO** | **Undergrowth** gathered round each tree (*Near* `BioTree`); an overgrown **resting spot** against a wall (a bench between two bushes, with a lamp post 60% of the time); ground cover and evenly spread concealment |

### Framing and stages

What the reference rooms (a mall concourse, a raised lounge, a kitchen island, a chapel) share
is that the room is laid out toward one thing, and the pieces round it come in mirrored pairs.
Two tools give a room that order:
- **Flank** (`PropSelection.Flank`, *Flanks* says what): pairs either side of an anchor, the
  same distance out (the nearest both fit, up to 3 tiles), backs in line with it and facing its
  way. Anchors: what the placement stands *Near* (it faces away from the wall it backs onto,
  else toward the way in), each **doorway** (along its wall, clear of its front), or each
  **flight** of stairs (side by side flights as one; at its top on raised floor, its foot
  otherwise). Nearest the way in first; a pair goes down whole or not at all; *Count* is rounded
  up to whole pairs. Used by `DoorwayPlanters`, the chapel's altar candles and the `Dais` kit.
- **Stage** (`ElevationRole.Stage`, `StageElevationStructureRule`): a platform against the wall
  across from the arrival (80%, else any wall), centred on the room's middle, climbed by one wide
  flight up the middle of its front or a mirrored pair at its ends (50/50). No symmetric stairs
  fit: that spot isn't used, and the rule tries smaller or elsewhere. Chapel, Theatre and the
  Bridge's dais layouts use it.

### Islands, activity areas and a beat down the route

Three more patterns from the reference rooms:
- **Island** (`ElevationKind.Island`, `IslandElevationStructureRule`): a block a level up with
  floor all round it, two tiles in from the walls, climbed from the floor round it. It stands as
  near the room's middle as the routes and centre spot allow (one of the three nearest spots
  that fit). As a Bastion it is half-walled all round with two flights on different sides: the
  Island Bar's counter and stool ring (*Floor* Raised) stand on it.
- **Activity areas** (`RoomPropPlacement.Area` / `Within`): an *Area* placement marks a patch of
  bare floor (a stretched rug, or nothing) under its *Key*; it takes no floor, and no other area
  overlaps or touches it. Placements *Within* that key stay wholly inside it, so a lounge corner's
  sofa, table, chair and lamp share one rug and a work corner's desk, shelf and lamp share their
  patch. `LoungeCorner` and `WorkCorner` kits; the suites list both.
- **Route rhythm** (Flank of `FlankAnchor.Route`): every *Rhythm.x* tiles along the walkway
  from the arrival, from the *Rhythm.y*-th on, a pair either side, at least *Flank Gap* tiles
  out. `Colonnade` (columns from 3) and `LampRow` (lamps from 5) alternate down the spine of the
  Promenade, Grand Atrium and Exhibit Hall.

Keys used by dressings are prefixed with their reality (`VoidTable`, `TechRack`, `BioTree`), so
they never meet a place's own keys (`Pool`, `Desk`, `Plant`).

**Next.**
- Give more places a composition pattern: Hangar's Maintenance Bay could take lanes, the
  Casino's Slot Hall a hub, and a reality could prefer a pattern (TECH lanes, VOID pavilions).
- A pavilion has no roof or lintel. Real art would want a hut kit (walls, a roof, a sign
  naming the place over the door).
- Cover dressings (barriers and crates) still go down one by one, chosen to cut firing lanes.
  They could become set pieces too: a crate pile with a barrier in front.
- Not yet compiled-and-run in Unity: the rules compile and their tests compile, and a preview
  run outside the editor drew the expected plans.

## 15. Room flow (Phase 15)

Everything above gives a room an identity: what it is, who it is for, who holds it. What it
lacked was a **direction**. Every doorway was alike, walkways ran from each one to the centre,
and nothing knew which way a player comes in, so a room had no beginning, middle or end. This
phase gives every room one, from ideas that recur wherever designers write about rooms that
generate well:
- **Encounter beats.** Level designers read a combat space in the order it is met: a threshold
  where the player gets a first look from a foothold, a contested middle, and a goal beyond it.
  An arena is anchored by a landmark seen on the way in (Disney's *weenie*; the Level Design
  Book's arenas "anchored by a large landmark with multiple entrances and exits").
- **Cycles, at room scale.** Cyclic dungeon generation (Joris Dormans, *Unexplored*) builds maps
  from loops rather than trees. The map already does that (loops, shortcuts, locks and keys:
  `FEATURES.md` › Map Graph Generation). Inside one room the same rule reads as combat design's
  "loops keep players and enemies from running into dead ends": a second way round cover.
- **Rewards behind the fight.** Brogue's *machines* put a reward room behind a guarded
  vestibule; the general rule is that what the player comes for lies past the encounter, not
  beside the door.

Wave function collapse was looked at and left out. Its strength is local adjacency (what may
sit next to what), which `RoomPropPlacement` already expresses with tags, sets, *Near* and
facing, while its known weakness is global coherence: the room-wide shape of a fight. The
claim-and-check planner keeps what WFC can't express (every free tile reachable from every
doorway), and this phase adds the room-wide structure on top.

### The way in and the bands

- **Direction.** Each doorway knows whether it leads **back** toward Start, **onward**, or
  neither (a loop between rooms equally deep), from the map depth of the two rooms it joins
  (`LevelDoorway.Direction`).
- **Arrival.** A room is entered by a doorway leading back, an ordinary or locked passage before
  a shortcut or secret one (`RoomFlowPlanner.ArrivalOf`). The Start room, and any room in a graph
  with no Start, has none: nothing in this section changes it.
- **Bands.** After the structure, every tile gets its steps from the arrival over the floor plan
  (round inner walls and pillars, not props, so the bands hold still while the room is
  furnished). Up to a quarter of the way to the farthest tile (at least two steps) is the
  **threshold** (`RoomTileTags.Threshold`); from 65% on is the **goal** (`RoomTileTags.Goal`); the
  contest lies between. Steps go round walls, so the floor just behind a divider is goal, not
  threshold, however near it is as the crow flies.

### What reads the flow

| Rule | What it does | Where |
|---|---|---|
| **Band** | A placement option: Threshold, Past Threshold or Goal, every tile of the prop. Dropped when a Required piece is relaxed; any band is the whole room when the room has no arrival | `RoomPropPlacement` › *Band* |
| **Offerings in the goal** | The offerings' nook is against a wall in the goal: the reward is what the fight stands between | `RoomPropPlacement.Nook` |
| **Showcase** | A selection: of the spots seen from the arrival, one at random among the deepest quarter. Pillars, props and inner walls 1.6 m or taller block sight; low walls and seat rows are seen over. Nothing seen: anywhere | `PropSelection.Showcase`, `ArrivalSight` |
| **Foothold** | Every fight room's threshold gets the build settings' *Foothold Dressing* (one or two barriers set across the line into the room), after the side's dressing and before the room type's cover. Each faction swaps it for its own: BIO a fallen log with a mossy crate or two beside it, TECH a mirrored pair of its barriers (a checkpoint), VOID overturned desks and a stack of crates. In a Breach room split into two sides whose way in is on the breach side, the breaching faction's version goes there, as the rest of that side's cover does | `LevelBuildSettings` › *Foothold Dressing*; `FactionDesign` › *Swaps* |
| **Enemies past the threshold** | Nobody starts or patrols in the threshold while there is floor beyond it | `RoomEnemyPlanner` |
| **Flank** | A fight room's structure and furnishing tries also score whether a second way leads from the threshold to the far end (below) | `RoomFlank`, `RoomTraitFit` tries |

**Showcase anchors.** The Required anchor is the room's identity, so these places show theirs
on arrival: Theatre (stage), Chapel and Shrine (altar), Bar (counter), Bridge (command table),
Control Room (main screen), Hangar (shuttle), Exhibit Hall (display), Escape Pod Bay (pods), and
the *Plant* of Engine Room, Life Support, Power Distribution, Waste Reclamation, Fuel Depot,
Coolant Plant, Maintenance Hub, Comms Array and Water Treatment. Library and Lobby keep their
desks *by the way in* (*Near Route*); Processing Plant's conveyor keeps its *Line*.

### The flank

The main lane is the shortest way from the arrival to the far end: the farthest other doorway
in the goal, or in a dead-end room the farthest goal tile. The lane is closed three tiles wide
through the contest (the threshold and goal stay open, so a way round may leave and rejoin it
there); if the far end can still be reached, the room has a flank. Props count as in the way.
- An open hall has one; a divider with one opening doesn't; a divider with two openings far
  apart does; rows running toward the far end do; rows across it do when they have more than
  one gap.
- Rooms under 48 floor tiles aren't judged.
- In the tries, a missing flank counts as one level off the priorities. As before, try 0 is
  kept unless another try fits strictly better, and only fight rooms held by a faction design
  get tries. A Strip room that can never have a flank keeps try 0.

### Seeing it

The Room Lab's **Flow** layer paints the threshold (teal) and the goal (gold), outlines the way
in, and its legend says whether a flank goes round; a fight room without one is listed as an
Info issue. The tile readout names the band. A Lab recipe room is entered from its first
doorway: a Start node stands past the first neighbour.

### Next

- A reward room with a vestibule (Brogue): the Treasure room's chest in the goal behind a
  guarded choke, built as a layout with a divider whose opening faces the arrival.
  to tune `ThresholdShare`, `GoalShare` and the flank's lane width.
- Foreshadowing across rooms (Dormans): a window or a gallery from which a later room's goal is
  seen before it is reached.
- Not run in Unity yet: compiled with the whole project against reference assemblies, and the
  flow tests run in a console harness (see the roadmap).

## 16. Order in the furnishing (Phase 16)

Play-testing showed rooms that were furnished but read as unplanned: benches and display cases at
odd angles and uneven intervals, a sculpture court's cases pushed out to the walls, cabin rows
with empty cabins, a hangar whose one shuttle was a speck. Three causes, three rules:

- **Square to the room.** A single-tile piece turned *Toward Centre* or *Toward Near* used to
  take the exact angle to its target. Now every facing but *Random* is a quarter turn
  (`PropPlacementRules.HasFreeYaw`), and *Random* is for loose clutter only.
- **Packed, not scattered.** *Spread* is blue noise: it puts each piece as far from the others
  as it can, which is right for clutter and cover but reads as "random intervals" for
  furniture. The new selection **Centred** (`PropSelection.Centred`) takes the free spot
  nearest the room's middle, or nearest what the placement stands *Near*, so a count grows
  one block outward. On a *Lattice* that is rows and columns with no holes, and with
  *Symmetric* it is mirrored. Every placement that stands *Near* something or sits on a lattice
  and picked *Random* or *Spread* now uses it: benches beside cases, scopes and trees,
  loungers along the water, pumps round the *Plant*, candles round the altar, consoles facing
  a rack, and ranks of tables, cases, machines, desks, tanks and trees.
- **One set per cell.** *Each Zone* (`RoomPropPlacement.EachZone`) makes *Count* apply to every
  zone the placement may use (*Zone* still says which). The Office Maze now seals each office's
  doorway as a zone boundary, so its offices are zones of their own. Before, the whole maze was
  one zone, and every *Others* placement in a maze layout (bunks, beds, desks, lab benches)
  found no floor at all.

| Room | Before | Now |
|---|---|---|
| Cabin Row › Cabin Corridor | 4–8 bunks spread over the room's only zone (none placed) | a bunk and a locker in every cabin |
| Cubicles, Clinic Bays, Bay Ward, Bunk Bays, Bunk Comb, Holding Cells, Clean Rooms, Treatment Suites | the cell furniture found no floor | one or two per cell |
| Exhibit Hall › Sculpture Court | 3–5 cases spread to the edges, any angle | 6–8 (×room size) on a 2×2 lattice, mirrored, packed round the court, facing in |
| Exhibit Hall › Gallery | planters at uneven intervals | planters on a 3×3 lattice along the walls, mirrored |
| Observation Deck › Window Gallery | 2–4 scopes, benches at odd angles | 4–6 (×room size) scopes evenly along both long walls, a bench squarely behind each, planters in the corners |
| Hangar › Flight Deck | one 2×2 shuttle in a hall of 1,000+ tiles, crates at any angle | rows of parked shuttles (2–3 ×room size, 4×4 lattice, mirrored, 200+ tiles) down the middle, crates and trolleys square beside them |
| Pool | water in the floor's own cyan; the rim stretched to 2 m | glossy deep-blue water (*Water* swatch, `PoolWater`) in pools and jacuzzis; a thinner rim |

Seeds lay out differently from before: square facings no longer draw a random angle, and the
Centred placements choose differently.

### Direct doors

Most rooms used to meet through hallways. A direct door needs the two rooms moved side by side,
and the aligner gave up whenever both rooms had already been fitted to others. Now rooms
already fitted together are one group that moves as a block (`DirectRoomAligner`), so chains
and pairs of pairs fit. A moved group keeps a hallway's width (3 tiles) from every room except
the one it joins, so the hallways still to be routed have room to pass. The ready-made map
layouts' *Direct Door Chance* went from 0.2–0.3 to 0.45–0.55, and Linear, which had none, to 0.4.

**Direct by default.** Every ready-made layout's *Direct Door Chance* is now 1: rooms open into
each other as standard, and a hallway is left only where it does a job — a gate, a shortcut or
a one-way link (they always keep theirs), a link between rooms that aren't grid neighbours, and a
pair that can't be fitted (shapes whose doorways can't face each other within a cell's shift, or
a neighbour in the way; the build warning says which). Measured outside Unity on 600 generated
grid maps of about 20 rooms, with the real `DirectRoomAligner` and `CorridorRouter`, rectangle
and L-shaped rooms and two-cell halls:

| Direct Door Chance | Fitted direct doors | Fell back to a hallway | Hallways per map | Average hallway |
|---|---|---|---|---|
| 0.5 (before) | 8.4 | 0.6 | 12.4 of 20.7 links | 11.6 tiles |
| 1 (now) | 14.5 | 3.5 | 6.2 of 20.7 links | 17 tiles |

The hallways that are left are longer because they go round packed groups of rooms. Packing
can also wall in pockets of floor, and the one doorway picked per side may open into one: about 1
map in 25 (1 in 100 before) had a link no corridor reached. The builder now tries every free
doorway of both rooms (nearest first, up to 12 each) before giving up, which joined all of them;
layouts that routed before route exactly as they did. Letting groups shift further (1.5 cells)
fits more pairs (13% fall back) but brought unroutable links back at 2 cells, so the shift stays
at one cell. Next: give the remaining hallways something to do (sightlines, cover, a door to hold).

**Touch first.** Gates and one-way links between neighbours are direct too (their door stands in
the shared doorway), and so are the room generator's neighbours. The aligner fits every pair that
can touch, then holds the rest one tile further apart, then two, up to half a cell, joining them
with a straight run that keeps a wall to everything else. Rooms further apart than a cell may
close their whole distance. Only a pair no straight run can join is routed, now over the shortest
route from any doorway. The table above predates this.

### Next

- Many wall placements still use *Spread* along the walls. A lattice on *Edge* placements gives
  them an even rhythm, but cuts their candidates, so it is applied place by place (the gallery's
  planters, the deck's scopes) after a Room Lab check, not across the board.
- Faction dressings land in every room the faction holds, whatever the place: TECH production
  lines run through a hangar, VOID desks stand on an observation deck. Letting a place veto
  dressing that doesn't belong (or a dressing name the places it suits) would keep a place's
  identity in the strongest territory.
- A real hangar wants a shuttle that fills its pad: a placeholder built to stretch, or several
  sizes of ship.
- Not yet looked at in play; compiled, and the EditMode tests were run in a headless copy of the project.

## 16a. Prop sizes

A prop that comes in several sizes carries `PropSizeVariants` on its prefab, so a size is added once
and every room, set and dressing that places the prop gets it. The planner draws a size only for
placements that list such a prop. A size other than the listed one stands alone where a pile was
rolled, is not jittered, and is set back from a wall by its own depth. Two rules keep a size from
undoing why the prop is there: a *Cover* placement never gets a size lower than the listed one, and
a variant may ask for a minimum wall height (the large tree).

- Medium and large: crates, cardboard boxes (the listed prop is the small one).
- Small and large: park trees, bushes, rocks, barrels, shelves, pallet stacks, lockers, storage and
  filing cabinets (the listed prop is the middle one). Cabinet sizes carry their own loot table, so
  a bigger one is less often empty while the average over a level stays what it was.
- Tables, desks, benches and sofas, which groups are built round: a size states its **member shift**,
  and members standing off to a side (0.2 tiles or more) move out or in by it, so a chair keeps its
  distance from the edge. A size that would push a member off the footprint is not offered to that
  group, so long pieces turn up mostly alone, on wide footprints or with chairs only in front and behind.
- Containers and machines (`CargoContainer`, `ServerRack`, `FuelTank`, `Generator`). A size may state
  a **footprint** larger than its placement's (the long container, 3 x 1): the planner looks for such a
  spot over the chosen tiles that suits the placement and keeps the room whole, and otherwise puts
  down the listed prop. The sizing rules live in `PropSizing`.

**Wall clearance.** After a placement puts something on its tiles, `PropWallClearance` measures the
solid colliders of everything it put there and, where they reach into a wall beside those tiles (the
room's or an inner one), moves the whole lot off it. It draws nothing from the seed, and nothing
moves against open floor, so data needs no care about offsets near walls.

## 16b. Gap fill and office doors

Searchable furniture comes first in the gap fill: one or two lockers or cabinets per zone (*Each Zone*,
so every office and cubicle is looked at by itself) and a desk or two in wider bare floor. *Min Empty*
only looks within the piece's own zone, so furniture behind a wall no longer leaves a room blank.

Play-testing showed rooms dense in one corner and blank in the next (a drive core with shelves in
one corner, a study room with a few cover blocks, a morgue with one table). Two changes:

- **Gap fill.** `LevelBuildSettings` › `_gapDressing` (`Dressing/GapFillRoomDressing`) is planned
  last in every furnished room. Each of its pieces has **MinEmpty** set (`RoomPropPlacement.MinEmpty`):
  it only goes where no prop or pillar stands within that many tiles, so it fills the bare walls,
  corners and middles the rest of the furnishing left and never a busy part. Lockers and shelves on
  bare wall, lamps in bare corners, crates and barrels in bare floor. Any placement can use MinEmpty.
- **Better furnishing for four places.** Morgue: rows of cold-storage lockers along the walls,
  counters, lamps, a bin. School: bookcases along the walls, low walls with bushes beside them as
  planter dividers, lamps. Engine Room: tool lockers and counters on the walls, barrel clusters,
  lamps. Offices: desks with a chair each against the walls, filing-cabinet runs, plants and bins.
- **Office doors.** An office's own doorway gets an interactable door (the holder's door, else the
  level's) with `OfficeMazeStructureRule` › `_doorChance` (0.6), chosen from the doorway's place so no
  random draw moves. Gaps where a route crosses stay open. `PartitionEdge.HasDoor` carries it;
  `LevelGeometryBuilder.HangDoor` hangs it.

- **Deep wall props stay in their tile.** An AgainstWall prop used to sit a fixed 0.75 m off its
  tile's middle toward the wall, which put a 2.2 m bed's back 0.35 m through the inner wall of the
  next cell. The set-back is now capped by how far the prefab's colliders reach behind its origin
  (`PropDepth`), so it stops short of the wall.
- **Bedrooms.** Every bed placement in the Quarters place and its Twin Cabin layout, and in the
  Cabin Row's Cabin Corridor and Dormitory, is Required (at least one) and brings a **Nightstand**
  (new prop: a wooden cabinet with a lamp on top) beside its head, always.
- **Bushes are planters.** The Bush prop is a wooden planter box with a square bush on top (two
  shapes), a kept decorative plant. Tall grass and growth stay the concealment patches.
- **Structure is counted and weighted.** `LevelBuildSettings` › `_structureBudget`
  (`StructureBudget`) scores every room: a point per full-height wall piece (1), per building or hut
  (4), per pillar (0.75) and per low wall piece (0.5), the heaviest kind first. A room of 90+ tiles is
  built up when its score reaches its floor tiles ÷ 8. One short of that has structure added, at
  most twice, each time one option of the heaviest kind it has none of (walls, then buildings, then
  pillars, then half walls), else of the heaviest kind: so an open hall gets lanes or a divider
  wall to run along and fight round before pillars, and a walled one a pillar grid or low rows.
  Options: Three Lanes and Divider Wall (walls), Service Pavilions (buildings), Wide and Dense
  Pillar Grid, Low Rows and Low Three Lanes (half walls). The pick is drawn from a stream of its
  own, so no other draw in the room moves. Because the walls it adds shape the zones, the doorway
  arrival and the flow bands, the room's flow follows from them.
- **Fewer open rooms (tuning).** Rooms of 50+ tiles are now built up, at a point per 5 tiles, up to
  three additions; one-cell rooms roll 1.3× their size (`_roomSizeScale`) and the cell is 14 tiles
  (was 12). Measured headless over every place, three factions and six seeds: average floor seen
  from a spot went from 52% to about a third, the Control Room from 64% to about 40% (59 → ~105
  tiles). Halls that fill their cells grew with the cell. Every seeded room changes. Each addition
  is now tried on a copy and dropped if it would cut floor off from the doorways. `FloorSteps`
  (flow, furnishing routes, the Room Lab's reachability check) now also walks round a corner
  through a 45° wall's open half, as `StaysConnected` always did: the nook behind an angled corner
  read as cut off.
- **Columns count less, and line up.** A pillar scores 0.3 in the structure budget (was 0.75):
  a column hides one person and splits nothing, so a room of columns no longer passes for a walled
  one. Column grids (`GridPillarsStructureRule`) were set on a ship-wide grid, which rooms shifted to
  meet their neighbours left at any offset, unevenly spaced from the walls and holed by walkways;
  each room now picks the offset that centres the grid between its walls, then loses the fewest
  columns. Measured over every place: floor in view 35% → 32% (Commons 35 → 31%, Gym 26 → 23%),
  walls added 34 → 35 a room. Rooms with column grids lay out differently.
- **The budget judges areas, by sight.** A room is cut into areas about 8 tiles across, each
  judged by how far its floor sees along rows and columns standing (`SightlineMap`: full walls and
  columns stop sight, low walls are seen over) beside its share of points. A room short as a whole,
  or with an area seeing further than *Open Run* (8 tiles) or under half its points, is built up, up
  to 6 times. Each time every aimable option (`IFocusedStructureRule`: the new
  `CoverWallsStructureRule`) is tried at the shortest area and three others drawn at random; the
  copy that closes most of the shortfall is kept. Before, the budget only added the heaviest kind a
  room lacked, anywhere. Free-standing columns a full-height wall passes within a tile of are taken
  away (`RoomStructure.RemovePillarsBesideWalls`) before and after the budget, so it builds up where
  they went. A half wall now scores 0.35 (was 0.5). Measured over every place, three factions, six
  seeds: walls 35 -> 42 a room, half walls 18 -> 30, columns 13 -> 19, floor in view 32% -> 31%,
  the most exposed area of a room 35% -> 34%; small rooms (Shrine, Life Support) see a little more
  than before, having lost crowded columns with no floor left for walls. Level layout takes about
  twice as long (a Labyrinth map 0.8 -> 1.6 s headless). Tried and dropped: scoring by points alone
  (low rows win, the room stays seen across), and pruning beside low walls too (a casino lost
  nearly every column between its slot banks).
- **Props are checked against everything built.** `PropObstruction` samples each prop's solid
  colliders at their true turn and reports what they reach into: the room's walls (straight and
  slanted), inner and 45° walls, pillars, ledge guards, stairs and floors on another level. A
  headless run over every place, three factions and six seeds found 677 of 63,617 props doing so
  (ledge guards 266, inner walls 150, 45° walls 148, pillars 50, ledges and stairs 47).
  `PropWallClearance` now also keeps props off ledges (a guard's 0.2 m on its higher side, the
  edge of another level, stairs); the planner drops a placement or refiner move that still
  collides; half-tile planters stand out from their 45° wall by their depth. After: none collide,
  62 fewer props placed. The Room Lab reports any that do (`RoomSampleChecks`), and
  `RoomLabTests.NoFurnitureReachesIntoTheRoomsStructure` checks every place.

## 16c. Subrooms and raised floors

A room can be built of named subrooms. A subroom is a walled or low-walled block (a Pavilion structure rule) whose kind has a name and a `RoomFunction` that furnishes the inside; the room's own function, cover and faction props furnish the floor round it. `StructureSpace.Area` records the tiles it covers, which is what lets the overview label it, the Room Generator Inspector list it, and the HUD feed name it when the player walks in (`RoomStructure.SpaceAt`).

The kitchen is the first: `KitchenStations` stands two or three low (1.1 m) blocks in the middle (Cooking Area, Prep Area) and `KitchenColdStore` a walled Walk-in Fridge along the perimeter. The two layouts use them in place of Low Rows. The subroom functions have weight 0 so they are never rolled as rooms.

Elevation: the Mezzanine, Platform and Sunken Floor rules are now listed in about 45 room functions and layouts (a layout's own structure list replaces its function's, so each carries the rule). `PropZone.Raised` places a prop only on floor above the doorways' level; `GapFillRoomDressing` uses it for crates, shelves and a lamp on raised floor. Rooms without headroom or a level allowance still stay flat.

Storey floors: an Elevation rule's *Rise* lets a platform, island or sunken floor stand several levels from the floor round it in one tier (a mezzanine at level 3, a pit at -3). Its flights are long straight ones (`StairFlight.Rise`): a tile a level, each step standing a level over the one before it, so walking, sight and geometry still read a one-level flight on each tile. `RoomStructure.TryAddElevations` holds an area no further from its neighbours than its flights climb, and lays a long flight only over flat floor, so taking the areas back restores it. An inner tier keeps a tile further in per extra level, room for its longer flights. *Ladder Chance* adds a `LedgeLadder` up a ledge too tall to mantle, as far from the flights as it fits. Both are off by default, so the existing layouts and their seeds are unchanged.

The General Store's `StoreStockroom` builds a walled Stock Room (shelves, boxes, a pallet; weight 0) into the back wall.

Next: the same treatment room by room (morgue, study room, offices, engine room, bedrooms), each as a set of named subrooms.

## Roadmap

| Phase | What | Status |
|---|---|---|
| **1. Priorities steer generation** | Concealment scaled by priority; fight rooms keep the best-fitting of several structure and furnishing tries; the Room Lab shows the kept try | **Done in code, not yet compiled or run** |
| **2. Patterns for every function** | Each function gets its pattern's structure (table in section 2); a *Rows* rule for Aisles rooms; reality *Additions*; pillar prefabs stretched to size; the placeholder kit and its column pieces | **Done in code, not yet compiled or run** |
| **3. Anchors and furniture** | A `Required` anchor and a furniture list for each card, built from the placeholder kit (section 7); rules in *Furnishing rules* | **Done in code, not yet compiled or run** |
| **4. Ship side** | A Guest first class / Guest steerage / Crew dial (the section's side where the function allows it), scaling size, fill and prop counts, with each side's dressing (a service door in crew rooms); the Room Lab picks a section | **Done in code, not yet compiled or run** |
| **5. Concealment by routes, service doors** | *Near Route* and *Off Route* placement options measured from the walkways and route-marking props (the service door); concealment patches stand beside routes, VOID shadow pockets in dead ends | **Done in code, not yet compiled or run** |
| **6. Breach split by zone** | Each zone of a Breach or Rift room dressed by one faction (the breach takes the zones its doorways open into); the breaching faction's divider splits a room left in one piece; the Room Lab shows the sides | **Done in code, not yet compiled or run** |
| **7. Tuning** | Set the trait bands (`RoomTraitMeasure`) and *Priority Tries* from Room Lab runs of each card in each reality. The **Room Sweep** that gathers the runs is built (see *Tuning* below); the values wait on its first report | **Sweep done in code, not yet compiled or run; values not yet tuned** |
| **8. Agents in the room** | Enemies start on posts their faction favours (section 9), hold or patrol by post kind, each Breach faction on its own side; patrol loops over walkable floor; Room Lab *Posts* layer | **Done in code, not yet compiled or run** |
| **9. Territory depth** | The holder's design blends toward neutral with the room's map influence: core rooms purest, frontier rooms at 0.4 (section 10); Room Lab *Influence* | **Done in code, not yet compiled or run** |
| **10. Enemies learn their ground** | Each enemy learns hidden, vantage and tight places by walking and looking, with familiarity and danger, shares them with nearby kin, falls back to the best it knows and watches a known lane from its post (section 11) | **Done in code, not yet compiled or run** |
| **11. Layouts and set pieces** | Places in several arrangements (`RoomLayout`: shapes, cells, size, structure, set pieces) over the function's own props; prop groups, keyed *Near* placements, features that grow with the room and stretch, pieces for big rooms only; every generated place with two or three layouts (Casino, Library and Pool first); the function's Required anchor before the layout's pieces; placeholders cut to at most three primitives; gallery room per layout; Room Lab and Map Graph layout pins (section 12) | **Done in code, not yet compiled or run** |
| **12. Ship operations and authoring kit** | Power Distribution, Waste Reclamation, Fuel Depot, Coolant Plant, Maintenance Hub and Comms Array, each with three layouts; Engine Room, Life Support, Water Treatment and Processing Plant reworked to three or four; shared kits (`RoomPropSet`) round a machine keyed *Plant*; Waist and Comb shapes; 18 operations props; the placeholder palette and Prop Builder; New layout, Duplicate and Check in the Inspector (section 12) | **Done in code, not yet compiled or run** |
| **13. Buildings and towns** | `BuildingPlan` floor plans (hall, rooms, back room) as School, Hospital and Library Floor layouts and on a town's lots, each room its own zone and furnished by its own place; roofs, lights and a sky dome; the Town Square place; Room Lab *Spaces* (section 13) | **Done in code, not yet compiled or run** |
| **14. Composition and props in sets** | Three Lanes, Hub Ring and Pavilion structure rules on the big open layouts; pavilions as annex spaces furnished by their own place, the room's props kept round them; VOID, TECH and BIO dressings rewritten as sets (section 14) | **Done in code and compiled; not yet run in Unity** |
| **15. Room flow** | Doorways lead back, onward or level; each room's arrival, threshold and goal; the *Band* placement option, offerings in the goal, *Showcase* anchors seen on arrival, a foothold in fight rooms' thresholds, enemies past the threshold, the flank scored in fight rooms' tries; Room Lab *Flow* layer (section 15) | **Done in code and compiled; flow tests run in a console harness; not yet run in Unity** |
| **16. Order in the furnishing** | Quarter turns for everything but clutter; *Centred* selection; *Each Zone* counts and Office Maze offices as zones; retuned Exhibit Hall, Observation Deck, Hangar, Pool and the maze layouts; pool water; direct doors fitted in groups and more of them (section 16) | **Done in code and compiled; EditMode tests run headless; not yet looked at in play** |
| **17. Lessons from other games** | Arrival known while the structure rules run (stages face the way in, chevrons point at it); the first flight onto raised or sunken floor one seen from the way in; a plan of what else to take from other games (section 22) | **G1 done in code and compiled; its tests run headless; not yet run in Unity. G2–G7 open** |

### Tuning (Phase 7)

The bands that turn a room's scores into Low / Medium / High, and how many tries a fight room
gets, are set from what generation really builds, not guessed. The **Room Sweep** (Room Lab ›
*Sweep…*) builds the lab's recipe for every place but the landmarks, held by each faction, over
a run of seeds, and reports the results.

1. In the Room Lab pick *Type* Combat, tier 1, three doorways, no section, *Content*
   `StandardMapContentSettings`. Open *Sweep…*, set 10 seeds, *Run*, then *Copy report*.
2. Read the **By faction** table against each faction's priorities:
   - A trait a faction wants High should read High in most of its rooms, and one it wants
     Low should mostly read Low. Medium should sit between the two.
   - When every faction reads the same level, the band is in the wrong place. Move it to
     between those factions' medians (the raw-score column). For example, if BIO's median
     concealed share is 8% and VOID's 3%, the High band belongs at about 5%.
   - When a faction can't reach its level even on its best tries, the fix is in its assets
     (dressing counts, structure), not the bands.
3. **Priority Tries:** read the *Kept try* column. If the last try is often the one kept,
   more tries would still help. If try 0 is kept almost always, fewer tries cost nothing.
   Weigh it against level build time, since each try is another structure plan and furnishing.
4. The **By place** table and *Worst fits* name the cards that don't fit their faction. Open
   them in the Room Lab with that place, faction and seed.
5. Read the **Expressive range** (Smith & Whitehead's method: many rooms from the generator,
   plotted on two measures; `ExpressiveRange`, `RoomFlowReading`):
   - *Way round* and *Landmark seen* should be high in fight rooms. A low *Landmark seen*
     means the places' Showcase anchors find no tile in view (crowded rooms, tall dividers).
   - *Spread* is the share of the plot a faction's rooms reach. Under about 15% the faction
     builds one room over and over: widen its shapes, structure or dressing counts.
   - *How alike* compares two factions' plots. Above about 60% on the concealment × lane plot,
     their rooms play the same and only their pieces differ: push their priorities or dressing
     apart. The window draws the same plots for any two measures (*Across*, *Up*).
6. Repeat for the other fight types (Elite, Ambush, Breach) once Combat reads right.

The bands live in `RoomTraitMeasure` (code constants, because the Room Lab's checks and the
generation steering must agree). *Priority Tries* and *Refine Steps* live in `LevelBuildSettings`.
With the sweep, compare *Refine Steps* 0 against its default: more rooms should fit, and the
*Kept try* column should lean toward try 0, as the first try gets fitted instead of replaced.

### Seeing it in play

`Scenes/RoomGallery` builds every place instead of a map. The places come in quiet
rooms, with the realities and ship sections taken in turn; a place that lists several sides
is built once on each, side by side (section 3). Then each reality has a wing: Combat rooms
at influence 0.35 (frontier) and 0.525 (held, strength 0.7), then a core Combat, Stealth and
Breach room (section 10). Each room's placard in the HUD feed names its side, depth and fight
type, and the dev console's `/room` jumps between rooms. The scene's Prop Yard (outside the level, seen in the Scene
view) holds one of every placeholder column and prop.

## 16d. Diagonals

Rooms stay on the square grid, but a tile can carry a 45° wall corner to corner (`DiagonalWall`:
rising `/` or falling `\`, full height or low). Every piece starts and ends on tile corners, so
a run of tiles a diagonal step apart is one straight 45° wall, two runs make a chevron, and a run
meets the room's walls and other runs cleanly. Only 45°, one diagonal per tile.

- **Planning.** `RoomStructure.TryAddDiagonals` makes each tile Structure through `TryClaim`,
  so claims and the stairs rules hold unchanged; a low piece is seen over (`SightBlocking`, its
  top at floor + height) and is low cover; the structure budget counts pieces as walls or half
  walls.
- **Half-tiles.** The two triangles either side of the wall are floor (named by their normal,
  `DiagonalWall.NormalToward`). Each joins the two tiles it opens onto: reachability walks round
  the corner through it (`CanPassHalf`, so a diagonal may close a room's only side-to-side way
  through), and a line of sight that comes into the tile and leaves it through one half's two
  sides passes, over whatever prop stands in it (a line crossing the wall, or through one of the
  tile's corners, is stopped as before). A half holds one prop at most
  (`TryAddHalfProp`, its height kept for sight); a placement with *Half Tile* puts small props
  there, at the half's middle facing out of the wall (`PropHalves`; the Greenery kit's planters).
  Routes, flow and posts still read whole tiles.
- **Geometry.** A thin box along the tile's diagonal, a wall thickness longer so pieces close up;
  low ones in the low-cover material.
- **Shapes.** `RoomShapeKind` Octagon, Diamond and Pointed Ends are measured in tiles from a
  tile-centred middle, so every step of a slanted edge is one tile; with *Angled Walls* the
  outline turns those steps into 45° walls and skips curve smoothing (`RoomFootprint.SharpDiagonals`).
  Octagon, Diamond and Pointed Hall shapes are in the default shape list.
- **Rules.** *Angled Corner* cuts a corner off wall to wall with a gap (full height; *Angled
  Counter* at 1.1 m); *Chevron Cover* puts low Vs out in the room pointing at the arrival. Both are
  in the structure budget.
- **Props.** `PropFacing.Diagonal` turns a single-tile prop 45° off square; `AgainstDiagonal`
  stands one beside an angled wall facing straight out of it (the Greenery kit's planters).
- **Doorways in slanted walls.** An angled room (`SharpDiagonals`) also gets a socket on each
  one-tile step of a 45° wall (`DoorSocket.Slant`: the wall's diagonal way out). The doorway is
  set into the wall itself: the outline leaves out the two pieces either side of the step's
  midpoint (`RoomOutline`), an opening √2 tiles wide along the diagonal (`LevelDoorway.Ends`).
  `LevelDoorway.Middle`, `Facing` and `Width` place everything built at a doorway, square or
  slanted: the door, gate, shutter and puzzle door (`DoorwaySpot`, stretched across to the
  width), the sign, the lintel, the wall kit's frame and the culling portal. The corridor leaves
  on the diagonal: a throat of two staircase steps from the doorway's outside tile
  (`DoorSocket.Throat`), which may pass corner to corner by its own room but touches no other,
  then the route on from its end. The throat's staircase is walled by the corridor's two
  diagonals, which run on to the opening's two ends (`LevelWallPlan`), so the room's wall, the
  doorway and the corridor meet at two points. A corridor tile opens onto a room's tile only
  through a doorway (the throat's first tile also touches the room's next step). Direct links
  never use slanted sockets; without bend chamfers they go unused. Outlines open only at the
  room's doorways.
- **Slanted walls and props.** A curved or angled room's outline pieces off the tile edges are
  kept on its structure (`RoomStructure.SlantedWalls`); `PropWallClearance` pushes a prop that
  reaches into one straight off it, a half wall's thickness clear, as it does from straight walls.
- **Corridors.** With *Diagonal Corridor Steps* (`LevelBuildSettings`, needs bend chamfers),
  `CorridorCorners` cuts each routed bend into a staircase of tiles as long as the arms allow, up
  to that many steps back along each (the longest that fits: free tiles, touching the corridor
  only at its ends; never the doorway tile or the one before it), so the corridor turns in two
  45° bends. `CorridorBendWalls` (called from `LevelWallPlan`) finds each line of bend chamfers that line up (two or more bends,
  corner to corner, the risers between them cut the other way) and walls it as one straight
  diagonal through those chamfers; the notches it takes in are `Fills`, floored and ceiled with
  triangular slabs (`BoxMeshBuilder.AddPrism`). The corridor is 1.4 tiles wide across its
  diagonal; its tiles plan as before. Where a diagonal would turn half a tile along a straight
  wall before meeting it (the inner side of a cut bend), it runs on to meet it at 45° instead,
  the straight wall cut back and the notch floored.
- **Cut corners.** An Elevation rule's *Cut Corners* chance cuts a raised block's corners at 45°
  (a platform's two front corners, an island's four; blocks under 4 by 2 tiles stay square, and
  never a corner in front of a doorway or beside another cut). The corner tile leaves the area and
  becomes a sheer `GroundCorner`: solid, on the floor's level, its half toward the platform a
  triangular slab up to it, with the stronger guard of the two ledges meeting there across the
  diagonal (`ElevatedArea.GuardAcross`; sight reads it as high as the guard). No flight stands on it.
  The Stage and Island rules cut half the time.
- **Floor stripes** (`FloorStripeBuilder`, *Floor Stripes* in `LevelBuildSettings`): a glowing
  guide line down each corridor through the midpoints between its tiles, so square bends are cut
  on the diagonal and a diagonal run is one 45° line; and a stripe on the higher floor along every
  open drop, across a cut corner's diagonal too. Thin boxes with no collider, in a tinted,
  emissive copy of the stripe material (`GlowingPart`, shared with door signs and the overview).
- **Drawing.** The blueprint (level map and Room Lab plan) draws diagonal walls as lines and cut
  corners as their raised half, not as solid tiles; the Lab's elevation layer draws a cut corner's
  ledge along its diagonal.

## 17. Sight (phases 0–5 of the better-sightline plan)

Every reading of sight in a room goes through one rule and, where it needs more than a single
line, one structure. Before, the runs along rows and columns, the line from the way in and the
posts each had their own idea of what blocks sight, and they disagreed over low walls.

| Piece | Does | Used by |
|---|---|---|
| `SightBlocking` | What stops sight at an eye height (standing 1.6 m by default, crouching 0.85 m): the room's walls and pillars, props, inner walls and the floor's own levels that reach the line (§18, *Sight and cover*). `CanSee(from, to)` traces one line between two tiles' middles | Everything below |
| `SightlineMap` | The open run along each row and column, kept current as props go down. Cheap: used while furnishing | Cover selection, lanes, walls, posts, the Lab |
| `ArrivalSight` | What is seen from the way in: `CanSee` from the arrival to each tile | Showcase, `RoomFlowReading` (Revealed), the sweep |
| `RoomVisibility` | Who sees whom, in every direction: a bit matrix over the open tiles. `Area(tile)` (tiles seen), `Reach(tile)` (farthest seen), `Refresh(rect)` after props change | `RoomSightReading` |
| `RoomSightReading` | Exposure, Enclosed and Sightline for a room | The Room Sweep |

- **Lines.** A line is clear when it crosses only open floor and no tall inner wall. It passes
  through a corner where either way round is open (grazing a pillar), not between two taken
  tiles. Between open tiles a line reads the same from either end; a taken tile is seen but
  sees nothing. Sight beyond 32 tiles doesn't count.
- **Low things.** Inner walls and props lower than the eye (seat rows, low dividers, counters,
  crates) are looked over standing: they cover a body and stop movement but not sight. A prop's
  height is the top of its solid colliders (`PropHeights`); one of unknown height blocks.
- **Readings.** *Exposure*: the share of the open floor a typical tile sees (a hall read at a
  glance is near 100%). *Enclosed*: the share of open tiles that see a quarter of the floor or
  less (pockets and corners). *Sightline*: the longest line in any direction, in tiles.
- **Cost.** A `RoomVisibility` tests about n²/2 lines for a room of n open tiles (a 400-tile hall
  is 80,000 short walks), and `Refresh` tests every pair against the changed rectangle but walks only
  those that touch it. It is not built while furnishing; only the sweep builds it.

### Switching readers over (`LevelBuildSettings` › *Isovist For*)

Each reader that could use the new readings has its own switch (`IsovistUse`), all off by
default, so a sweep can be run with any mix and compared:

| Switch | Reads | In the isovist version |
|---|---|---|
| **Traits** | `RoomTraitMeasure`: how narrow the room is and its longest lane (they set no level; the three traits read the same either way) | Narrow = the share of open floor that sees a quarter of the room or less (`RoomSightReading.EnclosedShare`). Lane = the longest line of sight at any angle, counted in tiles as a row's run is (middle to middle, plus one), with cover beside it away from its ends. The Lab's *lane* highlight is the box the line runs through |
| **Posts** | `RoomPostMap` | Choke = a tile that sees a quarter of the room or less. Overwatch = a tile whose longest line is 6 tiles or more, with cover beside it |
| **Cover** | `PropSelection.Cover` | The tile with the longest line of sight, not the longest run |

- **Traits** also steers generation: the structure and furnishing tries and the refiner all
  measure through it, so a faction's rooms are built to the same reading the Lab checks.
- The Lab's *Sight* layer and tile readout follow whichever reading is on (any switch ticked): with
  none, the run along the row and column; with one, how far the tile sees in any direction and how
  many tiles. The *Posts* layer paints whichever reading Posts uses.
- The bands are the same numbers either way (a lane of 6 / 9 tiles, 15% / 35% narrow floor), set
  for rows and columns. A diagonal makes lanes longer and *enclosed* is not *narrow*, so expect
  readings to move: retune from the sweep before leaving it on.
- Cost: `RoomVisibility` is built when first asked and then walked again only where props
  change; with Traits or Cover on, a furnishing builds one per try. Expect rooms to plan slower.

### Choosing

The new readings sit beside the old ones because the bands are first guesses and the factions'
priorities were never tuned against a sweep. To decide which to leave on:
0. Sweep with *Isovist For* › Traits **off**, so generation steers by rows and columns; the report
   then reads the same finished rooms both ways. Its section *Rows and columns against every
   direction* gives each faction's levels, raw scores, cover, fit and mean miss under each reading,
   and a *Separation* score per trait (how far apart the factions' medians are against how widely
   each faction's own rooms spread). A higher score means the reading tells the factions apart better.
1. Run the sweep (*Sweep…* in the Room Lab) and *Copy report*. The *By place* table now has
   *Exposure %*, *Enclosed %* and *Sightline* beside *Concealed*, *Narrow* and *Lane*; the
   expressive range can plot any of them (*Across*, *Up*).
2. Compare factions on both: do BIO, VOID and TECH separate more on exposure and sightline than
   on narrow floor and lane? A reading that separates them is the better measure for that trait.
3. If so, switch the readers on (*Isovist For*), run the sweep again, and retune the bands
   (`RoomTraitMeasure`) from that report. The traits' interface (`RoomTrait`, the priorities,
   `RoomTraitFit.Gap`) is the same either way.

## 18. Elevation (phases 0–8)

A room's floor can stand a level up or down from the floor its doorways open onto: level 0 is the
doorways' level, and each level is one step of 1 m (`RoomElevation.StepHeight`), under a standing
eye, so the edge of a platform doesn't hide someone standing below it, but over a crouching one, so
it hides someone crouched against it. Any number of levels up or down can be used (the build's
range decides, below); neighbouring floor is never more than one level apart, so height is always
climbed a level at a time, and a taller feature is built in tiers (phase 7).

**The model (`RoomStructure`).** Every tile has a level. A flight of stairs (`StairFlight`) takes one
tile at the lower level and climbs one level toward its *Up* side: it is walked onto from its foot
(behind it, same level) and leads to its head (ahead, one level up); its sides are closed. Every
edge between two tiles is then one of:

| Edge | What it is | Walk (`CanStep`) | Drop (`CanDropDown`) |
|---|---|---|---|
| flat | same level | both ways | — |
| stairs | along a flight | both ways | — |
| ledge (`IsLedge`) | a change of level with no flight | no | down only, unless the area is railed |

"Reachable" (`StaysConnected`, and so every `TryClaim`) means reachable both ways, so it never counts
a drop: every raised or sunken area needs its stairs. `TryAddElevations` adds a set of
`ElevatedArea`s together, or none of them, only if each level is one the room's floor allows (`AllowsFloor`:
in its range, with 2 m of `Headroom` under its ceiling), the tiles are
flat free floor with none of it in front of a doorway (so everyone arrives on level 0), no tile ends
up two levels from a neighbour, each flight climbs one level onto or off its own area with both
landings free, no wall across it and clear of a doorway's front and the centre spot, and the room
stays whole. Routes and the centre spot may be raised or sunk (a court sunk round its centrepiece):
the stairs carry a route on, and each rule decides whether to. Stairs are tagged `Stairs` and their
landings `Landing`: nothing is built on either, and a prop never straddles a ledge.

**Features (`ElevationStructureRule`).** *Platform* raises a block with its back to the room's wall,
its flights on its open sides facing into the room; *Sunken Floor* sinks a block with floor all
round it, its flights just inside its rim, and with *Bridge* a strip of floor level with the room
across its middle, splitting it in two (each half gets a flight, which may climb onto the bridge).
*Mound* and *Crater* are round (*Radius* 1 is a plus, 2 a round blob) and slope on every side
instead of having stairs: a slope (`StairFlight.Slope`) wherever the edge runs straight, a solid
corner piece (`GroundCorner`, tagged `Structure`) where two slopes meet, so there is no bare ledge
anywhere round them. A mound's slopes stand on the floor round its top; a crater's just inside its
rim, climbing out. Slopes side by side climbing the same way are one bank: walked across as well as
up (`CanStep`), still not entered from the floor at their ends. All four keep off routes, doorway
fronts and the centre.

A Platform or Sunken Floor with no space at its drawn size is tried smaller, up to four tiles
shorter and two shallower, down to two tiles each way. Nothing is raised or sunk inside a building
or hut, or on the floor a chamfered or curved wall cuts off.

**Elevation budget (`ElevationBudget`).** *Level Build Settings* › *Elevation Budget* tops up a room
whose own rules left it mostly flat. After the structure and its budget, a room that takes levels,
has 36 floor tiles or more and under 18% of its floor off level 0 gets options added (9 rooms in
10): nearly always a *Raised Section*, now and then a *Platform* or *Sunken Floor*, by weight, up
to six tries. A feature is kept only if the room's required pieces (its
offerings, the required placements of its function and side) still fit as well as without it
(`RoomAnchorFit`). So a place's own rules say what suits it, and the budget makes sure there is a
second level at all.

**Raised section (`RaisedSectionStructureRule`).** The room is laid out as usual and then one part
of it is lifted a level: a half along one wall, or a corner (half the time each). Its walls and
pillars stay where they are and rise with it, and props are furnished on top afterwards; cut-off
floor rises too. Flights go wherever a route crosses the step, one at least to every piece inner
walls split the part into, and then one per five tiles of step; 6 in 10 are railed. Parts clear of
every doorway are tried first, then ones that keep a landing (three tiles) round a doorway. A part
that would cut a hut or building, cross a doorway in an inner wall, or take floor already raised or
sunk is passed over. Put it last in a structure list: terraces, by contrast, go first and what
follows is built on their lanes.

**What the levels are modelled on** (web search, November 2026; read as summaries):

| Real or designed interior | What it suggests | Here |
|---|---|---|
| [Royal Promenade](https://www.fisherdachs.com/portfolio/royal-caribbean-international-voyager-of-the-seas-royal-promenade/): a four-deck indoor street ending in atria | Public streets are overlooked from above | Promenade › Arcade: Gallery |
| Cruise theatres and [dining rooms on two levels](https://www.cruisemapper.com/deckplans/Carnival-Dream-680/deck03-1728) | Dining and shows step up in tiers | Food Court › Cafeteria: Raised Walks; Observation Deck › Window Gallery: Split Level |
| [Stanford torus](https://en.wikipedia.org/wiki/Stanford_torus): housing terraced up the hull, shops and plant below the central plain | A colony ship uses height everywhere, and sinks its services | The budget on every kind of place; sunken floors in it |
| [Split-level restaurant](https://designclarity.net/?p=12915): levels zone a large floor | Zones by level, not only by walls | Pool › Spa Terrace: Platform; Observation Deck › Star Lounge, Exhibit Hall › Sculpture Court: Sunken Floor |
| [Engine rooms](https://blog.martide.com/the-engine-room-on-a-cargo-ship/): platforms and catwalks round the machinery | Working spaces have galleries | Engine rooms' and plants' mezzanines |
| Bridges and command spaces | The command position stands on a dais | Bridge › Command Deck, Flight and Horseshoe Bridge: Platform |
| [Gears of War map theory](https://udn.epicgames.com/Three/GearsMultiplayerMapTheory.html): high ground is strong and needs a trade-off | Few, readable levels with more than one way up | One level up or down, features capped at a quarter of the floor each |

**Terraces (`TerracesStructureRule`, `TerraceLayout`).** Lanes running wall to wall, side by side,
each with a level and a width weight: *Split Level* 1-0, *Raised Walks* 1-0-1, *Raised Middle*
0-1-0, *Sunken Court* 0 -1 0; any profile whose neighbours differ by one level at most. *Direction*
runs them along the room's length (side by side across it), across it, or either. The doorways
decide how it sits: every doorway must open onto level 0, so the profile is shifted a level up or
down when that is what fits (Raised Walks with doors onto the walks becomes a sunken court, the
walks level with the doors), and turned when Direction allows. Floor just in front of a doorway in
another lane stays level with the doorway, as a landing, with a flight on where the route steps off
it. Flights go wherever a route from a doorway crosses a ledge, then evenly, one per *Stair Spacing*
tiles of ledge (at least one per ledge, three tiles apart at least), counted on each piece of ledge
a landing or a bridge leaves. *Railed* puts railings along the rest; without, the ledges can be
dropped off. *Bridges* lays that many strips of floor, level with the room, straight across each
sunken lane that has floor on both sides (a court between two walks), spread evenly along it. A room no shift or turn fits, or too narrow for its
lanes (two tiles each at least), stays flat. Where no shift or turn puts every doorway on level 0,
a doorway may fall in a lane one level off: the floor in front of it stays level with it, as a
landing. (A profile with *Shift To Doorways* off takes no landings.) Put it first in a layout's structure: pillars and walls
after it stand on its levels.

**Built (`ElevationGeometryBuilder`).** Each tile's floor slab reaches down to the lowest floor beside
it, so a raised floor shows its face and a sunken one its sides; with a level below 0 allowed, the
outer walls reach a metre below the floor too. Each flight gets the settings' *Stairs Prefab* (a
plain ramp without one) and each railed ledge the *Railing Prefab* on its higher side. A slope is
a ramp of ground the full width of its tile, so a bank of them reads as one, and a corner piece a
narrower ramp along the tile's diagonal (all in the *Slopes* part, floor material). Pillars stand
on the lowest floor round them and still reach the ceiling; an inner wall on a ledge stands from the
lower floor. Props, enemies, patrol points, keys, terminals and the centrepiece go on their tile's
floor (`LevelLayout.TileToFloor`, `FloorHeight`). Enemies get a one-way NavMesh link down every open
run of ledge (`DropLinkPlanner`, sharing `EdgeRuns` with the vault links over low walls); the
NavMesh's own step (0.75 m) never climbs a 1 m ledge, and a flight's 18° slope is well under its 45°.

**Layers: floor and decks.** A room has two kinds of level. Its **floor** is the ground you walk:
every tile has a level, neighbours are never more than one apart, and a flight of stairs climbs one
level per tile; one level (1 m) is a half wall, low cover you hide behind crouched and see over
standing, and the most the player can mantle (*Mantle Max Height* 1.5 m, counted from the ground
they last stood on, so a jump doesn't add to it), so a door-high wall (two levels) or a railed
ledge (1 m of floor and 1 m of railing) can't be climbed and sends you to the stairs. Its
**decks** stand over the floor as a layer of their own (`AllowsDeck`): today the overpasses, next
balconies, galleries and upper decks overlooking a hall, reached by connectors that climb several
levels in one place (a spiral staircase or a lift from floor 0 straight to a deck at 2 or higher).
Decks keep only to the ceiling, not to the floor's range, so a tall luxury interior can stack
several of them while its floor stays within a level of its doorways.

**The range.** `LevelBuildSettings` › *Elevation* › *Lowest Level* and *Highest Level* (-1 and 1 in
the default settings) say which levels rooms' floors may use; both 0 keeps every room flat. They are design
choices, not code limits: the code stores and offers -8 to 8 (`RoomElevation.Lowest`, `Highest`),
the walls reach down to the lowest level, and a level also needs its headroom under the room's own
ceiling, so a tall room can take more tiers than a low one. The Room Generator scene narrows the
range for its one room. Walking code
(flow steps, routes, prop spacing and clearance, the Room Lab's reachability check) goes through
`CanStep`, which in a flat room is just "no wall between", so a room with no elevation rule
generates exactly as before.

**Tiers (phase 7).** The features and terrace profiles are concepts, not fixed heights: each can
be built several levels deep, a tier per level, every tier a smaller copy standing on the one
before and reached from it, so one asset reads the same at one level or at four.

- `ElevationStructureRule` › *Tiers* (default 1–1): a stepped stage (each platform tier two tiles in
  from the front of the one below, one from its ends, its flights standing on the tier below), a
  stepped pit (each sunken tier two tiles in all round), a terraced hill (each mound tier a ring of
  ground two tiles wide round the one above, its slopes rising from that ring) or a crater ringed
  by ledges (each tier a hollow two tiles inside the last). A range draws the count per feature
  (a fixed count draws nothing); the most of it that the room's levels and ceiling allow and the
  feature's size fits is built (`BlockElevationBuilder`, `RoundElevationBuilder`). A bridged sunken
  floor keeps one tier.
- `TerracesStructureRule` › *Tiers* (default 1–1) and *Tier Weight*: each level step of the profile
  becomes that many, with a lane per level between, of Tier Weight against the profile's own
  weights: Raised Walks 1-0-1 at two tiers is 2-1-0-1-2, a Sunken Court 0 -1 -2 -1 0, a Split Level
  2-1-0. The most tiers from Max down to Min that the room's levels, ceiling and width take are
  used. The shift that puts the doorways on level 0 is worked out from the profile (any lane can be
  the doorways' one), not limited to a level up or down. Floor kept level in front of a doorway
  spills two tiles into the next lane, so a lane next to the doorways' lane wants to be wide enough
  that the one beyond it isn't two levels from that landing; a profile that can't is laid with
  fewer tiers. A bridged court keeps one tier.
- One tier is the feature as it always was, with the same random draws, so existing layouts and
  seeds are unchanged; tiers only appear where an asset asks for them and the build's range allows.

**Seeing it.** The Room Lab's *Elevation* layer paints raised floor orange and sunken floor blue,
a stronger shade for each level further from the doorways',
stairs yellow with an arrow climbing, open ledges white and railed ones grey; the readout gives a
tile's level and which way its stairs climb. The gallery's Prop Yard has the Stairs piece.

**Sight and cover (phase 4).** Every reading of sight (`SightBlocking`, §17) traces its line from
an eye over its tile's floor to an eye over the other tile's, and anything along the way that
reaches the line stops it: a pillar or the room's wall always, a prop as tall as the top of its
solid colliders (`PropHeights`, recorded on its tiles by the prop planner, `RoomStructure.PropHeightAt`),
an inner wall as tall as it is built, the face of raised floor, the rim of a sunken one, and a mound's
or crater's corner pieces as high as the ground they climb to. Stairs count as halfway up. So:

| | Standing (1.6 m) | Crouching (0.85 m) |
|---|---|---|
| a bench, table or bed (under 0.85 m) | seen over | seen over |
| a counter, crate, rock, low wall (0.85–1.6 m) | seen over | hidden behind |
| a locker, shelf, tree, shopfront | hidden behind | hidden behind |
| a ledge (1 m) | seen over | hidden behind |

The crouching height is where enemies look for a crouched player's head (a 1 m body, its head
0.15 m below the top), so what the plan reads as hiding someone is what hides them in play. A prop
with no solid collider stops no line in play, so it is seen through. Up on a platform an eye sees
over furniture that hides someone below it; crouched on a sunken floor, its rim hides you.

Who reads which eye: the traits, posts, the arrival's view and the Room Sweep read standing (where a
fight is seen from); cover placement (`PropSelection.Cover`, and a barrier's *Across Sightline*
facing) reads crouching, so cover goes where someone crouched has nothing to hide behind, and a
crate still breaks a firing lane for it. Cover beside a tile (`RoomCover.Shelters`, shared by the
trait measure's covered lanes and the post map's firing positions) is a pillar or prop on the next
tile, or ground rising a level above it with no stairs between: a ledge is cover for the floor
below it. The post map's inner walls still count on top.

**High ground.** A tile at the edge of raised floor, where a ledge drops to the floor below
(`RoomCover.OverlooksLowerFloor`), is `RoomPostKinds.HighGround`, and counts as a firing position for
*Overwatch* with no cover beside it. A faction's *Posts* › *High Ground* weighs it (1 = no
preference, the default), so enemies of a faction that likes overwatch already take the edges of
platforms and the rims of sunken courts.

**Overpasses (phase 5).** An `Overpass` is a deck in the air: a straight run of tiles at its level,
with the floor under each still at its own level and still walked (`CanStep` never sees the deck),
so a tile has two layers only there. A deck can stand at any level the room allows with its
headroom, over any floor at least two levels below it (between walks at 1 over a lane at 0, between
tier-2 walks at 2 over a lane at 1 or 0…). `RoomStructure.TryAddOverpass` lays one if:

- the deck is at least `OverpassClearance` (2) levels over every tile under it, so 1.8 m is clear
  under its 0.2 m slab (`DeckThickness`): enough for an enemy (1.5 m) and a crouching player, not a
  standing one, as the owner chose over taller decks;
- the room's walls stand `DeckHeadroom` (2 m) above the deck;
- the floor under it is free, not a doorway's front or the centre spot, and under no other deck;
- each end has a flight on floor a level below the deck, its landing behind it on the same level,
  clear of a doorway's front and the centre;
- the room stays whole with the flights' tiles taken, so the deck is never the only way across.

The flights' tiles become solid (`Structure`; nobody walks the floor under a flight), their
landings `Landing`, and the floor under the deck `Overpass`, which is in `Taken` and `KeepClear`:
walked under, but no prop, pillar or other feature goes there. `OverpassStructureRule` finds every
straight run across lower floor between two tiles a level below a deck, for each deck level
allowed, highest first, and lays `_count` of them nearest the room's middle, three tiles apart
along the lane. After Raised Walks (1-0-1) that is a deck at 2 over the middle lane; after a Sunken
Court (0 -1 0) a deck at 1 over the court. Built in the *Decks* part (floor material), with the
settings' stairs on each flight and a railing along both sides of the deck; the terrace railing is
left open where a flight climbs onto it. The runtime NavMesh's agent height is 1.6 m
(`NavMeshAreas`), so it runs both on the deck and under it.

For sight (`SightBlocking`) a deck is a slab from 1.8 to 2 m above the floor under it: a standing
eye below passes under it, an eye on the walks passes over it, and a line from the walks down onto
the floor under it is stopped. Its flights stand as high as the deck.

**Enemies crouching.** In play, an enemy that can crouch (`EnemyData.CanCrouch`, on by default)
ducks at a low cover spot it holds (`EnemyTactics.ShouldCrouch`): between bursts when fighting from
it, the whole time when it is there to hide. It stands to fire and to move off. Crouching squashes
its parts to 0.6 of their height toward its feet (`EnemyPosture`), so its hitboxes drop behind the
cover with it. Other enemies' sight of it aims that much lower (`EnemySenses`). Its own eyes stay
up, so it peeks over the top. *Hide* cover now takes low spots too, for enemies that crouch,
scored a little below high ones.

**Decks in play (phase 6).** Where someone stands is a `StandSpot`: a tile, and whether it is on the
deck over that tile (`LevelLayout.SpotToFloor` gives the point). `RoomEnemyPlanner` adds every deck
tile past the threshold, on the right side of a Breach split, to the tiles an enemy may start on,
after the floor, each worth what its faction gives `RoomEnemyPlanner.DeckKinds` (high ground and
overwatch). A faction that holds either stands guard up there. Each side's patrol loop gets a stop
on the middle of every deck whose two flights' landings are on its side, after the stop nearest its
first flight: the patroller climbs on there and comes down whichever way its next stop is nearer.
A room with no deck adds nothing and draws exactly as before. Each deck flight has a sloped rail
along both sides, in the *Railings* part. The Room Lab frames deck spawns in violet and the
readout says when an enemy starts on the overpass above a tile.

**Raised entrances (phase 8, joining rooms at different heights).** Level 0 is still the room's
own floor and most doorways open onto it, but a doorway may now open onto raised floor, with the
corridor beyond climbing to meet it, so two rooms can join at different heights and not only at
their floors.

- *How far a doorway may rise* (`CorridorClimbs`, before any room's structure is planned): a
  corridor climbs a level per flight (`CorridorSteps`), and a flight stands only on a straight run
  (the tiles before and after it in line), never on the corridor's first or last tile (each
  doorway keeps a flat tile in front of it, where its door stands). So a corridor of 5 tiles in a
  straight line climbs 3 levels at most, one with a bend fewer, and rooms that touch (one tile
  between them) none. A corridor that crosses another, a slanted doorway's and a stairwell's entry
  (which stays on its deck's floor) climb nothing at that end. Rooms are planned one after another:
  the first end planned may rise as far as its corridor climbs, the second as far as that from the
  first, so the two ends are never further apart than the corridor can climb.
- *In the room* (`RaisableEntrance`, `RoomStructure.AllowRaisedEntrance`, `TryRaiseEntrance`): only
  a feature built for it may take the floor in front of a raisable doorway (`TryRaiseEntrance`); every
  other rule and the elevation budget keep a doorway's front on level 0 exactly as before. The
  doorway's tile is raised with the floor round it, no higher than its corridor climbs, never sunk;
  a flight keeps two steps off the doorway's tile, so it arrives on a flat landing. Everything else
  `TryAddElevations` holds a room to still holds: every tile reachable both ways from every doorway.
- *The rule* (`ElevationStructureRule` › *At Doorway*, Platform only): the platform is centred on a
  raisable doorway, its back row on that doorway's wall, so the doorway opens onto its top tier
  (as many tiers as the block's size reaches the doorway with, capped by the corridor's climb). It may
  cover the route from the doorway and the floor in front of it; its flights may stand on them, off
  the doorway's landing. `EntranceLandingElevationStructureRule` (a railed Perch, 3–4 deep, 4–6
  long, 1–2 tiers) is listed first in Centrum, Terrace Dining, Catwalk Hall and Mezzanine Stacks. The
  Room Lab and the Room Generator build a room without corridors, so it never rises there.
- *The doorway* (`LevelDoorway.Level`) takes the level of the floor just inside it once its room is
  planned; then each corridor with an end off the floor is laid between its ends' levels, its
  flights as near the higher doorway as they fit (`LevelLayout.SetCorridorSteps`). `FloorHeight`,
  `TileToFloor` and `DoorwayMiddle` (doors, gates, shutters, signs, culling portals) read the
  doorway's and the corridor's levels.
- *Built*: a corridor tile's slab is solid from under its deck's floor to its own; each flight gets
  the stairs prefab or a ramp the tile's full width (`FlightGeometry`, shared with stairwells); its
  walls and ceiling stand over its floor, with a wall closing each step of its ceiling; the lintel
  over a doorway closes the gap between the room's ceiling and the corridor's whichever is lower
  (so a corridor taller than a low room no longer shows the void over that room's ceiling, nor its
  sign hangs above it); guide stripes run along each level stretch, the flights left bare. The
  NavMesh is baked from the geometry, so enemies walk the flights like any stairs.

**Not yet.** A feature standing on floor an earlier rule already raised or sank (a platform on a
raised walk, a mound in a sunken court: today every feature starts from level 0), props on a deck,
a deck joining two platforms at level 2, the room planner
choosing crouch spots for enemies, doorways onto sunken floor or onto a gallery deck several
levels up (reached by a multi-level connector), and a tall room spanning two decks with a doorway
onto each; see `TASKS.md` › Elevation, next phases, and › Doorways on other levels.

## 19. Overgrowth

A faction's design can overgrow the floor of the rooms it holds (`FactionDesign` › *Overgrowth*, an
`OvergrowthProfile`; BIO's is `BioOvergrowthProfile`). The growth is a thin layer on top of the
floor, at most 0.4 m (`OvergrowthProfile.HighestAllowed`), never a floor level: the tile grid,
its levels, stairs, reachability and sight are untouched, and it is planned after them.

**Which rooms** (`OvergrowthSource`): the holder's profile, at the room's design strength (thinner on
the frontier of its territory). A Breach room whose holder grows nothing is overgrown by the faction
breaching it, on its own side when the room is split (`BreachSplit`); a holder that grows keeps to its
side the same way. Open floor built as a world with an *Outdoor Ground* of its own (a room out in
it, or a pocket of it) is covered by that ground instead (§23). The Room Generator can fix one
profile, or none.

**What stays bare** (`OvergrowthGround`): the floor in front of each doorway, stairs, slopes and their
landings, both sides of every ledge and inner wall, the floor under a deck, solid furniture and
pillars, the centre spot, the floor beside low cover, the tiles a curved or chamfered wall cuts, and
(optionally) the walkways. The room's own walls are not on the list: growth piles up against them.
So the growth can never make a ramp onto a platform or over a railing, bury cover, or step the
floor at a doorway. Furniture has to be known first, so `RoomPopulator.FurnishRooms` plans every
room's props before the geometry is built and places them after.

**The height field** (`OvergrowthPlanner`, `OvergrowthField`): a grid of samples about 0.5 m apart
(six to a 3 m tile), each a height above its own tile's floor. In four steps:
1. *Pin*: a sample touching any of the room's tiles that stays bare is held at 0, so two tiles on
   different levels never share a raised sample.
2. *Reach*: how far the growth has spread to each sample, 1 at the heart of a few patches where it
   broke through (`_patches`, `_patchRadius`) and, by `_wallPile`, along the walls (a distance field
   from the walls).
3. *Shape*: the reach, broken up by fractal noise with domain warping (`OvergrowthNoise`: broad
   lumps with finer ones on them, the sample point pushed about by two more noises so the shapes
   wind and creep), has to pass a threshold set by `_coverage`; past it the height feathers in and
   rolls in lumps.
4. *Slope*: `GridSlopeLimit` (`Scripts/Algorithms/Grids`) lowers every sample until none stands more than tan(`_maxSlope`) × the
   spacing above a neighbour (×√2 diagonally): a chamfer distance transform, forward and back sweeps
   until nothing changes. It only ever lowers, so the pinned zeros pull the growth around them down
   into even banks; that's what guarantees the growth is walkable. The same pass started from 0 at
   the walls and infinity elsewhere gives step 2 its distance to the walls.

Each room draws from its own layer of the level's `overgrowth` seed, so the growth never moves any
other random roll, and a room without it builds exactly as before.

**Built** (`OvergrowthMeshBuilder`, called by `LevelGeometryBuilder`): each overgrown tile a grid of
quads on its own floor, lifted 2 cm so it never flickers against the floor where it thins out, normals
from the field so tiles join without a seam; one mesh per material, with a MeshCollider, in the
NavMesh. **What stands on it**: `LevelLayout.GroundHeight` is the floor plus the growth; props,
spawn tiles and the room's centre stand on it. Solid props are on bare floor and keep their height;
decorations sit on the growth.

**Not yet**: a Room Lab layer, decor scattered by the growth's density, a blended ground shader,
growth on decks; see `TASKS.md` › Elevation, next phases.

## 20. Map director

The pacing director (`Scripts/Director`) paces a play session the way Left 4 Dead's does:
build-up, peak, fade, calm. It works on a level that is already built. The map director
(`Scripts/Level/Direction`) is its counterpart at generation time: it reads the map graph before
any room is placed, gives every room a **beat** (`RoomBeat`), and the rest of the generator builds
each room for its beat. It adds no pass of its own over the built level; each system reads the
room's beat where it already makes its decision, so nothing is built twice.

**Where the idea comes from.**
- *Left 4 Dead* (Valve; Mike Booth, "The AI Systems of Left 4 Dead", 2009): the director's goal is
  dramatic pacing, a cycle of build-up, peak and relax, read from the player's stress. Left 4 Dead
  2 lets it change the map too (it opens or closes alternate routes). The runtime director here
  already does the cycle; the map director gives the map itself the same shape.
- *Sonancia* (Lopes, Liapis, Yannakakis, AIIDE 2015): a designer draws a tension curve over a
  level's rooms, and the generator searches for rooms whose tension follows it. Its tension model
  comes from Left 4 Dead's. Our graph already carries such a curve (each room's intensity, rising to
  a breather before the boss), so the director reads beats off it rather than searching.
- *Mission graph, then space* (Joris Dormans; *Unexplored*'s cyclic generation): decide what
  happens in each room first, then build the space to serve it. The map graph is the mission; the
  beats are what each part of it is for.
- *Gears of War* "combat bowls": open arenas joined by tight passages, so the rhythm of compression
  and release is in the space itself. Here a peak is built bigger, and the relief after it tighter.
- *Dead Cells* (Motion Twin, Sébastien Bénard): designers lay down the constraints and the level's
  overall design first, then let the algorithm loose "in the most restrained way possible". Each beat is a
  small set of constraints on systems that already exist.
- *Combat-space practice* (layered cover at several heights, lanes for flanking, a foothold of
  cover just inside the way in; Game Developer's "Engaging level design for combat", mapcore's
  "Creating a single player combat space"): a peak asks the structure budget for more cover and
  shorter sightlines. The way-in foothold (§15) and the flank check (`RoomFlank`) were already
  here.
- *Safe rooms* (Left 4 Dead) and a stop before the boss (Dead Cells): calm rooms never take
  reinforcements, and the room leading into the boss gets supplies.
- *Hades* (Supergiant; Ed Gorinstein on its chambers): smaller chambers come early in a biome,
  larger ones later, so the space grows with the difficulty. Fight rooms here scale from
  `_earlySize` (0.9) at the Start to `_lateSize` (1.1) at the boss, by `MapGraphAnalysis.Progress`.
- *Sawtooth pacing* (rising challenge broken by breathers and payoffs; an easier stretch after a
  hard one to use what was learned; rest areas give the peaks their contrast): every peak ends in a
  reward cache in its far end (the nook's Goal band), and the relief after it is lighter.
- *Repetition* is the best-known complaint about generated levels ("10,000 bowls of oatmeal"): a
  place a neighbouring room already is weighs `_repeatNeighbour` (0.15) when a room's place is
  picked, so the same place rarely opens onto itself (the weights change, never the draws).

**Beats** (`MapDirector.Plan`, from the graph alone, so the map editor's layout gives the same):
Climax for the Boss; Rest for a room that isn't a fight (`MapNodeTypeExtensions.IsFight`, the one
list the generator's pacing reads too; waves count as fights); Peak for a fight `MapPacing.IsPeak`
calls one: at least the content's `_pacing._peakIntensity` (0.6) and outranked by no fight beside it
(higher intensity, then deeper, then lower id, so two peaks never touch); Relief for a fight entered
from a peak (a peak neighbour nearer the Start); Approach for the fight just before the Boss on the
main path, overriding the rest; Build otherwise. A room the Start can't reach gets None.

**What a beat changes** (`BeatTuning`, one row per beat, every value 1 = unchanged):
- *Size*, in `RoomPlacer`: one more factor beside the build's, the faction's and the side's
  (single-cell rooms only, never past the cell): the beat's, times the depth's for a fight
  (`MapDirection.SizeScaleOf`).
- *Room places*, in `RoomPlacer`: a place a placed neighbour already is weighs `_repeatNeighbour`.
- *Structure*, in `StructureBudget` through a `StructureTarget`: how far an area may see before it
  counts as open (`_openRunScale`), how much structure the room should have (`_structureScale`),
  and how many additions past the budget's own limit it may take (`_extraAdditions`).
  In every room, directed or not, the budget never keeps an addition that closes the way round
  a room that had one (`RoomFlowPlanner.KeepsFlank`): more cover in a peak must not leave one lane.
- *Enemies*, in `RoomEnemyPlanner.CountFor`: the count read at the room's intensity, scaled, a fight
  keeping at least one.
- *Supplies*, in `RoomFurnisher`: one of `_supplies` in a nook, planned right after the room type's
  own offerings and kept by the structure planner as an anchor.
- *Reinforcements*, in `LevelRoute`: a beat with `_noReinforcements` is walked through but never
  picked for a group to arrive in.

The room carries its beat (`LevelRoom.Beat`, kept through the direct-door moves), and the overview
label names it. Without a director in `LevelBuildSettings._director` every room gets None and builds
exactly as before.

**Measured** (48 maps headless, Linear, Balanced, Labyrinth and Hub styles, 12 seeds each, the
same graphs built without and with the director; the flank guard on in both):
Peak rooms 220 -> 233 tiles, walls 33 -> 35, columns 13 -> 16, a way round in 65% -> 69%;
boss rooms 229 -> 242 tiles, walls 45 -> 51; relief rooms 193 -> 184 tiles, enemies 3.7 -> 2.0;
approach rooms enemies 3.1 -> 1.6, an ammo cache in all 36; calm rooms slightly less built
(columns 10.4 -> 9.6); ordinary fights unchanged. A peak is a bigger room with more in it, but
its floor doesn't see less far (8.5 -> 8.7 tiles): the budget's six additions grow with the room
rather than past it. Build time unchanged (about 1.15 s a map). The flank guard alone, against
the budget before it: a way round kept in 62% -> 72% of ordinary fight rooms, peaks 54% -> 69%,
boss rooms 58% -> 75%, for about a wall fewer per room and sight 0.2 tiles longer.

**Second pass** (the same 48 maps, without -> with the director): peaks 220 -> 244 tiles, walls
33 -> 39, low walls 35 -> 38, columns 13 -> 18, a reward cache in all 129; boss rooms walls
45 -> 52; reliefs 190 tiles against their peaks' 244; neighbouring rooms of the same place 4% ->
1% of 1087 links; build time 1.20 -> 1.29 s a map. A peak's floor still sees as far as before (8.5
tiles): its structure grows about as fast as the room, so it holds more cover per tile but its
longest lines are no shorter. Cutting them needs a cover rule that favours full-height walls in
a peak, not more additions.

**Checks** (`DirectorCheck`, `DirectorFinding` on `LevelLayout.DirectorFindings`, short on the
room's overview label: "Director: flat stretch, fixed", "! under-covered"):
- *Pacing, before the build*: made by the generator, not patched by the director. The intensity
  painter raises the main path's peaks itself (`MapPacing.Raise`, after the pins): more than
  `_pacing._maxFightsWithoutPeak` (3) fights in a row with no peak, or a way to the boss with two
  fights and no peak, get their strongest fight that can peak (beside no peak, not pinned, not the
  room before the boss) lifted to the peak intensity and `MapPacing.Margin` (0.05) above every fight
  beside it. The director reads the peaks as they are and only reports a stretch that still has
  none (`FlatStretch`, `NoPeak`: a hand-made graph or a pinned room in the way; the validator says
  the same in the map editor). The same goes for the two the old pass could only report: the
  type assigner's fill puts a fight where another calm room would make more than
  `_pacing._maxCalmInARow` (3) in a row (`CalmStretch`; guarantees, pins and minimums come first),
  and `Raise` lifts a later fight `Margin` past a strongest peak standing in the first third alone
  (`EarlyPeak`).
- *Set pieces, while built*: peaks and the boss room are planned after every other room, and asked
  for more structure points per tile than the most covered ordinary fight beside them
  (`BeatReview.CoverBar` as the target's `StructureTarget.CoverAbove`): the budget keeps adding
  while the room is at or under the bar, within its additions, and never keeps one that closes the
  way round. Only a room whose additions ran out first, or with no way round, is built again
  (`BeatReview.BestSetPiece`) from up to `_coverRetries` (3) seeds of the director's own
  (`room seed › director › n`), keeping the first that passes, else the best. The retry measure
  below is from before the bar was asked for up front.
- *After the build* (`BeatReview.ReviewStructures`, `ReviewSupplies`): a set piece still under
  covered or smaller than a fight beside it, a relief no smaller than its peak, supplies that found
  no nook. Reported only: sizes are fixed by then.

**The sweep**: the Map Style Report window's second row builds a style's levels (`MapDirectorSweep`)
and prints per beat the rooms' tiles, cover per tile, standing sight run, enemies and way-round
share, each check's fixed and left counts, and the seeds that left the most.

Measured, 12 seeds of each of Linear, Balanced, Labyrinth and Hub, retries 0 -> 3: set pieces left
under covered 18 -> 7, 14 -> 9, 26 -> 14, 13 -> 9; peaks with a way round 72 -> 81%, 66 -> 83%,
60 -> 79%, 64 -> 82%; peak cover 0.22-0.27 -> 0.25-0.30 a tile; build 25-35% slower (Labyrinth
1.77 -> 2.26 s a map). The pacing pass fixed 1-3 flat stretches or missing peaks per 12 maps and
found no calm stretch or early peak. Supplies always found a nook (6 furnished Balanced maps).
Left: "smaller than a neighbour", 1-2 a map, almost always beside a multi-cell hall (380-450
tiles) the size scaling never touches. And furnished, the share of fight rooms with a way round
fell from about 70% to about 31%: furniture closes far more flanks than structure does. (Every
fight room in these styles is faction-held, so all of them already weighed the flank among their
tries; with 30-230 props a room no try or single-prop move reopened it.)

**Set pieces placed first** (replaces *Peaks onto halls* below): `RoomPlacer` lays out the peaks and
the boss room before every other room (`MapDirector.PlacementOrder`), and an ordinary fight beside
one (Build, Relief, Approach) gets no more floor than the smallest set piece beside it
(`MapDirector.AreaLimit`): a multi-cell place there spans one cell, a single-cell room is cut to a
centred square of that size. A footprint lies within its area, so the set piece is never the smaller
room, the boss room included, which the move below never reached. Only a hand-built landmark beside
a set piece can still come out bigger; *smaller than a neighbour* reports it.

*Peaks onto halls* (removed; kept for its measure): `MapDirector.MovePeaksToBiggerRooms`, right after `RoomPlacer`, a peak beside
an ordinary fight (Build or Relief) at least 1.25x its tiles moves onto the biggest such room that
is no hand-built landmark, not beside another peak, and on the main path when the peak was; the
reliefs are marked again after the peaks; each peak moves once; sizes stay as placed. The move is a
fixed `PeakSize` finding (`LevelRoom.Recast`; `MapDirection` keeps the beats planned from the
graph). Measured, 12 seeds a style: 7, 7, 11 and 7 peaks moved (Linear, Balanced, Labyrinth, Hub),
peak size 228-283 -> 276-334 tiles; "smaller than a neighbour" left 10-16 per 12 maps, mostly the
boss room (it never moves) or a peak whose hall is off the main path or beside another peak.

**Flank lanes** (`RoomFlank.Reserve`, `RoomTileTags.FlankLane`): before a fight room is furnished,
its main lane and the shortest way round it are tagged, and solid props (not decor) keep off them
(`PropPlacementRules.Suits`, whatever the placement's own Avoid). Both lanes, since props only make
other ways longer: the main lane stays the shortest, so the way round stays beside it. Measured, 6
furnished Balanced maps: fight rooms that kept the way round their structure left 28 -> 56 of 62,
for 1% fewer props (7448 -> 7373); furnished way-round share Build 30 -> 64%, Peak 39 -> 61%
(Labyrinth Build 30 -> 74%, Peak 38 -> 65%); furnishing a little faster (4.5 -> 3.9 s a map, fewer
tries miss). Supplies still always found a nook.

**Not yet**: the map editor and the Room Lab don't show beats; set pieces don't favour multi-cell
places of their own (fewer halls stand beside them now, none bigger); the director reads the graph only, not
the built rooms (it could look again at a peak whose structure stayed open, or a relief that came
out bigger than its peak); and it doesn't move rooms or change connections the way Left 4 Dead 2
opens routes.

## 21. Stealth and cover (after The Last of Us)

The Last of Us (Naughty Dog, 2013) and Part II (2020) build nearly every encounter space so it
can be played two ways: crept through unseen, or fought through. The same props serve both. This
section audits how those games lay out a space, what the generator already did of it, and what
was added.

### The audit

| Concept in The Last of Us | What it means for a room | Here before | Now |
|---|---|---|---|
| **Cover chains** | Cover every few metres from the way in to the way out: a player crouch-walks behind counters, cars and half walls and is never more than a short dash from the next piece | Cover went where it broke the longest firing lanes (`PropSelection.Cover`); nothing checked that the pieces chained | The **sneak route** is measured and its open stretches bridged (below) |
| **Two cover heights** | Waist-high cover to sneak behind and shoot over, full-height walls and shelves that break line of sight so a spotted player can slip away and be lost | Done: `CoverHeights` (low 0.9–1.2 m, high 2.2 m+), cover walls low or full height, Room Lab colours | Unchanged |
| **Concealment zones** | Tall grass (Part II: prone in it), dark corners: a hiding place in the open, between pieces of cover, that enemies walk past | `ConcealmentZone` (bush, crouch-only grass, smoke) worked in play, but only BIO rooms and the Stealth room type got patches: TECH fight rooms had none, VOID two shadow pockets a room | Every fight room gets concealment on its sneak route, in its holder's kind (shadow; grass in BIO), scaled by the holder's Concealment priority |
| **Loops round the fight** | Arenas with several ways round so neither side is pinned; flanking both ways | Done: the flank (§15) is kept clear and scored in the tries | Unchanged |
| **A foothold to read the room** | The player enters behind cover with a view over the space before committing | Done: the threshold's foothold cover and the Showcase landmark (§15) | Unchanged |
| **Patrols that pass cover** | Patrol paths brush past hiding spots so a stealth takedown is always on offer | Measured: 91% of patrol stops already stand beside cover or concealment | Unchanged (no change needed) |
| **High ground** | Ledges and platforms to look over a space from | Done: elevation (§18), decks, perches | Unchanged |
| **Distractions** | Bottles and bricks to throw so a guard turns away | No throwable lure in the game yet | Next (below) |
| **Windows** | Watch the next space from cover before going in: stand to look, duck under the sill to hide | No see-through openings: inner walls and the walls between rooms were solid | Windows in full-height inner walls and between rooms one tile apart (below) |
| **Crawlspaces** | Low gaps the player gets through crouched and the enemies can't follow: an escape and a flank | None | One crawlspace in rooms where it saves a long walk round (below) |

### The sneak route (`RoomStealthRoute`)

- **Hidden tiles.** A floor tile is hidden when something beside it shelters a crouching body
  (`RoomCover.Shelters`: a prop, pillar, inner wall, half wall along a ledge, a platform's face) or
  a concealment prop lies on it. The room's own walls don't count (hugging them in plain view hides
  nobody). The threshold counts as hidden: it is the player's foothold and no enemy starts or
  patrols there.
- **The route.** From the arrival to the far end (the flank's: the farthest doorway in the goal,
  else the farthest goal tile), the way whose longest run of exposed tiles is the shortest, and of
  those the shortest way. A breadth-first walk over (tile, exposed run so far) for each allowed run
  0..8; beyond that the shortest way. Its **Gap** is that run. It applies where a flank does:
  rooms with a way in and 48 floor tiles or more.
- **The bar.** `MaxGap` is 2 tiles (6 m at 3 m a tile): a dash. A fight room's furnishing try
  with a longer gap counts one level off its faction's priorities, as a lost flank does
  (`RoomFurnisher.Cost`), so the refiner and the tries steer toward rooms that can be crossed.
- **Bridge** (`PropSelection.Bridge`): each pick reads the route again and takes the candidate
  nearest the middle of its longest open stretch: a decoration lying on it, a solid piece standing
  beside it (off the route where it can). With nothing left open it places as Cover (a decoration
  as Spread). Bridge pieces keep their listed size or larger, like Cover's, and may be moved by
  the refiner.
- **Stealth dressing** (`LevelBuildSettings` › *Stealth Dressing*, `StealthRoomDressing`): planned
  last in every fight room the route applies to, after the gap fill, so it bridges what everything
  else left open: shadow pockets and a low wall; BIO swaps in crouch-height grass and rubble, VOID
  more shadow and overturned-desk cover. Concealment counts follow the holder's Concealment priority
  (`FactionStyle.ConcealmentScale`), so a faction that wants little of it gets little.

### Measured

Headless, from the real assets (prefabs stand-ins), the first six levels of each of the six map
styles: 460 fight rooms, 424 with a sneak route. *Open* is the route's longest run of exposed tiles.

| | Before | After |
|---|---|---|
| Route with no open tile | 8% | 22% |
| Longest open stretch 1 tile / 2 tiles | 55% / 32% | 51% / 25% |
| Longer than the bar (over 2 tiles) | 5% | 1% |
| Mean longest open stretch | 1.38 tiles | 1.07 tiles |
| Floor past the threshold that is hidden | 80% | 82% |
| Floor in concealment: all / BIO / VOID / TECH | 15 / 38 / 4 / 0% | 19 / 44 / 11 / 2% |
| Patrol stops beside cover or concealment | 91% | 93% |
| Fight rooms without a flank | 23% | 22% |
| Time to furnish the 36 levels | 2 min 4 s | 2 min 33 s |

Scoring the tries alone (no stealth dressing yet) already took the rooms over the bar from 5% to
2%. What is still over is mostly the Reactor Core, a hand-built landmark that generation doesn't
furnish. TECH stays the most open, as its Concealment priority asks (few patches): its rooms are
crossed behind its cover, with one open tile on the way in 62% of them.

Then inner walls were made to count as cover (`RoomCover.Shelters`): before, a divider or a
free-standing cover wall beside a tile sheltered nobody in the sneak route, the covered-lane
reading and the trait measure, though the post map counted it. With it: routes with no open tile
22% -> 26%, hidden floor 82% -> 87%, patrol stops beside cover 93% -> 96%.

Also tried and left out: the room types' combat cover placing its loose crates (BIO: rocks) by
Bridge too. Routes with no open tile went 22% -> 23%, TECH's 7% -> 9%, for another 22% of
furnishing time (2 min 33 s -> 3 min 8 s), since every pick reads the route again.

### Next

- **Distraction throwables** (bottles, bricks): a pickup placed beside cover on the sneak route, and
  an enemy reaction to the noise where it lands (the hearing and investigate behaviour exist).
- **Hiding spots along patrols**: score patrol stops by the hidden tiles within a takedown's reach
  instead of reading them only (91% already pass cover).
- **Room Lab Stealth layer**: paint hidden tiles and the sneak route with its worst stretch, and
  list a fight room whose gap is over the bar as an Info issue, as the flank is.
- **Crawlspaces under props**: a vehicle or a fallen shelf to crawl under, as a prop with a 1.3 m
  clearance, placed across the sneak route.
- **Room Lab gaps**: draw windows and crawlspaces in the plan view, and the windows between rooms
  in the Map blueprint (both now just leave a gap in the wall).

### Windows and crawlspaces (`WallGap`, `WallGaps`, `WallGapPlanner`, `RoomWindowPlanner`)

An inner wall edge can carry an opening that still stops anyone walking through it upright. The
heights are set against the player's body (2 m standing, 1 m crouched, a 1.2 m jump, a mantle
of at most 1.5 m) and the enemies' NavMesh agent (1.6 m tall):

| | Opening | Walk | Sight (planner and physics alike) |
|---|---|---|---|
| **Window** | 1.55 m sill to 2.35 m head | Too high to jump or mantle onto, and 0.8 m tall, less than a crouched body, so nobody fits through, even from a crate | A standing eye (1.6 m) sees through; a crouching one (0.85 m) is under the sill |
| **Crawlspace** | Floor to 1.3 m | The player crawls through crouched (and can't stand up inside); enemies' agents don't fit, so the NavMesh doesn't join the two sides and they walk round | A crouching eye sees through; a standing one doesn't |

- **Rules.** The edge stays walled (`RoomStructure.TryCutGap`): reachability, zones, flow and
  routes are planned exactly as before. `SightBlocking` lets a line through where its height falls
  in the opening; `RoomCover` still counts a window wall as cover (the sill is above a crouching
  body) but not a crawlspace. The sneak route may crawl through a crawlspace. Only walls with
  room for the opening and a 0.4 m lintel, between two tiles on the same level, are cut.
- **Where** (`WallGapPlanner`, last in `RoomStructurePlanner.Plan`, from its own stream): each
  straight run of full-height inner wall three edges or longer gets a window at 60% (1–2 edges
  wide, never at the run's ends) where the walk round from one side to the other is longest, so a
  look saves the longest walk. A room gets a crawlspace at 40%, through the wall where crawling
  saves the longest walk round, if that is at least 8 steps. Both sides of every opening are kept
  free of props (`RoomTileTags.Access`).
- **Between rooms** (`RoomWindowPlanner`, at the end of `LevelLayoutBuilder.Build`): wherever two
  rooms stand one solid tile apart (the rooms a direct door joins, and neighbours that close), each
  pair may get one window (50%) through that tile, with solid ground either side (never beside the
  doorway), between two free floor tiles at the doorways' level, through straight walls on both
  sides and under ceilings with room for the lintel. The two rooms' walls are cut out there
  (`LevelWallPlan.CutOut`, tile-edge runs and outline segments alike) and `LevelWallBuilder` fills
  the tile but for the slot and its two side walls. `RoomPortals` treats it as a portal both ways,
  so the room beyond is drawn. Enemies on the other side see through it by their own raycasts.
- **Settings:** `LevelBuildSettings` › *Wall Gaps*; all chances at 0 cut nothing.

Measured headless, the first two levels of each of the six map styles (260 rooms): 145 rooms have
a full-height inner wall; 70 of them got windows (325 window edges, most in cabin rows, wards,
clinic bays, barracks and labs), 59 rooms a crawlspace, and 57 windows between rooms (4.8 a level).
No wall segment was left across a window, no prop stood in front of one or on a gap's floor, and
every room still furnished. Fight rooms' sneak routes read as before (routes with no open tile
26% -> 27%). Level layout and furnishing take about 7% longer (56 -> 60 s for the 12 levels).

## 22. Lessons from other games (Phase 17)

Which games' room and height systems are worth bringing in, checked against what the generator
already does, so nothing is built twice. Most of what generators like Spelunky's are known for
is already here: every area is reachable both ways (`StaysConnected`), places have several
hand-tuned arrangements (`RoomLayout`), and height is planned in tiers with a level at a time.
What is still missing is mostly about how the height **reads and plays**, not about producing more
of it.

| Game | System | What it suggests here | Status |
|---|---|---|---|
| *Half-Life 2*, *Portal* (Valve) | The goal is shown before the path to it; the player sees where they're going before they look for a way | The first flight onto raised or sunken floor is one seen from the way in | **G1, in** |
| *Uncharted*, *Mirror's Edge* | Climbable edges and the route read the same way everywhere (yellow ledges, red "runner vision") | One edge style per room (today each area rolls its own guard), stairs and guides in a single visual language | Open (G6) |
| *Dishonored*, *Prey* (2017), *Thief* (Arkane, Looking Glass) | A second, unofficial way up beside the stairs: a crate under a ledge, a pipe, a shelf to climb | A climb aid: a low prop at the foot of a ledge too tall to mantle (two levels, or one with a half wall), so the player has a way up the enemies don't take | G2 |
| *The Last of Us*, *Gears of War* | Crouch-height cover decides encounter spaces; enemies hold low cover, crouched, and pop up to fire | The post map reads crouching sight: a low-cover tile counts as a firing position when a crouched eye there is hidden from the arrival | G3 |
| *Doom* (2016), *Doom Eternal*, *Halo* | Arenas loop: every height is entered more than one way and left by dropping off, so the fight keeps moving and no ledge is a dead end | Fight rooms score their levels' loops in the priority tries (a raised area reached by two flights, or one flight and an open drop); dead-end perches only outside fight rooms | G4 |
| *Gears of War*, *Halo* catwalks | A catwalk is worth holding because it has something to crouch behind up there | Props on overpass decks (a crate, a console) so a deck is a post, not only a crossing | G5 |
| *Prey* (Talos I lobby), *BioShock* (Rapture's atriums) | A tall hall read from galleries round it, reached by a lift or a grand stair | The planned gallery decks for big interiors (TASKS.md › Decks for big interiors); these two are the closest references for a colony liner | Planned there |
| *Counter-Strike*, *Escape from Tarkov*, *Rainbow Six Siege* | Ladders and hatches: a one-tile connector that climbs a storey, slow and exposed, so it is a gamble rather than a main route | One option for the open multi-level connector question, beside a lift (*Prey*) and a spiral stair: a ladder takes one tile, enemies need a climb link, the player is exposed on it | Owner's call (TASKS.md › Doorways on other levels) |
| *Cataclysm: Dark Days Ahead*, *XCOM 2* | Buildings have roofs you climb onto and basements you climb into; rooftops are the high ground of a town | Walkable roofs on a town's buildings, reached by an outside stair, as decks over the street | G7 |
| *Dark Souls* | Shortcuts: a one-way drop or door that loops back to somewhere already safe | An open ledge near a room's goal that drops back toward its arrival, read by the flow as a way back | Folded into G4 |

**Looked at and not taken.** Wave function collapse over 3D tiles (*Townscaper*, *Bad North*) would
be a second generator beside the rule-based one, not an addition to it. Spelunky-style template
grids are what `RoomLayout` and the structure rules already do with more control. Destructible
floors (*Rainbow Six Siege*) need a destruction system the project doesn't have. Voxel and density
caves (*Deep Rock Galactic*, *Minecraft*) suit terrain, not a ship's interiors; the BIO overgrowth
(section 19) covers what a ship needs of that.

### G1. The way up in view

**Arrival known while the rules run.** `RoomStructurePlanner.Plan` gives the structure its arrival
(`RoomStructure.SetArrival`) before the first rule runs. It used to be set only afterwards with the
threshold and goal (`RoomFlowPlanner.Mark`, which still sets the bands), so a Stage never turned to
face the way in and Chevron Cover always pointed at the room's middle in generated levels; their
tests set the arrival by hand first, so they passed.

**The first flight in view.** Before flights are picked for a platform, island, sunken floor or raised
section, the most preferred one seen from the arrival by a standing eye, over what is built so far,
goes first (`ElevationAccess.SeenFirst`). The pick that follows is the same: every piece still gets a
flight, the others spread as before, and no random number is drawn, so only the order of the first
flight changes. A raised section keeps its route crossings first and puts the one in view first
among them. Stages keep their symmetric flights; terraces their evenly spaced ones.

Measured headless over 400 seeded rooms per feature (12–17 by 10–14 tiles, a doorway on one of three
walls, half of them with an inner wall, a quarter with pillars): the first flight is in view of the
arrival in 73–81% of rooms, up from 59–65%. The flight count per area is the same; the rooms
left over have no flight in view at all (usually behind an inner wall).

### Next (G2–G7)

In order of how much they change play for the work they take:

1. **G3 Crouch posts.** `RoomPostMap` counts a low-cover tile as a firing position when a crouched
   eye there is hidden from the arrival (`SightBlocking.CrouchingEyeHeight`); `EnemyTactics` already
   crouches enemies at low cover in play. Small, inside the population step.
2. **G4 Loops in fight rooms.** A trait in `RoomTraitMeasure` for the share of raised floor that is
   entered two ways (two flights, or a flight and an open drop) and scored in the priority tries of
   fight rooms. Changes which of the tries is kept, never what a rule builds.
3. **G2 Climb aids.** A placement option for low props (crates, cases, a bench) at the foot of a
   ledge no stairs climb, picked by the prop planner, with the mantle height read from
   `PlayerMovementSettings`. Needs a two-level ledge or a guarded one to matter, so it waits on
   taller features being common (Verify › Decide (more elevation)).
4. **G5 Cover on decks.** Props on overpass decks: needs the prop planner to place on a deck layer
   (`StandSpot`), today it places on floor tiles only.
5. **G6 One edge style per room.** The first open guard rolled in a room is kept for its other areas
   (same draws, so seeds move only where a second area differs). Needs the owner's call where a rule
   asks for a railing explicitly.
6. **G7 Roofs in towns.** A town building's roof as a deck with an outside stair. Waits on walkable
   decks (TASKS.md › Doorways on other levels).

## 23. World forms (faction room rework, step 1)

Each reality builds two worlds (GDD › Three Worlds Aboard): BIO its **Highlands** and
**Depths**, TECH its **City** and **Shrine Grounds**, VOID its **City** and **Town**. A room
a reality holds can be built as one of them, with its place inside it. The full plan is in
`Documentation/Plans/faction_room_rework.md`; this section grows with each of its steps.

**Step 1 (in code, not yet run in Unity): the form is picked and shown, and builds nothing.**

| Piece | Role |
|---|---|
| `WorldForm` (`Scripts/Level/Worlds/`, assets in `Data/Level/Worlds/`) | One world: a display name for now |
| `FactionDesign` › *Forms* (`FormPreference`) | The reality's forms and their weights, its first form first: 2 for the first, 1 for the second |
| `FactionStyle.PickForm` | One form by weight, in the share of rooms the room's design strength gives (core rooms always, frontier rooms about 40%), so the frontier shows more plain ship |
| `LevelBuildSettings` › *Build World Forms* | Off by default. On, every room a faction with forms holds picks one |
| `MapNode` › *Form*, `RoomRecipe.Form`, `RoomChoice.Form` | A pinned form. Built whether forms are on or off, but only in a room of the faction whose design lists it |
| `LevelRoom.Form` | The form the room is built as, or none |

- **Seeds.** The form is drawn from its own seed layer (`form`), so switching forms on changes
  nothing else a room rolls: place, layout, floor plan and position stay the same
  (`WorldFormTests`). Landmarks are never a form.
- **Seeing it.** The Room Lab's *Faction* section has a *Form* row listing the chosen faction's
  forms (every faction's while the faction is Any, and a pinned form then rolls its own
  faction). The room's overhead label and the Room Gallery placard name the form.
- **Not yet:** pinning a form in the Map Graph window.

**Step 2 (in code, not yet run in Unity): atmosphere, roofs and light from things.**

| Piece | Role |
|---|---|
| `AtmosphereProfile` (`Data/Level/Worlds/Atmosphere/`), `WorldForm` › *Atmosphere* | Fog (linear, start and end in metres), ambient and sun strength as shares of the scene's own, a sun tint, the colours of the sky domes over the world's open-air rooms, and whether its props are the light |
| `AtmosphereState` | The blendable values: captured from the scene, laid over by a profile (`Of`), blended (`Lerp`) and applied. No fog is fog at 5 km, so fog draws in from afar in its own colour |
| `AtmosphereDirector` | Blends to the room's world's state when the player walks in (`LevelBuildSettings` › *Atmosphere Blend Seconds*, 1.5), back to the scene's in a room without a world; corridors keep the last room's. Puts the scene back when destroyed |
| `PlayerRoomTracker` | The player's room and tile, worked out every 0.1 s for the culler, the arrival announcer and the director (each used to poll on its own) |
| `WorldForm` › *Roofed* | Ceiled even with the build settings' ceilings off, unless open to the sky: VOID's city and town and BIO's depths |
| `WorldForm` › *Dressing* | The world's own props, after the faction's, on the holder's side of a Breach room |
| `PracticalLight`, `PracticalLights` | A light on a prop (street lamp, floor lamp, candles, burning barrel), left off when placed and switched on in the rooms of a world lit by its props |
| `SkyDomeBuilder` | Colours each dome with its world's sky; one material per sky, or per sky and vista |
| `VistaProfile`, `VistaLayer` (`Data/Level/Worlds/Vistas/`), `AtmosphereProfile` › *Vista* | What a world's domes show beyond the room, in front of the sky: a sea, up to three rings of silhouettes (a texture, or a ridgeline generated round the ring: `VistaRidge`), haze toward the sky's horizon |
| `VistaMaterials`, `Art/Shaders/SkyVista.shader` | One material per sky, vista and deck, centred on the middle of the deck's rooms so the view runs on across rooms and areas; the shader traces each view ray to the sea plane and each layer's ring, so layers move as their distance says, and keeps the ship (the sky's alpha 0: `SkyRimPattern.ShowsShip`) in front of the vista |

The four profiles: BIO highlands (far haze, warm sun), BIO depths (close, dim, lit by props),
TECH (no fog, a little more ambient) and VOID (icy mist at 3–35 m, almost no sun or ambient,
lit by props, a near-black sky). VOID's two worlds share one, as the GDD's one atmosphere over
both. With *Build World Forms* off nothing changes: no room has a world, so no fog, roof, lamp
light or sky changes.

**Step 3 (in code, not yet run in Unity): VOID's city and town go outdoors.**

| Piece | Role |
|---|---|
| `WorldForm` › *Outside* (was *Streets*), *Outdoor Share*, *Outdoor Cells*, *Outdoor Wall Height* | The world's outside: a street grid (`TownStructureRule`) or, from step 4, any hosting rule, the share of its rooms built there, the cells they span at least and how high their walls (and so their buildings) rise |
| `RoomPlacer.IsOutdoors`, `LevelRoom.Outdoors` | Pinned (`MapNode` › *Form Setting*: Any, Indoors, Outdoors), otherwise drawn by the share from its own seed layer, but never beside an outdoor room of the same world: in, out, in |
| `IPlaceHost`, `HostedPlace` | A structure rule that can give the room's place a site of its own. `RoomStructurePlanner` hands an outdoor room's place to the first rule that implements it |
| `TownStructureRule` as a host | The place gets a one-room building (`BuildingLayoutPlanner.OneRoom`) on the clear lot nearest the room's middle, its front door on a street; the other lots are the town's own buildings |
| `TownStructureRule` › *Alley Tiles*, *Alley Chance* | Some gaps between lots are alleys instead of streets. With *Alley Tiles* 0 no draw is made, so existing towns build as before |
| `BuildingBlueprint.DoorHeight` | A blueprint knows its own door height, so a building needs no plan asset |

- **What an outdoor room changes.** Its structure is its world's streets in place of its place's
  (`LevelRoom.StructureRules`); it is open to the sky (`LevelLayout.IsOpenToTheSky`), so it
  gets its world's dome and only its buildings are roofed; the faction's additions are left out
  (VOID's folds of corridor belong indoors); the form's own props stand on the streets only
  (`RoomFurnisher.OpenAirZones`), and the place's props go in its building.
- **Room Lab.** The *Faction* section's *Setting* row pins indoors or outdoors beside the form.
  Labels read "City streets" for an outdoor room.
- **Not yet.** Buildings are one storey of the room's wall height: storeys you can climb, lit
  windows high up and fire escapes wait on walkable decks (step 4) and art. Lots get the town's
  plans only; offices, bars and police stations as whole buildings need plans of their own. When
  no lot can hold the place (a street room held to one cell), the place is left out and the room
  is streets alone.

**Step 4 (in code, not yet run in Unity): TECH's city goes up.**

| Piece | Role |
|---|---|
| `WorldForm` › *Outside* | Any structure rule (was *Streets*, a town rule only; the saved field carries over) |
| `LayeredStructureRule` | Rules applied in order as one; as a host, the room's place goes to the first layer that can host it |
| `PavilionStructureRule` as a host | The room's place is the first pavilion (*Host Min/Max Size*); with *Against Wall*, a shopfront built into the edge. Without a place it draws exactly as before |
| `TechCityPlazaStructureRule` | A raised walk down the middle (0-1-0), two galleries along the flat long walls (levels 3–6, the highest whose stairs fit, stairs at one or both ends, a lift or a ladder) and 2–4 shopfronts (store, counter bar, kiosk). Changed in the review below: it was raised walks (1-0-1) with a bridge, which left the galleries no flat wall |
| `RoomFurnisher` | An outdoor room's place is furnished at its site only, not also spread over the floor round its annexes |

`TechCityWorldForm` builds half its rooms as plazas (2×2 cells, 10 m walls), in turns with
interiors as VOID's streets do. TECH's atmosphere keeps the ship's sky, so a plaza is bright
under the build settings' dome.

- **Not yet.** A city many storeys deep needs a tall room over three or more decks and walkable
  decks that are areas, not straight runs (TASKS.md › Doorways on other levels); both come with
  areas (plan step 10). Escalators are stairs until there is art. TECH's high ground leaning is
  retuned in step 11.

**Review of steps 1 to 4 (in code, not yet run in Unity).** Each limit the four steps left was
looked at again (plan › Review of steps 1 to 4):

| Fix | What changed |
|---|---|
| Galleries in the plaza | Read from the code: a gallery needs flat level-0 floor along a wall and took only the highest level. The plaza now raises its middle (0-1-0) so the long walls stay flat, and `GalleryStructureRule` › *Fit Lower Levels* (off by default, on for TECH) tries each lower level whose stairs fit a shorter wall. No random draw is added, so rooms without it build as before |
| Room for the outside | A room held to fewer cells than its world's *Outdoor Cells* (beside a set piece, or its neighbouring cells taken) stays an interior, unless pinned outdoors (`RoomPlacer`) |
| A place with no site | When no lot or shopfront held the place, it is furnished over the open floor outside the buildings (`RoomFurnisher.HasSiteFor`), as a town square's is |
| Lights out of sight | `RoomCuller` switches a hidden room's practical lights off with its props (`PracticalLight.SetShown`) |
| BIO depths lit | `BioDepthsRoomDressing`: braziers (the burning barrel) and candles |
| Storey height (VOID audit) | A building's inside is *Storey Height* tall (`TownStructureRule`, 3.5 m on both VOID rules; 0 = the room's wall height, as every other world): its roof slab and inner walls stop there while its shell walls keep the room's full height, so the street still sees a tall front over ordinary ceilings (before, a city building's rooms were 12 m high). Room downlights and the building lights hang under that roof (`RoomStructure.RoofHeight`) | `BuildingBlueprintWriter`, `StructureSpace`, `LevelGeometryBuilder`, `RoomLightBuilder`, `BuildingLightBuilder` |
| Building lighting (VOID audit) | `WorldForm` › *Building Lighting* (a `RoomLightingProfile`; `VoidBuildingLighting` on both VOID forms) replaces the build settings' one even point light: `RoomLightBuilder` hangs a cold spot fixture under each room's roof, its pool wide enough for the room (at least the profile's), and a row down each hall every 3 tiles, 30% of them faulty (steady, stutter, cut out: the row's one break). Hard-edged pools, no shadows (a shadowed spot in every room of a block would swamp the shadow budget; the profile's *Shadows* switches it on). The room's downlights skip tiles under a building's roof, so a building is lit by its own fixtures only. Drawn from `lighting/<room>/buildings`, apart from the downlights. Worlds without it keep `BuildingLightBuilder` | `RoomLightBuilder`, `WorldForm`, `BuildingLightBuilder` |
| Back doors and connecting doors (VOID audit) | `BuildingPlan` › *Rear Door Chance*: a door in the middle of the wall opposite the front, onto the street or alley behind (a lot among streets only, `TownStructureRule`; a room's own building never has one, `BuildingBlueprint.RearDoor`), so a building is a way through and a street fight can loop through it. *Connecting Door Chance*: each pair of neighbouring rooms down a side of the hall may be joined by a door of their own (`BuildingLayoutPlanner`), a way round the hall. Both are drawn after everything else in the plan and only when above 0, so plans that don't ask build as before. On the VOID plans: House .7 / .3, Corner Store .6 / 0, Bar .6 / .3, Diner .6 / .25, Office Block .4 / .45, Police Station .35 / .2, Hospital .5 / .5, School .4 / .35, Library .3 / .3 (rear / connecting) | `BuildingLayoutPlanner`, `BuildingBlueprintWriter`, `Data/Level/Buildings/` |
| Building signs (VOID audit) | `BuildingPlan` › *Front Sign*: the prefab hung on the wall beside the front door, so the street tells one building from another. `TownStructureRule` › *Signs* (`VoidBuildingSignFeature`, a `RouteFeature` whose piece has *Takes Building Sign*) hangs it on each front whose plan has one, before the world's features; those fronts are then left out of the Frontage features (neon, porch lights), which keep the rest (houses). Bar a neon sign, Diner a wide cold sign, Hospital a red sign, Police Station a green lamp (new placeholder prefabs `HospitalSign`, `PoliceLamp`, `DinerSign` on new `NoirRedLamp`, `NoirGreenLamp`, `NoirColdLamp` materials), School, Library, Office Block and Corner Store the plain `ShopSign`. Drawn from `signs`, a stream of its own | `TownStructureRule`, `WorldSite.Front`, `RouteFeature`, `RoutePiece` |
| Street and alley props (VOID audit) | New placeholder prefabs `Dumpster`, `FireEscape` (a railed landing three metres up with a drop ladder, mounted on the wall, no floor taken), `Manhole` (a flat cover, no collider) and `StreetLampDead` (the street lamp with no light). Noir alleys gain a fire escape, a dumpster against a wall (about a metre deep, so the alley stays two metres wide) and a manhole; lit alleys a fire escape and a manhole; the town's back lane a dumpster beside it; both streets a manhole, and their lamps become a row (up to three, four tiles apart, was one) with one dead lamp stood from the far end of the street. A VOID street room now holds up to three lamps a street instead of one, so more point lights a room | `Data/Level/Worlds/Features/`, `Prefabs/Environment/Props/` |
| Church, hotel, tenement, park (VOID audit) | Three more `BuildingPlan`s on VOID's lots: Church (narthex at the door, the nave across the back in a layout picked by weight, so a funeral parlour among them, a vestry, side chapels in the meditation room layout; hosts Chapel), Hotel (lobby at the door, three to six guest rooms, a restaurant across the back now and then, restrooms; a neon sign out front; hosts Lobby) and Tenement (entry, three to six apartments, bathrooms; the city's `House` slot, weight 2, now goes to it, so the city has no suburban houses). City lots add Church 1 and Hotel 1; town lots Church 2 and Hotel 1 (the GDD's church). Back doors .3 / .5 / .7, connecting doors .2 / .35 / .15. The city's empty lots gain `VoidCityParkFeature` (weight 2 in the Gap slot, a `ClusterFeature`: a fountain with park trees, benches and a lamp in a ring three tiles out). It is scenery and cover only: the Park place itself stays in each world's Kept Indoors, since no feature yet fences a site to host it | `Data/Level/Buildings/`, `Data/Level/Worlds/Features/` |
| Blocked streets, merged lots, blind doors (VOID audit) | `VoidBlockedStreetFeature` (a `DeadEndFeature`: a 1.2 m wall across one end of a street stretch with a car wreck at its back, never across a route, the room kept whole) joins the Lane slot of both VOID sets at weight 1, so some streets end in a roadblock. `TownStructureRule` › *Merge Chance* (0.3 on the city): two lots one above the other become one big lot, the street between them built over (at most *Merged Most* 16 tiles deep, never the room's hosted lot, no way site over the built-over street), given only to plans marked `BuildingPlan` › *Large Lot* (Hospital, School, Library, Hotel, Office Block), so those get halls up to twice as long; drawn from a stream of its own. `BuildingPlan` › *Blind Door Chance* / *Blind Door* (`BlindDoor`, a placeholder shut door in a frame): one door too many on a hall wall where no real door stands (VOID: Architecture, 'one more door than there should be'; Hospital .5, School .5, Hotel .6, Tenement .5, Office Block .4, Library .3, Church .2, Police .2). Left open: courtyards, a street blocked by anything but a wall, the other tells (a door ajar, the corridor longer than its building) | `TownStructureRule`, `BuildingLayoutPlanner`, `BuildingBlueprintWriter` |
| Fenced park and courtyards (VOID audit) | `VoidFencedParkFeature` (a `CompoundFeature` of 6 to 8 tiles: `VoidCityParkFeature` inside a 1.2 m fence with a two-tile gate, `VoidParkFenceFeature`, a `WallFeature`) takes the city's park slot at weight 2, so the park has an edge to fight along. `VoidCourtyardFeature` (the overgrown lot inside a 3 m wall with a one-tile gate, `VoidYardWallFeature`): a walled back yard, weight 1 on the city's and the town's empty lots. Still open: a courtyard in a ring of buildings, the Park place itself hosted | `Data/Level/Worlds/Features/` |
| Noir buildings | Office Block (front desk, offices, a meeting room, now and then a detective's office), Police Station (front desk, holding cells, squad room, armory, surveillance at the back), Bar (saloon across the back) and Diner (diner across the back, kitchen) on VOID's lots |
| Map Graph pins | The room inspector pins a room's *Form* and *Setting*; locked rooms keep both through a regeneration (`MapNodePin`) |

**Step 5 (in code, not yet run in Unity): TECH's shrine grounds.**

| Piece | Role |
|---|---|
| `TerracedGroundsStructureRule` | Terraces, halls and a gate path. Its *Terraces* are other rules tried in order until one raises the floor; as a host, the room's place is a hall on the highest terrace as far from the way in as it fits |
| Halls | Walled, roofed one-room buildings (`BuildingLayoutPlanner.OneRoom`, now with a name) on floor of one level, the front door onto that level and toward the way in. The others come from *Halls* (`PavilionKind`s), highest terraces first, clear of the path and its gates |
| Gate path | The shortest walk from the arrival doorway to the top hall's door (without one, to the highest floor farthest in), tagged as walkway. Every *Gate Spacing* tiles where it runs straight between two free tiles on its level, a gate stands over it (`StructureFixture`) and the two tiles beside it are kept clear |
| `StructureFixture`, `RoomStructure.AddFixture` | A prop a structure rule stands at a set spot, built by `LevelGeometryBuilder` on its tile's floor, turned along its facing. It takes no floor |
| `WorldForm` › *Outdoor Ground* | What covers an outdoor room's ground outside its buildings, in place of the faction's overgrowth (`OvergrowthSource`) |
| `TechShrineGroundsStructureRule`, `TechShrineGravelOvergrowthProfile`, `ShrineGate` | TECH's data: a climb from either end (0-1-2 or 2-1-0, top lane twice as wide, up to two tiers, never shifted, so the doorways stay at its foot) or else a mound (0-1-2-1-0, shifted to fit the doorways); the place's hall 4×4–5×6; one or two of shrine hall, teahouse, gift shop; up to five gates three tiles apart; pale gravel; benches and small trees (`TechShrineRoomDressing`, the form's *Dressing*, on the open ground only) |

`TechShrineWorldForm` builds half its rooms as grounds (2×2 cells, 8 m walls), in turns with
interiors, as the city does.

- **Not yet.** A shrine hall is one storey of the room's wall height; tiered roofs, a hall up a
  long flight of steps of its own and lanterns along the path wait on art. The gate prefab is made
  for 3 m tiles. Nesting a shrine terrace in the city, and the city in a shrine's hillside, is
  step 8.

**Step 6 (in code, not yet run in Unity): BIO's depths.**

| Piece | Role |
|---|---|
| `CaveStructureRule` | Rock grown by `CellularAutomaton` from noise, chambers opened by `DrunkardsWalk` from the centre and a few spots spread out, each rock tile a full-height block (a free-standing pillar a tile wide). A block is only taken where the floor stays whole, so pockets stay open as nooks; the routes in, doorway fronts and the centre are never rock |
| `BioCaveStructureRule` | A `LayeredStructureRule`: the rock, then an open pit (`CraterElevationStructureRule`) on what is left |
| `BuildingStructureRule` as a host | The room's place takes the room across the far end of the hall (`BuildingBlueprint.BackRoom`), or the largest; nothing else changes and no random draw is added |
| `BioDungeonBuildingPlan`, `BioCastleBuildingPlan` | A dungeon (narrow hall, guardroom, cells, storerooms, armory, a deep chamber) and a castle (wide hall, kitchen, barracks, chapel, storerooms, armory, a great hall) |
| `ChoiceStructureRule` | One of several rules by weight per room; as a host, hands the place to the picked rule if it can host. `BioDepthsStructureRule`: cave 2, dungeon 1, castle 1 |
| `WorldForm` › *Outside Open To Sky*, *Outside Name* | A world's outside can be underground: no sky dome, roofed as the world says. And it names its outdoor rooms (labels read "Caves and halls", "City plaza", "Shrine grounds" rather than "… streets" for every world) |

`BioDepthsWorldForm` builds half its rooms this way (2×2 cells, 6 m walls), in turns with
interiors. In a cave the place has no site of its own, so its furniture stands through the
passages (the fallback of the review of steps 1–4).

- **Since done** (Leftovers of steps 6 and 7, below): rounded rock, the place's chamber, torches,
  glowing growth and shafts of light.

**Step 7 (in code, not yet run in Unity; its structure and tests run outside Unity): BIO's highlands.**

Gameplay first, terrain second: the places that matter are laid out, then the land is shaped
to serve them.

| Piece | Role |
|---|---|
| `HighlandSkeleton` | The doorways, and 3–5 sites spread by `PoissonDiskSampler` (kept off the walls, the doorways and each other), joined by paths along a `MinimumSpanningTree` plus the shortest link it left out, for a loop |
| `HighlandHeights`, `HighlandShape` | One height per tile in levels: warped fractal hills, a ridged mountain ring rising toward the walls (a distance field from `GridSlopeLimit`), plateaus flat under the sites, level 0 round the doorways, paths eased between their ends, `ThermalErosion`, then whole levels held one apart at most, the flats flattened again until both hold |
| `RoomStructure.TrySetGround`, `RoomLevels` | Rolling ground: each tile's level set directly, and neighbours a level apart joined by the ground's own slope (`CanStep` both ways, no stairs, no ledge). Refused, with nothing changed, on a floor already raised, above what the room takes, with a doorway off level 0, or two neighbours more than a level apart |
| `GroundSurface` | The smooth surface: each tile's level at its centre, blended straight between centres. `LevelLayout.GroundHeight` reads it, so what stands at a tile's middle stands on it |
| `GroundMeshBuilder`, `LevelGeometryBuilder` | The surface as a mesh (a 1 m grid on 3 m tiles), in the world's *Outdoor Ground* material, over slabs kept at the lowest level round each tile. Collided with and in the NavMesh like the floor. Rolling ground grows no overgrowth |
| `HighlandStructureRule` | All of it; as a host, the place in a roofed building on the site farthest from the way in; other sites a cottage, barn, lodge or ruined chapel by chance; the paths kept clear of furniture |
| `SiteBuilding` | One roofed one-room building on flat ground, door onto its own level toward a point: shared by the shrine's halls and the highland's sites |

`BioHighlandsWorldForm` builds half its rooms as highlands (3×2 cells, 14 m walls), in turns
with interiors; its dressing stands rocks and trees about.

- **Checked outside Unity.** The structure code, the step 5–7 rules and their tests were run on
  .NET against working stand-ins for Unity's math types, with their assets read from their YAML
  (39 tests pass, the terrace tests among them). Geometry, NavMesh and play are not covered.
- **Since done** (Leftovers of steps 6 and 7, below): cliffs, hydraulic erosion, finer detail, kinds of
  site, the blended ground, grass, the sky's broken rim and chunks. **Not yet:** levels of detail
  and larger rooms (decided against for now; plan › Leftovers of steps 6 and 7).

Running rooms outside Unity was tried and is not possible here: the Unity assemblies available
are reference assemblies, every method a `throw null`. The fuller stand-ins it took do make the
outside-Unity compile check exact: the whole runtime and the world tests now compile with no
errors at all, rather than against a list of known ones.

**Leftovers of steps 6 and 7 (in code, not yet run in Unity; the structure parts and their tests run outside Unity).**

| Piece | Role |
|---|---|
| `CaveStructureRule` › *Round Corners* | Rock with open floor on exactly two sides that meet is a 45° wall facing them (`DiagonalWall`) |
| `RoomStructure.TryAddBlock`, `StructurePillar.Block` | Rock as a block filling its tile: never moved off walls (`MovePillarsOffWalls` used to shift or delete cave rock beside any inner wall), and zones run round blocks, each block taking a neighbour's zone |
| `CaveChamber`, `CaveStructureRule` as a host | The place's chamber: grown greedily from open floor far from the way in (each step the tile leaving the mouth narrowest), the size with the narrowest mouth kept (*Place Chamber Tiles* 6–20, *Widest Mouth* 5), walled but for one doorway, its tiles `RoomTileTags.Enclosed` (kept clear of anything built after: `IsOpen` is false there) |
| `TorchStand`, `GlowCaps`, `LightShaft`, `PracticalLight` › *Spot Angle* | The depths' light, in `BioDepthsRoomDressing`; `BioGlowGrowthOvergrowthProfile` as their *Outdoor Ground* |
| `HydraulicErosion` (Algorithms) | Droplet erosion: ground taken where droplets speed up, dropped where they slow; moved, never made |
| `GroundRelief`, `HighlandRelief`, `HighlandShape` › *Detail* | Offsets of at most ±0.45 m on the mesh's 1 m lattice: the shaped heights roughened, rained on, high-passed (less the average a tile across), eased toward the limit, faded out on plateaus, doorways and paths. Stored on the structure (`TrySetGround(levels, relief)`); `GroundSurface.HeightAt` and `LevelLayout.GroundHeight` include it |
| `GroundSurface` (home tile) | Read from a tile's own side: a neighbour more than a level away is read as home's level, so each side of a cliff keeps its height to the edge |
| `GroundMeshBuilder`, `MeshChunks`, `MeshesByMaterial` | The ground (and the overgrowth) in the level's geometry chunks, one surface per material (each tile in its own world's ground); a face, seen both ways, wherever two tiles' surfaces part along their edge |
| Great plateau (`HighlandStructureRule` › *Great Plateau Chance*, *Half Width*; `HighlandSkeleton.ClearedRound`) | Now and then (chance rolled from its own stream, `great plateau`, so other rooms are unchanged) the site farthest from the way in with room for an 11 × 11 square within 4 tiles is moved there; the sites crowding it are left out and the paths joined again. Its flat ground is a square (`HighlandHeights.Build` › *great*), never a crag, two tiles inside the walls, clear of the doorways' ground and the centre spot; handed out as a `Grounds` site (a castle). Raised floor (towers) stands on any plateau (`TryAddElevationOn`) |
| Crags (`HighlandHeights`, `HighlandStructureRule` › *Crags*, *Crag Rise*) | A site's plateau and a tile round it raised 2–3 levels on sheer sides, a ramp a tile wide toward its nearest path's end; kept only if every tile stays reachable and no other flat is touched; the place's site first. `TrySetGround` takes cliffs (ledges) while the room stays whole, and takes the ground away again otherwise (`RoomLevels.ClearGround`) |
| `WorldFeature` (`BuildingFeature`, `PlanBuildingFeature`, `HamletFeature`, `RuinsFeature`, `ClusterFeature` — was `CampFeature`: a centre prop and pieces in a ring or in rows), `WorldSite`, `FeatureChoice` (were `HighlandSiteKind` and its kinds, `HighlandSite`, `HighlandSiteChoice`; World features step 1) | What stands on each site, by weight (or an open clearing, *Open Weight*); the place's site picks among features that can host, else a one-room building. `BuildingHosting` (back-room hosting, shared with `BuildingStructureRule`) |
| `SiteSlot`, `FeatureSet` (`SlotFeatures`), `WorldSite.Round` / `Area` / `Path` (World features step 2) | Every world's builder hands its ground out as sites of a kind: the highland's plateaus (Plot), a town's empty lots (Gap; also the ground past its last lot row or column, a street away, when it is at least a street wide but too narrow for a lot: without it a strip 5–9 tiles wide ran bare along the walls), alleys (Alley) and streets between two lots (Lane), a shrine's gate path (Lane). A world's `FeatureSet` says what stands on each kind, by weight, with an open weight and a most per room; the highland reads its Plot features from `BioHighlandsFeatureSet` with the same draws as before. Town and shrine features build from a stream of their own (`features`), after the buildings, so the buildings are as without them |
| `RouteFeature` (`RoutePiece`, `RouteStance`; World features step 3) | Things along a Lane or Alley site's path, each piece a spacing apart where the path runs straight, its ends left clear: Over the path (taking no floor; with both sides, posts on open floor kept free: TECH's gates, `TechGatePathFeature`, which replaced the shrine rule's own gate fields with the same placements), Against Wall (on a wall tall enough to hide someone standing, never a doorway, set back as a wall prop: pipes, signs), Beside (a prop on the floor beside the path, of its height, in pairs or alternating sides, never on a route, a doorway's front or the centre, and only where the room stays whole). The path itself is never taken, so the way stays open and what lines it is cover along it. The shrine's path features go up as soon as the path is laid, before its other halls, so the halls stand clear of them |
| `DeadEndFeature`, shipped sets (World features step 4) | A wall across one end of a way (never one carrying a route), something at its back: VOID's dead-end alley, its dead ends at a street's scale. The worlds' vocabularies, each feature shown to stand in its world by `ShippedFeatureSetsTests`: BIO highlands add a stone circle; BIO depths a survivors' camp in a wide cave chamber, about every other cave (an Open Ground layer in the cave); TECH's shrine a fountain court or a raked garden on its open ground (its outside is now Layered: the grounds, then Open Ground); VOID's city dead-end alleys and burnt-out houses on its few empty lots; VOID's town burnt-out houses and graveyards on its empty lots. Each builds from its own stream, so buildings, walls and hosted places stay where they were |
| `RuinedFeature`, `RuinDecay`, `SitePieces` (World features step 5) | Any feature, fallen: built on a copy of the room (`WorldSite.TryOnCopy`) from the same draws as its intact version, its piece log (`SitePieces`: the walls, columns, props and spots it added, read as the difference from the room before) stood again as `RuinDecay` says, from a stream of its own: broken runs of wall with ragged tops that divide nothing, stumps, some props. `RuinsFeature` (a broken outline from nothing) shares the decay. Shipped: BIO highlands' ruined cottage and ruined keep (alongside the old ruins); VOID's burnt-out house is a ruined house plan |
| `CompoundFeature`, `CompoundPart`, `SiteAnchor`, `WallFeature`, `RaisedFeature` (was `TowerFeature`), `SiteOutline` (World features step 6) | Several features on one outline, each at an anchor (centre, corners, front, back) on a part of the site (`WorldSite.Part`) that shares what is built; the first is the core. A wall round the outline with a gate toward the way in (divides nothing, breached where a route crosses). A tower (`RaisedFeature`): an island raised two or more levels with a parapet or railing, one long flight from the side toward the centre or way in, a ladder up another; or (step 7) a platform climbed from both ends, a full-height core block behind the top (`RoomStructure.TryAddBlocks`, all or none, taken down again if the top can't stand), a piece stood on the top's middle (`RoomStructure.StandFixture`, shared with the site's props and routes). A feature's raised floor stands on flat floor of any level (`RoomStructure.TryAddElevationOn`: a hill's plateau, a terrace); the structure rules' own areas still stand on level 0 only, so their output is unchanged. Taking an area back puts back the floor it was laid on (`RoomLevels` remembers each tile's level and ground), and tiles under raised floor and its stairs stop being rolling ground. `SiteOutline`: the edges round a rectangle and the run of wall stood on them, shared with the ruins |
| Lifts on their own (`LiftShaft`, `RoomStructure.TryAddLift`, `RaisedFeature` › *Lift*) | A lift's shaft as data: its tile, bottom and top levels, the side it is boarded from at each stop and the solid side its panels mount on. A gallery's lift is one (`Gallery.Lift`: boarded from the same side, under and on its deck); a tower core's stands on its own beside the raised top and against the core, boarded from the top at the top and the floor at the bottom, at least a storey's climb. The shaft is solid, both boarding tiles Landing; reachability still counts stairs only and enemies don't ride lifts. `LiftGeometryBuilder` builds either: a fence round the foot on its other open sides, cab rails on the sides never boarded, a gate at each stop's side, a panel at each stop (on a post where no wall stands); a raised top's guard leaves the lift's door open (`ElevationGeometryBuilder`), and sight sees over the shaft's fence. Gallery lifts build as before |
| `ColonnadeFeature`; ruined raised floor (`SitePieces.Raised`, `RuinDecay.TryStandRaised`) | A ring of columns round a site's or compound's outline, a spacing apart (an abbey's cloister round its church): cover round the ring, walked through between the columns. The piece log carries raised floor with the level it stood on; a ruin stands it, by its decay's *Standing* chance, cut down to a lower top (a level or more over its floor), its flights cut to match, its guard gone where it can be mantled, its ladders fallen. Existing ruins carry no raised floor and build as before |
| Vaults (`SiteSlot.Vault`, `BuildingStructureRule` › *Features*; World features step 8) | A building that is the whole room hands its bare rooms (a plan's spaces with no place) to its world's set as Vault sites, the way in each one's doorway from the hall, from a stream of their own (`vaults`), so walls, rooms and the hosted place are as without them. BIO's depths: a crypt (`BioCryptBuildingPlan`: an aisle, a sanctum at the back that hosts, burial vaults filling both sides), its vaults laid with rows of sarcophagi (`BioBurialVaultFeature`, a cluster in rows, low cover) or left empty; its caves' chambers gain a den and a nest beside the camp. A cluster's pieces only take spots inside their site, so a narrow vault's rows stop at its walls. A cluster can also stand its pieces against the site's walls (`ClusterLayout.Walls`: an ossuary's niches, `BioOssuaryFeature`), through `WorldSite.TryStandPropAgainstWall`; `WorldSite.HasTallWall` (a wall a prop stands against: the room's, or a tall inner one, never a doorway) is shared with a route's wall pieces |
| VOID's streets (World features step 10) | The town's streets (Lane sites, handed out after its empty lots and alleys, so those build as before) lined by `VoidStreetFeature`: parked cars beside the way (`CarWreck`, low cover, every 5 tiles, two at most) and one street lamp, on up to three streets a room; the city's empty lots now and then a vacant lot (`VoidVacantLotFeature`: a fire barrel, a car wreck or two round it). The streets were open ground between buildings; now they have low cover along them, VOID's Medium cover, and the way down them stays free |
| TECH's city (World features step 10) | The plaza's open corners (Gap, one a room) now pick a roof garden (`TechRoofGardenFeature`: a `ShrineLantern` among rows of bushes and low stones, the shrine's world at feature scale) as often as the fountain court; its ways in (`TechCityWaysInStructureRule`, last layer, from its own stream) are lined by `TechKioskRowFeature` (up to two `SignGantry`s over the way, laid first like the shrine's gates so their posts' floor is kept free, then a `Kiosk` and up to two `VendingMachine`s beside it) on up to two a room. A doorway's landing in a raised lane once got no flight (a terrace bug, since fixed), so a 30 × 24 plaza's ways in met a bare ledge and nothing lined them; now about one way a room is lined in plazas of either size, fewer in wide ones where the landing's new stair takes a tile of the way. The walls, raised floor and shopfronts build exactly as before |
| TECH's shrine (World features step 10) | The gate path gains a fifth piece: a pair of `GuardianStatue`s (1.2 m, low cover) beside it, laid from the path's far end (`RoutePiece.FromEnd`) after the gates, lanterns and fountain, so they stand as before: a tile short of the top hall's door where the path runs straight there, else the first straight tile back (2–6 tiles from the hall, mostly 2–4; in 86% of 26 × 26 rooms, every 32 × 32 one). The courtyards (Gap) gain a bell tower (`TechBellTowerFeature`: a `BellTower`, high cover, between two lanterns) at weight 1. The halls and walls build exactly as before. The teahouse the plan lists was already one of the grounds' halls |
| VOID's frontages (World features step 10) | The town hands out the strip of way a tile out along each building's front wall as a Frontage site (`SiteSlot.Frontage`), after its other sites, so they build as before; the side each front door faces is recorded as the buildings are written, with no new draws. Routes stand against that wall, taking no floor and never on the door: `VoidNeonFrontFeature` a `NeonSign` on about a third of the city's fronts (3.7 a 36 × 36 room), `VoidPorchLightFeature` a `StreetLamp` on up to three town houses a room. A one-sided wall piece picks its side at random, so in a one-tile alley about one sign in six hangs on the building across the way |
| TECH city's skybridges (World features step 10) | `Skybridge` (`Structure/Elevation/`): a deck at two facing galleries' level, from a deck tile of one to a deck tile of the other, no stairs of its own; `RoomStructure.TryAddSkybridge` holds every tile between to the gallery clearance and off anything built tall (pillars, a tower core, stairs, lift shafts) and other decks, takes no floor and tags the floor under it Overpass; kept in `RoomLevels` beside the galleries. `SkybridgeStructureRule` lays one, last in the plaza from a stream of its own (`TechCitySkybridgeStructureRule`: chance 0.6, one a room), nearest the middle. `ElevationGeometryBuilder` builds its deck railed both sides and leaves the galleries' railings open where it meets them; `SightBlocking` counts its deck. In half the plazas, 22 tiles long at 30 × 24 and 34 at 36 × 36; everything else as before |
| BIO highland's bridges (World features step 10) | `SiteSlot.Crossing` (appended): `HighlandStructureRule` hands out, after the paths' Lanes and from the same stream (so the lanes draw as before), each gully a path's stretch goes down into: from a bank tile on the path straight along a row or column over the dip (`Overpass.TryAcross`, moved out of `OverpassStructureRule`, which builds identically: banks a level below a deck, the dip at least the overpass clearance under it, 1–5 tiles) to the far bank, with a tile on the banks' level behind each. `BridgeFeature` lays an `Overpass` on it (deck a level over the banks, a flight up from each); the room's guards still refuse one that would cut floor off or stand over a doorway's front or the centre. `BioHighlandsFeatureSet` › Crossing: BioBridgeFeature 2, open 1, one a room: a bridge in about one 48 × 36 room in five, one 36 × 24 room in forty (their paths are short and cross few gullies). The highlands' railings are a new placeholder `WoodenRailing` (`WorldForm` › *Railing*). Everything else in the room is as before |
| TECH shrine's vermilion fences (World features step 10) | A world's own railing (`WorldForm` › *Railing*, empty = the build settings' `Railing`): `ElevationGeometryBuilder` rails each raised area's ledges as the world at its tiles (`LevelRoom.FormAt`: a shrine terrace in a city pocket is railed as the shrine), and a room's overpasses and galleries as the room's world. TECH Shrine's is a new placeholder `VermilionFence` (posts and two rails in `TechShrineVermilion`). Geometry only: the room's structure, and so every seeded build, is unchanged |
| TECH city's frontages (World features step 10) | `FrontagesStructureRule`, last in the plaza (`TechCityFrontagesStructureRule`), hands out each annex's front (a pavilion: its area and the wall its doorway is in) as a Frontage site, from a stream of its own; `WorldSite.Front` (the strip a tile out along a building's wall, moved out of `TownStructureRule`, which builds identically) makes the site. `TechCityFeatureSet` › Frontage: `TechVendingFrontFeature` (a Walls cluster: one or two `VendingMachine`s, 2 m, high cover, against the front beside its door, or against the room's wall where the front reaches the corner) and `TechShopSignFeature` (one new placeholder `ShopSign` against the front, taking no floor), weight 1 each, open 1. About 1.2 vending fronts and 0.4–0.6 signs a room; a 3-tile front's only wall tiles flank its door, a 2-tile kiosk's front is too short for a sign. Every other layer builds as before |
| TECH city's barrier lines (World features step 10) | `TechBarrierLineFeature` in `TechCityFeatureSet` › Way In (kiosk row 2, barrier line 1, open 1: the kiosk rows draw as before, the barriers take ways in that were left bare): new placeholder `Barrier`s (1 m, low cover) in pairs either side of up to three straight tiles of the way, as BIO's fenced path does. About 0.4 a 30 × 24 plaza, 0.2 a 36 × 36 one; every other piece stands as before |
| VOID town's back lane (World features step 10) | The town has no alleys (its rule's *Alley Tiles* is 0), so its back lane is a street of another kind: `VoidBackLaneFeature`, in the town set's Lane slot beside `VoidStreetFeature` (weights 2 and 1, open 1, three a room as before), strings `ClothesLine`s over the way (posts at its edges, the floor either side kept free, sheets 2.1 m up with no colliders, so nothing is caught on a jump) and stands a `RecyclingBin` or two beside it (1.2 m, low cover). About one a room; the streets' cars and lamps a third fewer (lamps a 36 × 36 town room 5.2 → 4.4). The town's buildings, lots and walls build as before |
| VOID town's overgrown lot (World features step 10) | Long grass needed a piece that hides without taking the floor: a cluster's piece can now be walk-through (`ClusterPiece.WalkThrough`, `WorldSite.TryLay`): a fixture laid on free floor (off doorways' fronts and the centre) that claims nothing, so the room stays whole and the way through stays open, its tile tagged Access so furniture keeps off it. `RoomTraitMeasure`'s concealed (and hazard) floor now counts the structure's fixtures as well as furnished props, so the room's concealment reading, the stealth route and the Room Sweep see it. `VoidOvergrownLotFeature` (town Gap weight 1): 10–14 pieces in rows a tile apart, mostly `ConcealmentPatchSmall` (one tile of long grass) with a `LowWall` or two (a fallen fence, 0.9 m). In about half the 36 × 36 town rooms, about 10 tiles of grass each; the lots' other features are a little rarer, the buildings as before |
| BIO's highland paths (World features step 10) | The highland hands out each stretch of its paths outside the buildings (3 tiles or more) as a Lane, after everything else and from its own stream (`paths`), so the land, sites and buildings are as without them. `BioWaymarkersFeature` stands a `Waymarker` (1.1 m) beside a straight stretch every 4 tiles, two at most; `BioFencedPathFeature` a pair of `LowWall`s (0.9 m) either side of up to three straight tiles in a row, a fenced lane. Up to three stretches a room; about 1–1.4 lined with waymarkers and 0.7 fenced. The paths run straight between sites, so their diagonal stretches (a step across and along at once) get nothing: only stretches running along a row or column do |
| Ways in (`WaysInStructureRule`; World features step 8) | Each doorway's walkway to the centre, the way the room is crossed, handed out as a Way In (`SiteSlot.WayIn`, a slot apart from the Lanes, so a world's lanes and its ways in can take different features) from its own stream, last in a world's outside: torches beside a cave's passages (`BioPassageTorchesFeature`, about half of them, two at most a way), so the light leads in; or a collapse (`CollapseFeature`, `BioCollapsedPassageFeature`, about a quarter): at a straight stretch away from both ends, where the open floor across is 3–5 tiles, a bank of `Rockfall` (1.1 m) over all of it but one tile at a side, all or none (`TryClaim`, so the room stays whole), the gap tagged Access so nothing plugs it. Low cover across the way; the player mantles over it (any collider 0.5–1.5 m high with room on top), enemies (NavMesh climb 0.75 m) walk round through the gap, so it is a shortcut only the player has |
| `OpenGround`, `OpenGroundStructureRule`, `OpenGroundShape` | The open ground a world's other rules leave: free floor of one level, off routes, doorway fronts, the centre and walled-in places, a tile apart. *Squares*: round sites, widest first (courtyards, plaza corners, cave chambers). *Strips*: area sites a set width across and a length along with a path down the middle, longest first and nearest the room's middle among equals (a terrace lane's middle, so what stands there leaves its ends open), found with run lengths, one pass over the room each. Sites are found one at a time as the set asks for them (`FeatureSet.BuildOn(slot, …)` stops once the slot has had its most), so a room isn't searched past what it builds; output is as when they were all found first. A layer listed last in a world's outside, built on from its own stream (`open ground`). Draws nothing itself |
| `GroundBlend`, `Art/Shaders/GroundBlend.shader` | Blend weights in the ground mesh's vertex colours and the URP shader mixing four colours by them |
| `GroundCoverProfile`, `GroundCoverPlanner`, `GroundCoverRenderer`, `WorldForm` › *Ground Cover*; `ScatterElement`, `ScatterClusterBuilder`, `ScatterMeshes`, `Art/Shaders/Scatter` | Grass over rolling ground: clusters of shared scatter elements, drawn instanced, hidden with its room (`RoomCuller.IsShown`), swayed by the world's wind (`WindProfile`, `WindDriver`) |
| `SkyRimPattern`, `AtmosphereProfile` › *Rim Fracture* | The dome's lowest band broken into shards, seams and hull, drawn into the dome's texture; `SkyDomeShape` gains a seam column (`Columns`, `Around`) |

- **Fixtures stand on the ground** (`LevelLayout.GroundHeight`), as props do, so a camp's tents sit
  on rolling ground and a shrine's gate on its gravel.
- **Checked outside Unity.** 65 tests run on .NET (one more needs Unity: it loads prefabs).
  Structure planning of a shipped highland: about 60 ms a room at 3×2 cells, 110 ms at 4×3.
  Not covered: the shader, meshes, instanced drawing, NavMesh, play.
- **Seeded output** of BIO's caves and highlands changed, as intended. Elsewhere: every room's
  overgrowth and every sky dome are built differently (in chunks; with a seam column) but should
  look the same, and a shrine's gates now stand on its gravel (8 cm up). With *Build World Forms*
  off and no form pinned, only those two rebuilds apply.

**Step 9 (in code, not yet run in Unity; compiled outside Unity, tests not run): every place in every form.**

A room of any place can be one of a world's interiors: the place, restyled. What step 9 covers is
the outside, where the place needs a site of its own.

| Piece | Role |
|---|---|
| `WorldForm` › *Kept Indoors*, `BuildsOutside` | Places the world's outside has no site for: a room of one is always one of its interiors (`RoomPlacer.IsOutdoors` makes no outdoor draw for it). A pin outdoors still wins |
| `BuildingPlan` › *Hosts* | The places a plan is the building of. `TownStructureRule` puts a hosted place in its own building on the lot nearest the room's middle when a plan on its lot list hosts it and fits a lot, else a building of one room as before |
| `BuildingHosting.TryHostInOwnBuilding` | The place in the plan's own room for it (the first it furnishes), else the back room, named as the building (Police Station, Hospital) |
| `PlaceCoverage`, `PlaceCoverageCell`, `PlaceCoverageReport`, `PlaceCoverageWindow`, `FeatureTally` (Room Lab › *Coverage…*) | Every place out in every world over a few seeds: whether it got a site, what and how big, whether its required pieces stood in it; places kept indoors listed; gaps (neither hosted nor kept indoors) first. Per world, a table of its world features over the rooms built: how often each was tried on its kind of site and stood (marked *never fits* at 0), read off each room's record (`RoomStructure.Features`: every feature a site tries goes through `WorldSite.TryBuild`, which notes it) |

- **Hosted** means a site in at least half its rooms and everything the place requires in that
  site every time.
- **Seeded output.** With *Build World Forms* off and no form pinned, nothing changes. With forms
  on, a room of a kept place that would have been drawn outdoors is an interior, and the eight
  places with a plan of their own get their building in VOID's streets (another lot draw).

**Step 8 (in code, not yet run in Unity; compiled outside Unity, tests not run): forms inside forms.**

An outdoor room can hold a **pocket** of its reality's other world: a cave mouth or a castle in
the highlands, a hidden valley in a cave, a shrine terrace in the city, a city level on a
shrine's hillside, a town street in the city, a tower block at the edge of a town.

| Piece | Role |
|---|---|
| `WorldForm` › *Pocket* (`WorldPocket`) | The world nested, how often (*Chance*, 0.35 shipped), how big (*Min/Max Size*), its walls' and doorway's height |
| `FormSetting.OutdoorsWithPocket`, `LevelRoom.Pocket` | A pin for one; otherwise drawn by the chance from a seed layer of its own (`pocket`) for each outdoor room |
| `WorldPocketBuilder` | Places the rectangle against a wall, sets it aside while the room's world builds round its doorway, walls it, builds its inside with the pocket world's outside and takes that in; falls back to a room without a pocket |
| `RoomStructure.SetAside`, `TakeBackSetAside`, `PartOf`, `Absorb`, `Pockets`, `PocketAt`; `StructurePocket` | The structure operations, and what was built: area, world, doorway and the tile before it |
| `LevelRoom.FormAt`, `WorldName` | The world a tile is built as; labels read "Highlands round Caves and halls" |
| `RoomStructure.IsGround`, `LevelRoom.Overgrowths`, `RoomStructure.HasRoofs` (was `HasRoofedSpaces`) | Ground, growth and roofs per tile or field rather than per room, so each part of a room is its own world's |
| `RoomStructure.IsRoofed`, `IsInRoofedSpace` | Under any roof of its own (a building, or a pocket whose world lies underground), and inside a building alone. A world's *Outdoor Ground* covers the open floor built as that world (`LevelRoom.FormAt`) outside its buildings, so a cave mouth in the highlands, roofed as it is, gets the depths' glowing growth (`OvergrowthSource`) |

- **Seeded output.** Unchanged with *Build World Forms* off and no form pinned. With forms on, a
  share of outdoor rooms holds a pocket and is built round it.

**Step 10 (in code, not yet run in Unity; compiled outside Unity, tests not run): areas.**

Neighbouring map rooms of one open world run together: a BIO valley of two or three fights, a few
blocks of VOID's streets. Each node keeps its room (a site of the area); the rooms stand side by
side, open thresholds between them.

| Piece | Role |
|---|---|
| `LevelBuildSettings` › *Areas* (`AreaSettings`) | On or off (off by default), rooms per area (2–4), threshold width (5 tiles at most) |
| `WorldForm` › *Makes Areas* | The open worlds: BIO highlands, TECH city, VOID city and town |
| `AreaPlanner`, `LevelArea`, `MapNodeType.JoinsAreas` | Groups the rooms (see the plan's rules) once their worlds are drawn; `LevelLayout.Areas`, `AreaOf`, `AreaJoinedBy`, `LevelRoom.Area` |
| `WorldForm.BuildsOutside`, `LevelLayout.LeaveArea`, `LevelArea.Without` | Whether a place can stand out in a world (never a landmark, nor a place it keeps indoors): a room pinned to one never joins an area, and a room that won't stand outdoors once placed (no site for its drawn place, or held smaller than its world's outside needs) leaves its area, which splits where it stood into the pieces of two rooms or more |
| `LevelLayout.JoinsDirectly` | A map link marked direct, or an area's: the aligner fits both door to door |
| `AreaThresholds`, `LevelThreshold`, `LevelDoorway.IsThreshold`, `LevelLayout.CorridorTop` | The link opened along the shared wall: doorway pairs without gates, walls and ceiling as high as the taller room, open to the sky where both are |

- **Seeded output.** Unchanged with *Areas* off. With it on, an area's rooms are outdoors in its
  world and draw their places among those it has a site for; `LevelRoom.Area` is set once every
  room is placed, so it only names areas whose rooms all stand outdoors.

**Step 11 (in code, not yet run in Unity; compiled outside Unity, tests not run): each world leans as itself.**

| Piece | Role |
|---|---|
| `WorldForm` › *Own Leanings*, *Leanings* | The world's own high ground, fortified entrances, loops, dead ends, light and ground cover, in place of its faction's (plan › Step 11 for the values and why) |
| `FactionStyle.Form`, `FactionStyle.Leanings` | What a room leans into: its world's leanings where it has them; `LevelBuildSettings.StyleFor(room)` and the structure planner pass the room's form |
| Room Sweep › *By form* | Each faction's rooms also out in each of its worlds, reported as "BIO · Highlands" and so on |
| Room Sweep › *By feature* (`FeatureEffects`; World features step 9) | Per world, each feature that stood in its rooms (`RoomSweepResult.Features`, read off `RoomStructure.Features`): the share of rooms it stood in, how often per room, and how rooms with it read against rooms without it on concealed, covered, hazard and narrow %, exposure, sightline and miss (levels off the reality's priorities). Compared place by place (each place's difference of medians, then their median), so a feature that only fits large rooms isn't credited with their size. Read with *By form* on; tune a world's `FeatureSet` weights toward the features whose miss is below 0 |

- **Seeded output.** Unchanged with forms off. With them on, rooms built as a world draw their
  entrance barriers, loops, dead ends and floor lean by the world's levels.


### The ship beneath (`ShipMoment`)

GDD › The Ship Beneath: whatever world a reality builds, it is still inside the ship. Only the
highlands showed it (the sky's broken rim, `AtmosphereProfile` › *Rim Fracture*). Now every
outdoor room of every world has **one clear ship moment**: a single hero piece against the room's
own outer wall, where the world ends and the hull shows through, with one or two small traces
beside it. Each reality says it its own way: BIO's ship is grown over and buried, TECH's still runs
and is kept, VOID's is where it shouldn't be.

| World | Moment (feature) | Hero piece | Traces |
|---|---|---|---|
| BIO Highlands | Fallen Hull (`BioFallenHullFeature`) | `HullBreach`: hull plating and a rib where the hillside slid away (4.4 m, high cover) | `Rubble`, `RockSmall` |
| BIO Depths | Hull in the Rock (`BioHullInTheRockFeature`) | `HullBreach` in the cave or dungeon wall | `PipeRun`, `GlowCaps` |
| TECH City | Viewport (`TechViewportFeature`) | `Viewport`: a window onto the stars over a sill (0.9 m, low cover) | `Console` |
| TECH Shrine Grounds | Reliquary Pod (`TechReliquaryPodFeature`) | `StasisPod`: a colonist's cryo pod upright on a plinth (2.6 m, high cover) | two `ShrineLantern`s |
| VOID City | Sealed Bulkhead (`VoidSealedBulkheadFeature`) | `Bulkhead`: a blast door with a hazard stripe (4.2 m) | `BreakerPanel`, `Pipes` |
| VOID Town | Cruise Billboard (`VoidCruiseBillboardFeature`) | `CruiseBillboard`: the cruise line's faded advert on two posts (seen under) | `StreetLamp` |

| Piece | Role |
|---|---|
| `SiteSlot.Hull` | A stretch of floor along the room's own outer wall (appended: earlier values keep their numbers) |
| `HullSites` | The room's outline cut into straight stretches of at most *Stretch* tiles, on free floor off the doorways' fronts, the centre and any pocket of the sibling world |
| `ShipMoment` (`WorldForm` › *Ship Moment*) | A feature by weight, tried on each stretch, those at least as far from the way in as the middle one first (each half in shuffled order), then the next feature; one per room |
| `RoomStructurePlanner` | Places it in an outdoor room of a world right after the world's outside is built, before the leanings and budgets, from its own stream (`"ship moment"`) |
| `ClusterFeature` › Walls with a *Centre* | The centre piece stands against the wall nearest the site's centre, the room's own wall before an inner one; the pieces against the walls round it as before. No shipped Walls cluster had a centre, so the ossuary and vending fronts build as before |

- **Interiors** are the ship's place restyled and read as the ship already, so they get none.
- **Seeded output.** Unchanged with forms off. With them on, an outdoor world room gains its moment;
  everything after it in the room plans round the tiles it took.
- Measured outside Unity (stand-ins, `ShipMomentTests`): every world, 8 seeds each, stands its hero
  against the outer wall on the far half of the room.

### BIO's highland flow (beats, fields, terraced keeps, caches)

The owner's direction: a highland should read as a walk with structure, not sites picked at random:
open ground › wooden fence › a walkway inside it › tall grass or flowers › a small open space ›
the fence › the big structure, open ground round it › something broken › bushes and a tree › the
mountains; castles with stairs up, a deck before the main door and towers to climb; loot in
logical, consistent places.

| Piece | Role |
|---|---|
| `HighlandStructureRule` › *Flow* (`HighlandBeat`: Slot, Stronghold, Cache, Square Plateau) | The sites ranked from the way in, each given a beat in order. The stronghold beat hosts the place (and takes the great plateau when there is one, only where a site stays nearer the way in); the nearer sites share out the beats before it, the farther ones the beats after it, so every room reads in the same order however many sites it has. Empty flow = as before |
| `SiteSlot` › Field, Ruin, Grove (appended) | The beats' kinds of site, so a world's `FeatureSet` says what each is built as |
| `HighlandHeights.Build` › *squares* | A beat may ask for a square plateau (the field's 7 × 7), handed out as an Area site rather than a round one |
| `FieldFeature` | Fence (low wall edges drawn as `WoodenRailing`: `PartitionEdge.Look`), gates toward the way in and across from it, a walkway ring inside, one crop walk-through over the rest, a clearing row before the far gate. Tried at every spot on its site, largest first |
| `PlanBuildingFeature` › *Terrace* | The building raised on a terrace of its footprint and a deck before its door, a flight up the deck's front, centred on the site together with the flight; tried on a copy of the room first, so the two stand together or not at all. `BioCastleKeepFeature`: 2 levels, a 2-tile deck. `RaisedFeature.FlightUp`/`FlightGround` shared |
| `WallFeature` | Stands on ground of its gate's level; a stretch over raised ground inside is left to what stands there (the castle's keep now stands built into the back of the curtain wall) |
| `WorldSite.TryStandCache` | A cache on the free open-air tile tucked against what the site built (a fence, a wall, a prop, a block, raised floor) farthest from the way in, facing the way in. The highland stands them after every site, once zones are assigned (`IsRoofed` reads them) |
| `LevelGeometryBuilder.SearchableFixtures` → `SearchLootDistributor` | Structure fixtures carrying a `LootContainer` share in the level's search finds as their room's furniture |

- **Seeded output** changes in BIO highland rooms (with worlds on): what stands on each site, the
  field's square plateau, the castle chance (0.3 → 0.5) and sites (3–5 → 4–5). Rooms without a flow
  build as before. Castle keeps built before this change stood on the ground in the middle of the
  bailey; they now stand terraced at its back.
- **Measured outside Unity** (structure code on .NET with working stand-ins for Unity's core
  types, assets read from their YAML; `HighlandFlowTests`): over 20 rooms each at 36 × 24 and
  48 × 36, a field in 19, the place hosted farther in than the field in 19 and 17 (of 20 and 18
  hosted), a castle with its keep on a terrace in 5–8, caches in every room (82 and 94, about four
  a room). 65 ms a room at 36 × 24, 120 ms at 48 × 36.
- **Not yet:** a cellar or dungeon to go down into from a castle (the floor can't sink under a
  building with headroom; the depths' pocket at 35% is the way underground for now); the fence
  gates face the way in and its far side, not the paths, which may meet the fence elsewhere (low
  cover a player mantles, enemies go round to a gate); the flower look is a scatter recolour.
