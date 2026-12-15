# Faction Room Rework

The plan for building the GDD's **Three Worlds Aboard** concept (GDD › 11. Proposed Concepts)
into room generation. Each reality gets a world of its own, in two forms that nest inside each
other. Every place (restaurant, casino, school…) can appear in every form, in that reality's
look.

| Reality | First form | Second form | Shared atmosphere |
|---|---|---|---|
| **BIO** | Open highlands: mountains, grass, boulders, woods, castles and villages under a simulated sky | Depths: castle interiors, caves, dungeons | Wild, overgrown, alive |
| **TECH** | Vertical utopia city: atriums, balconies, bridges, many routes up and down | Temple and shrine grounds: terraces, gate paths, courtyards, in future materials | Clean, bright, ordered, watched |
| **VOID** | City: a New York grid of tall buildings, street canyons and alleys | Town: low houses, a main street, empty lots | Dark, cold, misty, nothing clear at a distance |

Status: **steps 1 to 11 in code or written (none yet run in Unity).** Steps are worked top to bottom; each ends with what has to
be true before the next starts.

**Out of scope for now:** reality shifts. The goal is a good map generation as a base first; when
shifts come, a whole area shifts at once, telegraphed (owner's direction).

---

## 1. Audit: what room generation has today

### The pipeline

A map is a graph of rooms (`MapGraph`, 15 to 20 nodes on Easy). `LevelLayoutBuilder` places each
node as a room on a grid of 3 m tiles (`LevelBuildSettings` › *Tile Size*, a single-cell room is
about 12 tiles across), on one of five stacked decks 8 m apart. Each room is then built in
layers (ROOM_GENERATION.md › 1. Layers):

| Layer | Decides | Data |
|---|---|---|
| Function | What the room is on the ship: size, plan, anchor, furniture | `RoomFunction` |
| Layout | Which arrangement of the place | `RoomLayout` |
| Ship side | Guest first class, steerage or crew | `ShipSideDesign` |
| Reality | How the holder changes it: shapes, structure, additions, dressing, light, overgrowth, leanings | `FactionDesign` (blended by `FactionStyle` and `TerritoryDepth`) |
| Content | Cover, concealment, enemies, loot | `RoomContentRule`, dressings |
| Checks | Doorways fit, floor reachable, priorities met | Room Lab, Room Sweep |

The principle is **build the ship first, then let the realities change it**: a casino is always
a casino, and the reality only restyles it.

### What the rework can reuse

| System | Today | Reuse for |
|---|---|---|
| `TownStructureRule`, `TownLot`, `BuildingPlan`, `BuildingLayoutPlanner`, `BuildingBlueprintWriter` | A Town Square room: streets, a grid of lots, walled and roofed buildings, each inner room furnished by its own place | VOID city and town, BIO villages, TECH shrine halls: any form that hosts places as buildings |
| `SkyDomeBuilder`, `RoomFunction` › *Open Ceiling* | A gradient dome over parks and towns | BIO's simulated sky, VOID's dark "sky", TECH's open atriums |
| Decks, `DeckStacking`, tall rooms spanning two decks | Rooms on five decks; a tall room with an entrance gallery | TECH's vertical city |
| `Gallery`, `Overpass`, `StairFlight`, lifts, ladders | Balconies, bridges, stairs and lifts inside a room | TECH's balconies, bridges and many routes up and down |
| `TerracesStructureRule`, `TerraceLayout`, `RoomStructure.TryAddElevations` | Floor levels at 1 m steps, terraces, mounds, craters | TECH's shrine terraces, BIO's ridges and castle mounds |
| `PavilionStructureRule` (annex spaces) | A space inside a room furnished by its own place | A pocket of the other form inside a room |
| `OvergrowthProfile`, `RoomLightingProfile` | Per-faction ground cover and lighting | Each form's ground and light |
| Algorithms library | `FractalNoise`, `DomainWarpNoise`, `CellularAutomaton`, `DrunkardsWalk`, `PoissonDiskSampler`, `GridSlopeLimit`, `MinimumSpanningTree` | Highland height, caves, scatter of trees and boulders, paths between sites |
| `RoomCuller`, `RoomPortals` | Culling room by room through doorways | Large areas need finer culling inside them |
| Room Lab, Room Sweep, `RoomGallery` scene | Building and measuring rooms outside a map | Previewing and measuring forms |

### Gaps

* **No form layer.** A reality restyles a place, but it can't decide what kind of space the room
  is (a landscape, a stack of levels, a street grid).
* **Scale.** Rooms are at most a few cells of about 36 m. A highland or a city needs areas of
  150 to 300 m across. The room planners work tile by tile, so a 100 × 100 tile room costs
  roughly 70 times a normal one.
* **No terrain.** Floors are flat tiles with 1 m levels. Hills, slopes and mountains need a
  heightfield.
* **No fog or per-area atmosphere.** No code sets fog or a post-processing volume. VOID's
  "can't see far" and BIO's sky both need it. (TASKS.md already notes that VOID's dark is
  blocked by the scene's sun.)
* **One room per map node.** An area that holds several encounters (a valley with a castle, a
  cave and a camp) has no map representation yet.
* **Places assume a room.** A place is furnished as one room or as a building on a lot. There is
  no way yet for a place to be "a level of the TECH city" or "a chamber in a cave".

### Constraints

* **A large backlog has not been checked in Unity.** TASKS.md › Verify in the editor holds
  about 290 items, and nearly every roadmap phase in ROOM_GENERATION.md is "done in code, not yet
  run in Unity". This rework builds on towns, buildings, decks, galleries, terraces and the sky
  dome, all unverified. **Step 0 is to verify them first.**
* **Seeded output.** Seeds must keep producing the same maps until a form is switched on.
  Everything new draws from its own seed stream and sits behind a build setting.
* **The GDD concept is still Proposed.** It should be moved to Designed once the owner accepts
  this plan.

---

## 2. Architecture

### A new layer: the form

```
Reality (FactionDesign)  →  Form (WorldForm)  →  Function / Layout (the place)  →  Side  →  Content
```

The form sits between the reality and the place. **For rooms that have a form, the principle
becomes "world first, places inside it".** Rooms without a form keep "ship first".

* **`WorldForm`** (ScriptableObject, `Scripts/Level/Worlds/`, assets in `Data/Level/Worlds/`,
  menu `CGD/Level/World Form`). One asset per form: `BioHighlandsWorldForm`,
  `BioDepthsWorldForm`, `TechCityWorldForm`, `TechShrineWorldForm`, `VoidCityWorldForm`,
  `VoidTownWorldForm`. It holds data only:
  * **Space**: which kind of space it builds (open land, stacked levels, street grid, chambers),
    as a reference to one **space builder** (below), and its size range in cells.
  * **Atmosphere**: an `AtmosphereProfile` (sky, fog, light).
  * **Hosting**: how places sit in it (a building on a lot, a level of a stack, a chamber, a
    ruin in the open), with weights.
  * **Pockets**: the sibling form it can hold, how often and at what size.
  * **Ground and light**: its `OvergrowthProfile` and `RoomLightingProfile` (moved from
    `FactionDesign` so that two forms of one reality can differ; the design keeps them as the
    fallback).
* **`FactionDesign` › *Forms***: a weighted list of the reality's forms, the first being its
  first form. Empty means no form, and the room is built as today.
* **Space builders** are `RoomStructureRule`s, so they plug into `RoomStructurePlanner`, the Room
  Lab and the existing checks:
  * `StreetGridStructureRule`: a generalised `TownStructureRule` (street width, lot size, lot
    height in storeys, alleys). VOID city and town are two settings of one rule.
  * `StackedLevelsStructureRule`: atrium voids, ring galleries, bridges and vertical links over
    several levels, built on `Gallery`, `Overpass` and `StairFlight`. TECH city.
  * `TerracedGroundsStructureRule`: built on `TerraceLayout`, with a processional route of gates
    and halls on the terraces as buildings. TECH shrine.
  * `ChamberNetworkStructureRule`: chambers joined by passages, carved with `CellularAutomaton`
    and `DrunkardsWalk` (caves) or laid out on a grid (dungeons, castle halls). BIO depths.
  * `OpenLandStructureRule`: a heightfield, scattered sites and paths between them. BIO
    highlands.
* **Hosting places.** One shared interface, `IPlaceHost`: a space builder hands out
  **sites** (a lot, a level, a chamber, a clearing), and the place picked for the room is put on
  one site. The site is furnished by the place's own props in its own zone, the way
  `BuildingBlueprintWriter` and pavilions already do. The other sites get filler places that
  suit the form. This is one system for every form, not six.
* **Atmosphere** (`AtmosphereProfile`, `Scripts/Level/Worlds/`): sky colours, fog colour and
  distance, ambient light and sun strength, and whether props are the light. Applied by one
  `AtmosphereDirector` when the player enters a room, blending over a second or so. It follows
  the player through `PlayerRoomTracker`, which the culler and the room announcer share.

### Two scales

1. **Room scale (steps 1 to 9).** A map node is still one room. A room with a form is built as
   that form at a size the planners can take (a few cells). Map graph, objectives, pacing and
   encounters are unchanged.
2. **Area scale (step 10).** Several neighbouring map nodes of one reality merge into one
   **area**: one continuous space where each node becomes a site. This changes the map, so it
   comes last, once the forms are proven at room scale.

### Rules every step follows

* Plain C# planners (no `MonoBehaviour`), driven by ScriptableObject data, with EditMode tests.
* New seed streams only. With *Build World Forms* off in `LevelBuildSettings`, every existing
  seed builds what it builds today, and a test checks that.
* No parallel systems: extend `TownStructureRule`, `Gallery`, `TerraceLayout`,
  `OvergrowthProfile` and `RoomLightingProfile` rather than copying them.
* Each step updates ROOM_GENERATION.md (a new section, 23. World forms), SETUP.md (new assets
  and settings), FEATURES.md (what the player sees) and TASKS.md (what is left to verify).

---

## 3. Steps

### Step 0. Verify the base in Unity

**Why:** every form builds on systems not yet run in Unity.

1. Open the project and fix compile errors.
2. Run the EditMode tests for the systems the forms reuse: `BuildingLayoutTests`,
   `DeckLayoutTests`, `DeckClearanceTests`, `GalleryTests`, `OverpassTests`, `OvergrowthTests`,
   `RaisedEntranceTests`, and the elevation and terrace tests.
3. Build the Town Square, School, Hospital and Library Floor layouts, a tall room spanning two
   decks, a gallery room and a terraced room in the Room Lab. Walk them in the `RoomGallery`
   scene.
4. Tick off or fix the matching TASKS.md › Verify in the editor entries.

**Done when** those systems build and play as documented.

### Step 1. The form layer, with no visible change

**Status: in code, compiled outside Unity, not yet run in Unity** (ROOM_GENERATION.md › 23).
Changed from the plan: `AtmosphereProfile` and `IPlaceHost` are added in the steps that first
use them (2 and 3), rather than as empty types now. The *Form* pin works in the Room Lab;
pinning in the Map Graph window is left over (TASKS.md). The snapshot test is a comparison
instead: the same seeds with forms off and on give the same places, layouts, floor plans and
positions (`WorldFormTests`).

1. Add `WorldForm`, `AtmosphereProfile` (empty for now) and `IPlaceHost` in
   `Scripts/Level/Worlds/`.
2. Add *Forms* to `FactionDesign`, *Form* to `LevelRoom` and `RoomRecipe` (pinned or picked),
   and *Build World Forms* (off) to `LevelBuildSettings`.
3. Pick a room's form in the layout builder from its own seed stream, weighted by the design's
   *Forms* and thinned by `TerritoryDepth` (frontier rooms fall back to no form).
4. Room Lab: a *Form* pin and a form name on the room card.
5. Create the six form assets with no space builder yet.
6. Tests: form choice is seeded and weighted; with the setting off, a map's rooms and props match
   a stored snapshot.

**Done when** forms are picked and shown, and nothing else changes.

### Step 2. Atmosphere

The cheapest big change in identity, and it can be tested on today's rooms.

**Status: in code, not yet run in Unity** (ROOM_GENERATION.md › 23).

**Detailed plan, as built:**

| Part | What | Where |
|---|---|---|
| 2a. One tracker for the player's room | `PlayerRoomTracker` works out the player's room and tile once and raises an event on a change. `RoomCuller` and `RoomArrivalAnnouncer` each polled it on their own; both move onto it, and atmosphere uses it too (an improvement on the way) | `Scripts/Level/` |
| 2b. Atmosphere data | `AtmosphereProfile`: fog (colour, start, end), ambient strength, sun strength and tint, sky colours, and whether things in the room are the light. `WorldForm` › *Atmosphere* names one | `Scripts/Level/Worlds/`, `Data/Level/Worlds/Atmosphere/` |
| 2c. Blending | `AtmosphereState` (plain C#: capture, blend, apply) and `AtmosphereDirector` (a thin component): on entering a room it blends from the current state to the room's form's profile, or back to the scene's own when the room has none | same |
| 2d. Sky colours | `SkyDomeBuilder` colours each dome with its room's atmosphere sky (one material per sky), so a VOID town square gets a dark sky | `Scripts/Level/Geometry/` |
| 2e. Roofs | `WorldForm` › *Roofed*: the room is ceiled even when the level builds no ceilings, unless it is open to the sky. The sun no longer reaches VOID interiors | `LevelGeometryBuilder` |
| 2f. Light from things | `PracticalLight` on light-giving props (street lamp, floor lamp, candles, a new burning barrel): off when built, switched on in rooms whose atmosphere is lit by them. `WorldForm` › *Dressing* places the form's own props, such as VOID's lamps, candles and fires | `Scripts/Level/Lighting/`, prefabs, `RoomFurnisher` |
| 2g. Wiring | `LevelBuilder` › *Sun* (the scene's directional light) in the three level scenes | scenes |

Profiles: one per shared atmosphere, not per form. VOID's city and town share one (the GDD's
"one atmosphere over both"). TECH's city and shrine share one. BIO's highlands and depths differ
(open sky against underground), so BIO has two.

### Step 3. VOID city and town

These come first because the town system already exists.

**Status: in code, not yet run in Unity** (ROOM_GENERATION.md › 23).

**Detailed plan, as built:**

| Part | What | Where |
|---|---|---|
| 3a. Outdoors and indoors | A form with streets (`WorldForm` › *Streets*) builds a share of its rooms outdoors (*Outdoor Share*): a street grid under the sky, bigger (*Outdoor Cells*) and taller (*Outdoor Wall Height*) than an interior. The rest are interiors, as before. A room next to an outdoor room of its world is always an interior: the **in, out, in** rhythm | `WorldForm`, `RoomPlacer`, `LevelRoom.Outdoors` |
| 3b. Hosting the room's place | `IPlaceHost`: a structure rule that builds the room's place as one of its own sites. The town rule puts it in a one-room building on the lot nearest the room's middle, front door onto the street, furnished by the place. This is the shared hosting system every later form uses | `Scripts/Level/Structure/`, `TownStructureRule`, `BuildingLayoutPlanner.OneRoom` |
| 3c. Alleys | `TownStructureRule` › *Alley Tiles* and *Alley Chance*: some gaps between lots are narrow alleys instead of streets. Off by default, so existing towns build as before | `TownStructureRule` |
| 3d. Outdoor rooms | Open to the sky (their world's dark dome), roofed only over their buildings, with no faction additions (VOID's fold walls belong indoors) | `LevelLayout`, `LevelLayoutBuilder` |
| 3e. Pinning | *Setting* (Any, Indoors, Outdoors) on a map node, the Room Lab and the room recipe, beside the form pin | `MapNode`, `RoomChoice`, `RoomRecipe` |
| 3f. Data | `VoidCityStreetsStructureRule` (narrow streets, alleys, few empty lots) and `VoidTownStreetsStructureRule` (wide main streets, many empty lots, houses); the two VOID forms point at them | `Data/Level/Structure/` |

Building heights: a building's front walls reach the room's wall height, so a city room's taller walls
make taller buildings (inside, a building's roof and inner walls stop at *Storey Height*, 3.5 m in VOID, so
its rooms keep ordinary ceilings), their tops lost in the fog. Lit windows high up and fire escapes wait on
art and on walkable decks (step 4).

### Step 4. TECH vertical city

**Status: in code, not yet run in Unity** (ROOM_GENERATION.md › 23).

**Detailed plan, as built.** At room scale the city is one tall open room composed from the
elevation features that already exist, rather than a new builder:

| Part | What | Where |
|---|---|---|
| 4a. A world's outside is any hosting rule | `WorldForm` › *Streets* becomes *Outside*: any structure rule, the town rule for VOID, a composed one for TECH (the field keeps its saved data) | `WorldForm` |
| 4b. Composing | `LayeredStructureRule`: several rules in order (raised walks, a bridge, galleries, shopfronts); the first that can host the room's place gets it. BIO's highlands reuse it later (ground, then sites) | `Scripts/Level/Structure/Rules/` |
| 4c. Shopfronts host the place | `PavilionStructureRule` hosts: the room's place is the first pavilion, sized by *Host Size*; with *Against Wall* the pavilions are shopfronts built into the room's edge | same |
| 4d. Furnishing outdoors | An outdoor room's place is furnished at its site only, not also spread over the open floor round its annexes (a fix to the furnisher's annex rule) | `RoomFurnisher` |
| 4e. Data | `TechCityPlazaStructureRule`: a raised middle walk (0-1-0; was 1-0-1 with a bridge, changed in the review), two galleries with stairs, lifts and ladders, and TECH shopfronts (kiosks, bar huts, stores); `TechCityWorldForm` builds half its rooms as plazas, 2×2 cells and 10 m tall | `Data/Level/Structure/`, `Data/Level/Worlds/` |

**Left for later, on purpose:** a city spanning three or more decks (today a tall room spans
two) and walkable decks that are areas rather than straight runs (TASKS.md › Doorways on other
levels) are what make the city truly many storeys deep. Both belong with areas (step 10), where a
city can take several map nodes stacked over each other. Escalators are stairs until there is art.
TECH's high ground leaning is retuned with the others in step 11.

### Review of steps 1 to 4

**Status: in code, not yet run in Unity** (ROOM_GENERATION.md › 23).

A look back at every limit and caveat the first four steps left, and what could be solved now.

| Point (step) | Finding | Fix |
|---|---|---|
| Galleries in the TECH plaza (4) | Read from the code: a gallery needs a run of level-0 floor along a wall, and its rule takes only the single highest level the ceiling allows. The plaza's 1-0-1 raised walks lift the floor along both long walls and the bridge takes the middle lane, so the galleries, the plaza's height, would rarely stand | R1: raised middle (0-1-0) instead, keeping both long walls flat; galleries may fall back to a lower level that fits (opt-in, so other rooms are unchanged) |
| A street room held to one cell (3) | The map director can hold a room beside a set piece to one cell; then no lot may fit the place, and the room loses its place | R2: such a room stays an interior unless pinned outdoors |
| No site for the place (3, 4) | When no lot or shopfront could hold the place, its furniture went nowhere | R3: the place is then furnished over the open floor, as a town square's is |
| Lamp performance (2) | Every lamp, candle and fire is a light, also in rooms the player can't see into | R4: the room culler switches practical lights off with the rest of a hidden room |
| BIO depths unlit (2) | Lit by props, but places none of its own | R5: a dressing of candles and braziers (the burning barrel) |
| Noir buildings (3) | VOID's lots only had the town's plans (houses, stores, school, hospital, library) | R6: office block, police station, bar and diner plans on VOID's lots |
| Map Graph pins (1, 3) | Form and setting could be pinned in the Room Lab only | R7: the Map Graph window's room inspector pins both |
| Running the rooms outside Unity | Tried: the Unity assemblies available here are reference assemblies (every body is `throw null`), so no room can be built outside Unity without a stand-in for Unity's core types | Not done; the review relies on reading the code. A Unity pass is still the real check |

Left as they were: storeys you can climb, lit windows and fire escapes (art and walkable decks),
a city over three or more decks (step 10), escalators (art).

### Step 5. TECH shrine grounds

**Status: in code, not yet run in Unity** (ROOM_GENERATION.md › 23).

**Detailed plan, as built.** Like the city, the grounds are composed from what exists (terraces,
one-room buildings, the hosting system) rather than a new builder:

| Part | What | Where |
|---|---|---|
| 5a. Terraces | `TerracedGroundsStructureRule` › *Terraces*: terrace rules tried in order until one raises the floor. A climb away from the doorways (0-1-2 from either end, never shifted, so a doorway can't end up at the top and the grounds sink away from it) first, a mound (0-1-2-1-0) where doorways sit on both ends, flat where neither fits | `Scripts/Level/Structure/Rules/` |
| 5b. Halls host places | The room's place is a walled, roofed one-room building on the highest terrace, farthest from the way in, its door on its own level. One or two more halls (shrine hall, teahouse, gift shop) stand on the terraces | same, `BuildingLayoutPlanner.OneRoom` |
| 5c. Gate path | The shortest walk from the arrival doorway to the top hall's door, kept clear as a walkway, a gate over it every three tiles where it runs straight | same |
| 5d. Fixtures | `StructureFixture`: a prop a structure rule stands at a set spot (the gate), built by the level geometry. New, because pillars are stretched to the room's height and the furnisher places by zone, not along a path | `Scripts/Level/Structure/`, `LevelGeometryBuilder` |
| 5e. Ground | `WorldForm` › *Outdoor Ground*: an outdoor room's ground outside its buildings, in place of the faction's overgrowth. TECH's is pale raked gravel, flat, with the walkways bare | `WorldForm`, `OvergrowthSource`, `Data/Level/Overgrowth/` |
| 5f. Data | `TechShrineGroundsStructureRule`; `TechShrineWorldForm` builds half its rooms as grounds, 2×2 cells, 8 m walls | `Data/Level/Structure/`, `Data/Level/Worlds/` |

Changed from the plan: the gate path goes to the place's hall (the plan's "hall at the top")
rather than climbing through a series of halls; the place's hall is furnished as the place (a
restaurant's tables, a school's desks), the other halls are filler. The grounds' trees and benches
are the form's *Dressing* (`TechShrineRoomDressing`), as VOID's lamps are. Left for later: tiered
roofs, lanterns along the path and a long processional stair of its own (art, and walkable decks).

The original outline:

1. `TerracedGroundsStructureRule`: terraces up the room on `TerraceLayout`, a gate path climbing
   them, halls and pavilions on the terraces as buildings, raked courtyards between them.
2. Vermilion gate props along the path. Ground is stone and raked gravel (an
   `OvergrowthProfile` in TECH's colours, not living growth).
3. `IPlaceHost`: halls host places (a teahouse as a restaurant, a hall as a school).

**Done when** a shrine room climbs from its entrance to a hall at the top along a gate path.

### Step 6. BIO depths

**Status: in code, not yet run in Unity** (ROOM_GENERATION.md › 23).

**Detailed plan, as built.** The two modes became separate rules, picked per room by a new
composite, because they share nothing but the hosting interface:

| Part | What | Where |
|---|---|---|
| 6a. Cave | `CaveStructureRule`: cellular-automaton rock, drunkard's-walk chambers, rock as full-height blocks kept only where the floor stays whole. `BioCaveStructureRule` layers an open pit (the existing crater rule) after it | `Scripts/Level/Structure/Rules/`, `Data/Level/Structure/` |
| 6b. Dungeon and castle | `BuildingStructureRule` hosts: the place takes the back room. Two plans: `BioDungeonBuildingPlan` and `BioCastleBuildingPlan` | same, `Data/Level/Buildings/` |
| 6c. One of several | `ChoiceStructureRule`: a rule by weight per room, hosting through it. Cave 2, dungeon 1, castle 1 | same |
| 6d. Underground outside | `WorldForm` › *Outside Open To Sky* (off for the depths: roofed, no dome) and *Outside Name* for labels | `WorldForm`, `LevelLayout.IsOpenToTheSky`, `RoomLabel` |
| 6e. Light | Not new: braziers and candles (`BioDepthsRoomDressing`, from the review). Torches, glowing growth and shafts from above wait on art | |

Changed from the plan: shafts as sunken floor are the existing crater rule's pit; a cave's place
is furnished through the passages rather than in a chamber of its own.
The rock's square corners, the place's own chamber and the light from torches, growth and shafts
came after, with the leftovers (below).

The original outline:

1. `ChamberNetworkStructureRule` in two modes:
   * **Cave**: an organic outline carved with `CellularAutomaton`, passages with
     `DrunkardsWalk`, chambers at the ends, and pits and shafts as sunken floor.
   * **Dungeon and castle**: rooms and corridors on a grid, using `BuildingLayoutPlanner` for
     halls and cells.
2. `IPlaceHost`: chambers are sites, so a castle kitchen or a dungeon storeroom hosts its place.
3. Light from torches, glowing growth and shafts from above (a `RoomLightingProfile`).

**Done when** BIO rooms come out as caves, dungeons or castle halls, each still a place.

### Step 7. BIO highlands (room scale)

**Status: in code, not yet run in Unity; the structure and its tests run outside Unity**
(ROOM_GENERATION.md › 23).

**As built, against the outline below** (all of *Left for later* but levels of detail and larger
rooms came after, with the leftovers below):

| Point | Built | Left for later |
|---|---|---|
| 1. Skeleton | `HighlandSkeleton`: Poisson sites, MST paths plus one loop, doorways as nodes | Castles, ruins, villages and camps as kinds of site (today a site holds one building by chance) |
| 2. Base shape | `HighlandHeights`: fBm hills, ridged mountains under an edge mask, both domain-warped; weights in `HighlandShape` | |
| 3. Stamps | Plateaus at sites, level 0 at doorways, paths eased between ends | Cliffs with a way up beside each |
| 4. Erosion | `ThermalErosion` (new in Algorithms) | Hydraulic droplets |
| 5. Walkable | Every neighbour at most a level apart, so all of it is walkable | Steep, unwalkable rock |
| 6. Tile model | Decided differently: the tiles' levels *are* the ground, and the mesh is drawn through them (`GroundSurface`), so planners, props and the mesh agree exactly at every tile's centre. Rolling ground is a new kind of floor in `RoomStructure` (`TrySetGround`), its one-level steps walkable slopes | Full-precision heights between levels |
| 7. Mesh | `GroundMeshBuilder`: one mesh, a 1 m grid, MeshCollider through the usual baker, in the NavMesh | Chunks and level of detail |
| 8. Surface | The world's *Outdoor Ground* material (BIO's green); rocks and trees from the form's dressing | The slope-blended shader; instanced vegetation that counts as cover |
| 9. Sky rim | | All of it (a material effect) |
| 10. Size | 3×2 cells for this form | Larger, once frame time is measured |
| 11. Tests | `HighlandTests`: same seed same land, every tile walkable and reachable, doorways on level 0, mountains over the middle, the place hosted, sites spaced and joined, erosion conserves ground | |

The original outline:

The hardest form, so it comes last. The ground is a **heightfield mesh** built by the level's
own geometry (decided), generated **gameplay first, terrain second**: the places that matter are
laid out, then the land is shaped to serve them (see 5. Research notes).

1. **Skeleton.** `OpenLandStructureRule` places the sites first: a castle, ruins, a village, a
   camp, spread with `PoissonDiskSampler`. Paths join them along a `MinimumSpanningTree`, plus one
   or two extra edges so there are loops. The entrance doorways are sites too.
2. **Base shape.** A `HeightfieldGenerator` (plain C#, `Scripts/Level/Worlds/Terrain/`) sums:
   * rolling hills: `FractalNoise` (fBm) at low amplitude;
   * mountains: ridged multifractal noise, scaled up by a **mountain mask** that rises toward the
     room's edge, so a ring of mountains bounds the highland and hides where the sky dome meets the
     floor;
   * `DomainWarpNoise` over both, to break up the regular look of plain noise.
   What matters most is the balance between large and small bumps, not the type of noise, so the
   octave weights are data on the form asset.
3. **Stamps.** The skeleton is pressed into the heightfield:
   * a **plateau** under each site, flattened to its average height (a castle mound, a village
     shelf);
   * each **path** carved as a corridor, blended into the ground beside it and held to a walkable
     slope, with ramps where it changes height;
   * **cliffs** as stepped stamps where the form wants height (BIO's verticality), with a way up
     beside each one.
4. **Erosion, light.** A few passes of thermal erosion (soft slopes under cliffs) and a short
   droplet hydraulic pass (gullies), seeded. At this resolution it costs little and removes the
   "noise" look.
5. **Walkable or not.** `GridSlopeLimit` holds the paths, plateaus and sites to a walkable slope.
   Steeper ground is left steep and marked as climbable rock or not walkable.
6. **Into the tile model.** Each 3 m tile takes the height at its centre, rounded to a floor level
   in `RoomStructure`, so the existing planners (concealment, cover, posts, sight, routes) keep
   working. The mesh uses the full-precision heights.
7. **Mesh.** Chunks of about 32 × 32 quads, one sample every 1.5 m, all sampled from one
   heightfield so neighbouring chunks share their edge vertices and need no stitching. Colliders
   through `MeshColliderBaker`, NavMesh through `RuntimeNavMesh`. Level of detail per chunk only if
   frame time asks for it, with skirts on chunk edges to hide cracks between levels of detail.
8. **Surface.** A shader blends grass, heather, rock and earth by slope and height, so no per-tile
   materials are needed. Grass, trees and boulders are drawn instanced (`Graphics.RenderMeshInstanced`),
   their density from noise, slope and distance to paths. Trees and boulders near paths also
   count as concealment and cover.
9. **Sky dome with fractured edges.** The rim cracks or repeats (a material effect on
   `SkyDomeBuilder`'s dome) just above the mountain ring.
10. **Size.** Raise the size cap for this form only, and measure planner time, mesh time and
    frame time.
11. Tests: the same seed gives the same heightfield; every site and path is walkable and joined
    to every entrance; no tile is steeper than the limit on a path.

**Done when** a BIO highland room is open ground with hills, a structure to climb and a sky
that gives the ship away.

### Leftovers of steps 6 and 7

**Status: in code, not yet run in Unity; the structure parts and their tests run outside Unity**
(ROOM_GENERATION.md › 23). Each part is its own commit, in this order, since the ground's surface
carries the cliffs and the look reads the surface.

**As built:**

| Part | What | Where |
|---|---|---|
| L1. Rounder rock | A rock tile with open floor on exactly two sides that meet becomes a 45° wall facing them (`DiagonalWall`). Rock is now a block (`RoomStructure.TryAddBlock`, `StructurePillar.Block`): `MovePillarsOffWalls` used to move or delete rock beside any inner wall, and zones run round blocks, not through them | `CaveStructureRule`, `RoomStructure` |
| L2. A chamber for the place | As a host, the cave grows a chamber from open floor far from the way in, each step taking the tile that leaves its mouth narrowest (it fills nooks against the rock first), and keeps the size with the narrowest mouth: 6–20 tiles, a mouth of at most 5 edges, walled but for one doorway. `RoomTileTags.Enclosed` keeps later features (the pit) out. Without a chamber that fits (about 1 cave in 4), the place is furnished through the passages | `CaveChamber` (`Scripts/Level/Worlds/Caves/`) |
| L3. Light in the depths | `TorchStand` along the walls, `GlowCaps` (decor) and `LightShaft` (decor: faint additive columns and a downward spot, `PracticalLight` › *Spot Angle*) in the depths' dressing; glowing growth as the depths' *Outdoor Ground* | prefabs, `Data/Level/Dressing/`, `Data/Level/Overgrowth/` |
| L4. Finer ground | `GroundRelief`: offsets of at most ±0.45 m on the mesh's 1 m lattice. `HighlandRelief` roughens the shaped heights with a fine noise, carves them with `HydraulicErosion` (droplets, new in Algorithms), keeps only the small scale (less the average a tile across) eased toward the limit, and fades it out on plateaus, doorways and paths. A tile still reads as its own level to every planner | `Scripts/Level/Worlds/Terrain/`, `Algorithms/Grids/` |
| L5. Chunked ground | `GroundMeshBuilder` and the overgrowth go into the level's geometry chunks (`MeshChunks`, shared; the overgrowth was one level-wide mesh); each tile is worked out from its own side (`GroundSurface` with a home tile) and a face closes any step between two tiles' surfaces | `Scripts/Level/Geometry/` |
| L6. Cliffs with a way up | Crags: a site's plateau and a tile round it raised 2–3 levels on sheer sides, a ramp a tile wide toward its nearest path's end (or any side), kept only if every tile stays reachable and no other flat is touched; the place's site first. `TrySetGround` takes cliffs while the room stays whole | `HighlandHeights`, `HighlandStructureRule`, `RoomStructure` |
| L7. Kinds of site | `HighlandSiteKind` assets (now `WorldFeature`, `world_features.md` step 1) picked by weight per site, or an open clearing: a lone building (as before), a keep (the castle plan, place in its back room), a hamlet (houses round an open green, the place one of them), ruins (broken low and high walls, stumps), a camp (a fire and tents as fixtures) | `Scripts/Level/Worlds/Sites/`, `Data/Level/Worlds/Sites/` |
| L8. Ground blend | Blend weights in the mesh's vertex colours (`GroundBlend`: rock on steep faces and peaks, earth on walkways, heather up the slopes, broken by noise; cliff faces rock) and `CGD/Level/Ground Blend` (`Art/Shaders/GroundBlend.shader`, URP lit, a grey detail map projected three ways) | `GroundMeshBuilder`, `Art/Shaders/` |
| L9. Vegetation | Grass: tufts scattered by noise, slope and distance from paths (`GroundCoverPlanner`), drawn instanced in batches of 1023 (`GroundCoverRenderer`), hidden with their room (`RoomCuller.IsShown`); decoration only. What counts as cover and concealment stays props (rocks, trees, tents, ruins' walls), which the planners already count and which the GPU Resident Drawer (on for PC) already draws instanced | `Scripts/Level/Worlds/GroundCover/`, `LevelBuilder` |
| L10. The sky gives the ship away | `AtmosphereProfile` › *Rim Fracture* (BIO highlands 0.18): `SkyRimPattern` breaks the dome's lowest band into shards, seams of light and fallen pieces showing hull, drawn into the dome's texture (no shader). `SkyDomeShape` gains a seam column so the texture wraps once round | `Scripts/Level/Geometry/` |

Decided against, for now:

* **Level of detail.** A highland room's ground is about 15 500 triangles (3×2 cells) in a few
  chunks; chunking gives culling. Levels of detail are for areas (step 10), where land runs on
  past the room, and only if frame time asks.
* **Larger rooms.** At 4×3 cells the ground doubles (about 31 000 triangles) and the structure
  takes about 110 ms a room against 60 ms (timed on .NET, outside Unity), and fewer rooms could
  be highlands (a room held to fewer cells stays an interior). A tuning call for the Unity pass,
  with frame time measured (TASKS.md › Backlog).

### Step 8. Forms inside forms

1. A generic **pocket**: a form reserves part of its space for its sibling form, through the
   pavilion and annex system. One code path for every pair:
   * BIO: a cave mouth or a castle in the highlands, a hidden valley in a cave.
   * TECH: a shrine terrace in the city, a city level in a shrine's hillside.
   * VOID: a town street inside the city, a tower at the edge of a town.
2. The pocket uses its own form's builder, ground and light. Atmosphere stays the room's.

**Done when** each of the six nestings can be produced and pinned in the Room Lab.

**Status: in code, not yet run in Unity** (compiled outside Unity, tests not run; ROOM_GENERATION.md › 23).

**As built.** Not through pavilions after all: a pavilion is one walled room furnished by a place,
while a pocket is a whole world's outside (streets, terraces, rock, rolling ground) with its own
levels. What both share is the walled rectangle with one doorway; what the pocket adds is a
structure built on its own and taken into the room's.

| Part | What | Where |
|---|---|---|
| Set aside | A free rectangle against a wall (6–12 tiles a side by world, at most a quarter of the floor, clear of doorway fronts, routes and the centre, the room whole without it) is taken out of the floor while the room's world builds, the tile before its doorway an entrance for the while: the room's world builds round it as round a doorway (a path to it, level ground, nothing in front). Tags put on it meanwhile are undone | `RoomStructure.SetAside`, `TakeBackSetAside` |
| Walls | Round it wherever the room's floor is beside it, a doorway in the side facing the room; the walls of open-air pockets 4 m, of underground ones full height under a roof | `WorldPocketBuilder.TryWallIn` |
| Built on its own | A bare structure of the rectangle on the room's grid (`PartOf`), prepared as a room is, entered by the doorway, built by the pocket world's outside, then taken in tile for tile: tags, walls, blocks, levels, ground, relief, pillars, spaces (`Absorb`, `RoomLevels.Absorb`). Its tiles are then `Enclosed`, so the room's leanings and budgets build nothing in it | `RoomStructure.PartOf`, `Absorb` |
| Its world's ground, props and light | Per tile: `LevelRoom.FormAt`. Rolling ground is per tile (`RoomStructure.IsGround`): the ground mesh, its slabs, its surface and the grass cover only ground tiles, in the material and grass of the tile's world. Growth is per field (`LevelRoom.Overgrowths`): the room's, and a pocket's own ground. The pocket world's dressing goes in the pocket, the room's outside it; props' lights come on by the world they stand in. An underground pocket is roofed (`RoomStructure.IsRoofed`, `HasRoofs`). Air stays the room's | `Geometry/`, `Overgrowth/`, `Worlds/GroundCover/`, `RoomFurnisher`, `PracticalLights` |
| Data and pins | `WorldForm` › *Pocket* (`WorldPocket`: the world, chance 0.35, sizes, wall and door height). `FormSetting.OutdoorsWithPocket` pins one (Room Lab *Setting*, Map Graph inspector); *Outdoors* leaves it to chance, from its own seed layer (`pocket`) | `WorldForm`, `RoomPlacer`, `LevelRoom.Pocket` |
| The six | BIO highlands ⊃ depths (cave, dungeon or castle halls, 8–11 tiles, roofed); BIO depths ⊃ highlands (a hidden valley, 10–12); TECH city ⊃ shrine grounds; TECH shrine grounds ⊃ city plaza; VOID city ⊃ town streets; VOID town ⊃ city streets (each 10–12, 4 m walls) | `Data/Level/Worlds/` |
| Tests | `WorldPocketTests`: the room's world never sees the pocket's floor nor the pocket's the room's, walls and doorway, everything reachable, what the pocket built stays put, no pocket without room, same seed same pocket, each of the six built through the Room Lab's pipeline. `WorldFormTests.APocketPinGivesAnOutdoorRoomItsWorldsPocket` | `Tests/EditMode/Level/` |

When nothing fits, or the room's world leaves no level, bare floor in front of the doorway, the
room is built without a pocket (from a stream of its own). Left open: a pocket's place on a
specific feature (a cave mouth in a crag's face, a castle on a site), a pocket larger than a
quarter of the room, nesting the room's place into its pocket, and how the six read in play.

### Step 9. Every place in every form

1. A coverage report in the Room Lab: for each place and each form, whether it has a host, and
   how it looks there.
2. Places with no host in a form get weight 0 in that form until one is made, so nothing breaks.
3. Fill in the most used places first: restaurant, casino, school, hospital, bar, offices,
   police station, store.
4. A test that every place is either hosted or explicitly weighted out in every form.

**Done when** the report shows no gaps that weren't deliberate.

**Status: in code, not yet run in Unity** (compiled outside Unity, tests not run; ROOM_GENERATION.md › 23).
Done before step 8, at the owner's call; nothing in it waits on nesting.

**As built:**

| Part | What | Where |
|---|---|---|
| Hosted | A place is hosted in a world when, built out in its outside, it gets a site of its own (a structure space it furnishes) in at least half its rooms, with everything it requires standing in that site every time. Interiors need no host: a room of any place can always be one of a world's interiors | `PlaceCoverageCell` |
| 1. Coverage report | Room Lab › *Coverage…*: every place but the landmarks, out in each of the six worlds, pinned outdoors, over a few seeds; per world a row per place (its site's name and how often, rooms with a site, anchor inside it, site size), the places kept indoors, and the gaps first | `Editor/Rooms/Coverage/` |
| 2. Weight 0 | `WorldForm` › *Kept Indoors*: places its outside has no site for. A room of one is never drawn outdoors in that world (no draw is made for it); pinning it outdoors still builds it there. First cut, the same in all six worlds: ship machinery and great halls that no site can carry (Bridge, Cargo Bay, Coolant Plant, Docking Bay, Engine Room, Escape Pod Bay, Farm, Fuel Depot, Grand Atrium, Hangar, Hydroponics Bay, Junction, Observation Deck, Park, Pool, Processing Plant, Promenade, Theatre, Waste Reclamation, Water Treatment) | `WorldForm`, `RoomPlacer.IsOutdoors` |
| 3. The most used places | A place's own building: `BuildingPlan` › *Hosts*. Out in a town's streets, a place a plan on the lot list hosts is that building, in the plan's own room for it (else its back room), named as the building: Bar (Bar & Lounge), Corner Store (Store), Diner (Restaurant), Hospital (Medical Bay, Ward), Office Block (Offices), Police Station (Security Office), School (School), Library (Library). Places no plan hosts draw as before. Casino and the other worlds keep their generic sites (a one-room building, a shopfront, a hall, a chamber, a back room, a site's building) | `TownStructureRule`, `BuildingHosting`, `Data/Level/Buildings/` |
| 4. Test | `PlaceCoverageTests`: every place hosted or kept indoors in every world (2 seeds each, the full pipeline), and the eight most used places never kept indoors | `Tests/EditMode/Level/` |

Left open: whether the Kept Indoors cut is right (the coverage run decides which of the rest are gaps, and whether some kept places could have a site instead: a farm in the highlands, a park as a plaza), and own sites outside VOID's streets (a casino hall on the shrine grounds, a market hall in TECH's plaza).

### Step 10. Areas (map scale)

**Decided:** areas merge map nodes, but only where the form is open, and they stay small.

* **Open forms make areas:** BIO highlands, TECH city, VOID city and town streets. Enclosed
  forms (BIO depths, TECH shrine halls, VOID interiors) stay one room per node, so the map keeps
  a rhythm of open areas and closed rooms.
* **2 to 4 nodes per area.** Big enough to feel like a world, small enough that pacing,
  objectives and the boss path still read.
* **Never in an area:** the Start, the Boss, the Exit, and unique rooms that seal (Lockdown,
  Holdout, Ambush, Siege, Gauntlet). They stay rooms off the area's edge.
* **The map graph is unchanged.** An area is a grouping over existing nodes, so seeds,
  objectives and the critical path are the same as without areas.

1. Map: a pass after `MapFactionPainter` groups neighbouring nodes of one reality and an open
   form into areas, following the rules above. Each node keeps its type, tier, objectives and
   encounter, and becomes a site of the area.
2. Layout: an area is placed as one large room. The doorways between its nodes become open
   thresholds inside it.
3. Encounters, room isolation, the pacing director and repopulation keyed to sites instead of
   rooms. Check every unique room type (Lockdown seals a site, not the whole area).
4. Culling inside an area by site (extending `RoomPortals`), and loading the highlands in
   chunks if frame time needs it.
5. Fog of war and the map screen: an area drawn as one space with its sites marked.

**Done when** a BIO valley holds two or three encounters in one continuous space, and pacing
and objectives still work.

**Status: in code, not yet run in Unity** (compiled outside Unity, tests not run; ROOM_GENERATION.md › 23).

**As built.** An area is not one large room but its rooms placed side by side with open
thresholds between them. Each map node keeps its own room, so everything keyed to rooms (the
encounter, pacing director, populator and repopulation, objectives, room culling, the fog of war,
labels and the Room Lab) is keyed to sites without a change: a site *is* a room. What makes them
one space is the threshold.

| Part | What | Where |
|---|---|---|
| 1. Map | `AreaPlanner`, at layout time (once each node's world is drawn, from its own seed layer): neighbouring rooms of one faction out in one open world (`WorldForm` › *Makes Areas*: BIO highlands, TECH city, VOID city and town) grow breadth-first into areas of 2 to 4 (`LevelBuildSettings` › *Areas*). Never the Start, Boss, Exit, an encounter (every sealing type, puzzles, shrines, hazards, spawners, haunts), a room two realities hold, the escape pod, a room pinned indoors or a landmark (`MapNodeType.JoinsAreas`); joined only along ordinary links on one deck. The graph is untouched | `Level/Layout/Areas/` |
| 2. Layout | An area's rooms are outdoors in its world (its places limited to those the world has a site for); its links are fitted door to door (`LevelLayout.JoinsDirectly`) and opened along the rooms' shared wall into a threshold up to 5 tiles wide (`AreaThresholds`), a chamfer and a tile short of either end. Each threshold tile is a doorway pair without a gate (`LevelDoorway.IsThreshold`); its walls and ceiling stand as high as the taller room and open to the sky where both are (`LevelThreshold`, `LevelLayout.CorridorTop`); no door, sign, danger glow, kit frame or lintel over it but the lower room's | `RoomPlacer`, `LevelLayoutBuilder`, geometry |
| 3. Encounters and pacing | Unchanged: sites are rooms, and encounter rooms never join areas | — |
| 4. Culling | Each threshold tile is a portal (`RoomPortals`), so a site is culled as a room is | — |
| 5. Map screen | Sites drawn as the rooms they are, touching; drawing an area's outline is left open | — |
| Tests | `AreaPlannerTests` (sizes, tree links, the rules, off, seeds), `AreaLayoutTests` (rooms outdoors and side by side, thresholds without gates, wider than a doorway) | `Tests/EditMode/Level/` |

**After the audit:** a room pinned to a place its world can't stand outside (a landmark, a place
it keeps indoors) never joins an area, and a room that won't stand outdoors once placed (no site
for its drawn place, or held smaller than its world's outside needs, as any outdoor room) leaves
its area, which splits where it stood (`LevelLayout.LeaveArea`). Before, such a room stayed in the
area's plan with its walls opened as thresholds, or was built outdoors with a place kept indoors.

Left open: a link the aligner could not fit door to door stays a routed hallway; a threshold is one
tile deep (a strip between two walls' worth of gap), not a seamless floor, and the ground either side
meets it at level 0; the map screen's area outline; streaming the highlands in chunks (only if frame
time asks).

### Step 11. Retune and update the design

1. Faction splits: TECH is now the most vertical and BIO's height comes from land and depth.
   Retune `FactionLeanings` (high ground, loops, dead ends) per form, not only per reality.
2. Room Sweep by form: each form should read its reality's priorities.
3. GDD: move Three Worlds Aboard from Proposed to Designed, and update More Faction Splits
   (layout and scale row) and Map Structure (areas).


**Status: in code and written, not yet run in Unity** (compiled outside Unity, tests not run).

**As built:**

| Part | What | Where |
|---|---|---|
| 1. Leanings per form | `WorldForm` › *Leanings* (with *Own Leanings*): a room built as a world leans as it (`FactionStyle.Leanings`, from the room's form wherever a style is made for a room). By the 60-30-10 rule among the first forms and among the second, and one High, one Medium, one Low in each world's approach. High ground keeps its reality's (TECH High, VOID Medium, BIO Low: BIO's height is its land and depth, not raised floor); light and ground cover too. Approach (fortification / loops / dead ends): Highlands M / H / L (crags to circle), Depths L / M / H (pockets in the dark), TECH City H / L / M and Shrine Grounds H / L / M (held ways in, its gates), VOID City L / M / H (alleys), Town M / H / L (houses to circle) | `WorldForm`, `FactionStyle`, `Data/Level/Worlds/` |
| 2. Room Sweep by form | Room Sweep › *By form*: each faction's rooms also built out in each of its worlds and reported as factions of their own ("BIO · Highlands") against its reality's priorities | `RoomSweep`, `RoomSweepWindow` |
| 3. GDD | Three Worlds Aboard moved from Proposed Concepts to Realities as designed, its What It Changes decided (areas, pockets, places, splits, shifts put off); More Faction Splits' layout and scale row decided; Map Structure's design and room isolation name areas; the open question answered | `Documentation/GDD.md` |
| Tests | `WorldLeaningsTests`: the balance by rank and within each world, high ground kept, a room built as a world leans as it | `Tests/EditMode/Level/` |

The values are a first cut from the worlds' descriptions; the sweep by form is what retunes them,
with play.

---

## 4. Decisions

| Decision | Outcome |
|---|---|
| Start now or verify first | Recommended: verify first (step 0). Open |
| Ground for highlands | **Heightfield mesh** in the level geometry (step 7) |
| VOID's dark | **Roofs and fog**; light from streetlamps, dumpster fires, candles and office lights (step 2) |
| Areas | **Merge map nodes**, open forms only, 2 to 4 nodes, never the Start, Boss, Exit or sealing rooms (step 10) |
| Do forms change seeded maps | Off until each form is verified, then on by default. Open |
| Reality shifts | **Put off.** When they come, a whole area shifts at once |

## 5. Risks

* **Cost.** Tile planners at highland size, and the NavMesh, sight readings and culling over
  large areas. Each step measures build time and frame time before it is called done.
* **Readability.** Large open spaces dilute the cover and concealment priorities. The Room Sweep
  has to read each form, not just each reality.
* **Scope.** Six forms, nesting, hosting every place and areas is a lot of work. Steps 1 to 3
  (form layer, atmosphere, VOID) are a useful stopping point on their own.

## 6. Research notes

How terrain is generated in games and terrain tools, and what this plan takes from it:

* **Noise, then shaping, then erosion.** Tools build a base from noise and then erode it, often
  in passes at large, middle and small scale ([Houdini heightfield erosion](https://www.sidefx.com/docs/houdini/heightfields/erosion.html),
  [Terragen: detail, warp, erode](https://planetside.co.uk/?p=1294995)).
* **Ridged noise for mountains, domain warping against regularity.** Ridged noise gives smooth
  plains and sharp ridges; warping the domain breaks the grid look of summed noise
  ([Galin et al., A Review of Digital Terrain Modeling](https://www.cs.purdue.edu/homes/bbenes/papers/Galin19CGF.pdf),
  [Three.js terrain lab](https://discourse.threejs.org/t/terrain-generation-lab-10-procedural-terrain-generation-erosion-algorithms/95345.md)).
* **The balance of scales matters more than the noise type**
  ([eroded terrain field notes](https://getbutterfly.com/procedural-eroded-terrain-in-three-js-theory-techniques-field-notes/)).
* **Layout first, terrain second.** Map the areas and paths, flatten under what is placed, clamp
  heights into plateaus, and generate paths between points of interest with ramps
  ([Unity terrain guide](https://unity.com/blog/video-game-terrain-guide),
  [heightmap generator with stamps and roads](https://github.com/andrehrferreira/Heightmap-Generator),
  [Survival Kids level layout](https://unity.com/blog/level-layout-and-terrain-workflows-in-survival-kids)).
* **Chunks share their edges; skirts only for level of detail.** Chunks sampled from one source
  match at their seams; skirts hide cracks between levels of detail
  ([Unity forum: skirts at seams](https://discussions.unity.com/t/how-to-join-skirt-to-lod-terrain-mesh-chunk-to-ensure-it-matches-at-seams/1537065)).
* **NavMesh per chunk** can be added and removed at runtime if the highlands ever need streaming
  ([Unity forum: connecting NavMesh chunks](https://discussions.unity.com/t/connecting-chunks-of-navmesh/698458)).
