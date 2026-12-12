# World Features

The plan for one system that builds a reality's recognisable elements, consistently, in every
world that uses them: VOID's noir alleys, vacant lots and main streets, BIO's castles, ruins,
villages and crypts, TECH's vertical city pieces and its shrines.

Status: **steps 1 to 10 in code** (compiled outside Unity, their tests run outside Unity; not yet run in Unity). Step 10 is being extended to section 3's items never built (the owner's call): VOID town's back lane, TECH city's frontages and barrier lines, the shrine's vermilion fences and BIO's bridge over a gully are in. TECH city's skybridges are in too (not the overpass the plan thought it had: a new deck between the plaza's galleries). Left: the items marked *Not done*. It follows the faction room rework
(`faction_room_rework.md`), whose eleven steps are written but not yet run in Unity. See
*Order* below before starting.

---

## 1. What exists, and the gap

The rework gave each reality two **worlds** (`WorldForm`) and a **space builder** for each world's
outside (an `IPlaceHost` structure rule). The things that stand *in* those spaces, though, are built
five different ways:

| Element | Built by | Where it lives |
|---|---|---|
| Cottage, keep, hamlet, ruins, camp | `HighlandSiteKind` assets on a `HighlandSite` | BIO highlands only |
| Town buildings (house, bar, police station…) | `BuildingPlan` on a `TownLot`, inside `TownStructureRule` | VOID streets |
| Alleys | a flag on `TownStructureRule` (*Alley Tiles*): a narrower gap, nothing in it | VOID streets |
| Empty lots | `TownStructureRule` › *Empty Lot Chance*: left bare | VOID streets |
| Shrine halls and the gate path | private code in `TerracedGroundsStructureRule` (`TryHall`, `LayPath`, `TryGate`) | TECH shrine |
| Shopfronts, bridges, galleries | `PavilionStructureRule`, `OverpassStructureRule`, `GalleryStructureRule` under `LayeredStructureRule` | TECH city |
| Dungeon and castle halls | `BuildingPlan` under `BuildingStructureRule` | BIO depths |
| Street lamps, candles, trees, benches | the world's *Dressing* (`RoomDressing`), spread by the furnisher | every world |

What that costs:

* **Nothing is reusable across worlds.** The highland's site kinds are the closest thing to an
  element system, but they only take a `HighlandSite`. A ruin can't stand on a VOID vacant lot or a
  TECH terrace, and a castle in a cave pocket or a camp in a city plaza would need copies.
* **The same code is written several times.** Rolling a building's size and shrinking it until it fits
  is in `HighlandSite.TryMiddleBuilding`, `HamletSiteKind.TryPut` and
  `TerracedGroundsStructureRule.RollSize`/`TryHall`. Standing a prop at a tile is in
  `CampSiteKind.TryStand` and `TerracedGroundsStructureRule.TryGate`. A wall run with gaps is
  `RuinsSiteKind.StandWalls`.
* **Ruins aren't a state.** `RuinsSiteKind` is one fixed shape (a broken square). There's no way to
  build a *ruined castle*, a *collapsed shrine* or a *burnt-out house*: "ruined" should apply to
  anything.
* **Order along a line has no home.** Gates every three tiles are hard-coded into the shrine rule.
  Lanterns along a path, fire escapes along a wall, lamp posts along a main street and crenels along
  a curtain wall are all the same idea: something placed along a path or edge at a spacing.
* **Composites can't be composed.** A medieval castle is a curtain wall, towers at its corners, a
  gatehouse facing the way in, a keep and a bailey. Today a castle is only the keep's floor plan.
* **Dressing has no idea of place.** A world's dressing spreads its props over the whole room, so a
  dumpster can't be put *in an alley*, a stone lantern *beside the gate path*, or a well *in a
  bailey*.

## 2. The system

```
WorldForm ─ Outside (space builder: Town, Highland, Terraced Grounds, Layered, Cave…)
              │  hands out sites, each of a slot kind
              ▼
          FeatureSet (per world): for each slot kind, which features by weight
              │
              ▼
          WorldFeature (asset): builds on one WorldSite with shared parts
              ├─ leaf features: Building, PlanBuilding, WallRun, Fixture ring, Camp…
              ├─ CompoundFeature: several parts on one site (a castle)
              ├─ RuinedFeature: any feature, then decayed (a ruined castle)
              └─ RouteFeature: things at a spacing along a path or edge (gates, lanterns, fire escapes)
```

### 2a. `WorldSite`: a piece of a world handed to a feature

`HighlandSite` generalised and moved to `Scripts/Level/Worlds/Features/`. It already has what every
feature needs: the structure, the area it may use, the way in, a shared list of what's built, and
the checks (`IsFlatAndClear`, `SpotsFor`, `TryBuilding`). Added:

* **Shape.** A rectangle (a town lot, a terrace, a chamber's bounds) or a centre and radius (a
  plateau). `Covers`, `Tiles`, `SpotsFor` work the same on both.
* **Slot** (`SiteSlot`): what kind of piece of the world it is, so a `FeatureSet` can say what goes
  where:

  | Slot | Handed out by | Example features |
  |---|---|---|
  | `Plot` | a highland plateau, a town lot, a terrace, a plaza bay | a building, castle, shrine, ruins, camp |
  | `Gap` | an empty town lot, a clearing with no building | a vacant lot, a churchyard, a raked garden, a stone circle |
  | `Lane` | an alley, a street, a gate path, a highland path | fire escapes, dumpsters and steam vents; lamp posts; gates and lanterns |
  | `Frontage` | a building's street face, a terrace's edge, a gallery's rail | stoops and awnings, shopfront signs, a balustrade, banners |
  | `Chamber` | a cave chamber, a building's room | a den, a crypt's rows, a shrine's altar |

* **Parts** (`SiteParts`, shared helpers, the duplicated code from section 1 in one place):
  `TryBuilding` (one room, rolled then shrunk to fit), `TryPlanBuilding` (a `BuildingPlan`, the
  keep's code), `TryWallRun` (a run of partition with gaps, a height per piece: the ruins' code),
  `TryFixture` (a prop stood at a tile and claimed: the camp's and the gate's code), `TryBlock` (a
  solid tower or column), `TryRaise` (an `ElevatedArea` with its way up: a tower top, a dais).
* **Piece log.** Every part records what it built (`SitePiece`: kind, tiles or edges, the fixture,
  the building), so a wrapper can change it afterwards. This is what makes `RuinedFeature` work on
  anything.

### 2b. `WorldFeature`: one element, data-driven

`HighlandSiteKind` renamed and widened (`TryBuild(WorldSite, HostedPlace?, RandomStream)`,
`CanHost`, `DisplayName` as now) plus:

* `Slots`: the slot kinds it accepts (a castle a `Plot`, a fire-escape run a `Lane` or `Frontage`).
* `Footprint`: smallest and largest size, so a builder can tell before trying whether it fits.

The five existing kinds become features unchanged (Building, Keep → `PlanBuildingFeature`, Hamlet,
Ruins, Camp). Their asset files keep their GUIDs (class and file are renamed together with the
.meta, so saved assets still resolve).

### 2c. Composition

* **`CompoundFeature`**: an ordered list of parts, each a feature with an **anchor** on the shared
  site: `Centre`, `Corners`, `Perimeter`, `FacingWayIn`, `Back`, `Along` (a lane). All parts
  draw from the same site and see what earlier parts built. A castle is one asset of parts, not a
  class.
* **`RuinedFeature`**: wraps any feature. After the inner feature builds, it goes through the piece
  log: a share of wall edges taken out (never ones the room needs to stay whole, the check the ruins
  already use), the rest cut to ragged heights, roofs dropped (a building becomes an open shell),
  blocks cut down to stumps, rubble fixtures where pieces fell. Draws from its own stream, so the
  intact version of the same seed is unchanged. *Ruined Castle*, *Burnt House*, *Collapsed
  Shrine* and *Fallen Tower* are each one asset.
* **`RouteFeature`**: fixtures at a spacing along a lane or a frontage, on one side, both sides or
  overhead. Settings: prefab(s), spacing, first offset, maximum, side, clearance kept free (the
  gate's `Access` tags), and whether it only stands where the lane runs straight. The shrine's gate
  path moves onto it, with the same draws.

### 2d. `FeatureSet`: one vocabulary per world

A ScriptableObject per world (`VoidCityFeatureSet`, `BioHighlandsFeatureSet`…) holding, per slot
kind, the features by weight, plus how many of each slot get one (a share, or a count per 64 tiles,
as the leanings are measured). Every space builder that takes a `FeatureSet` asks it rather than
holding its own list (`TownStructureRule` › *Lots*, `TerracedGroundsStructureRule` › *Halls*,
`HighlandStructureRule` › *Features* move onto it, each with `FormerlySerializedAs` or a
one-time migration).

This is what makes the worlds consistent: what a world is made of is read off one asset, the Room
Lab's *Coverage…* gains a column per feature (how often it stood, how often it failed to fit), and a
test can check that every feature in a set fits at least one slot its world's builder hands out.

The set also decides **which reality a feature belongs to**. A feature asset is shared freely (a
`RuinedFeature` of VOID's house and one of BIO's chapel both point at the same decay settings), but
only the reality's own sets list its elements, so castles never appear in VOID's streets.

## 3. The vocabularies

Placeholder props stay basic shapes (the prototype's rule); each line is a feature asset. Items
marked *new* need a new feature class or prefab.

### VOID: city and town (noir, then horror)

| Slot | City | Town |
|---|---|---|
| `Plot` | office block, police station, bar, diner (existing plans), tenement *new plan*, a tower with lit windows high up (art) | house with a porch and fenced yard *compound*, church, corner store, diner, gas station *new plan* |
| `Gap` | **vacant lot**: chain-link fence runs (low wall run, see-through: concealment no, cover no), rubble, a burning barrel, a car wreck | **empty lot**: long grass (concealment), a rusted swing set, a fallen fence; **churchyard**: headstones in rows (low cover) round the church |
| `Lane` (alley) | **noir alley** *route*: fire escapes on both walls every 3–4 tiles (wall fixtures; climbable once walkable decks land), dumpsters (cover), steam vents (a puff of concealment), one sign light over the alley, puddles; a **dead-end alley** variant closed by a fence, tied to VOID's Dead ends leaning | **back lane**: trash cans, a clothes line, a lone porch light |
| `Lane` (street) | lamp posts every 4 tiles, a newsstand or phone booth at a corner, hydrants, a parked car per block | main street: lamp posts, a water tower at the end, a bench outside the diner |
| `Frontage` | stoops, awnings, a neon sign per bar | picket fences, porches, a mailbox per house |

### BIO: highlands and depths (medieval wild)

| Slot | Highlands | Depths |
|---|---|---|
| `Plot` | **castle** *compound*: curtain wall (full-height wall run round the plot, gap at the gatehouse), corner towers (blocks, a ladder up inside one to a raised top with battlements: `LedgeGuards`), gatehouse facing the way in (portcullis fixture over the gap), keep (the existing castle plan, hosts the place), bailey (open ground: a well, a cart, a stable lean-to); **watchtower** (one tower and a ladder: BIO's high ground); **abbey** (chapel plan, cloister of pillars round a garth); hamlet, cottage (existing) | great hall (castle plan), **crypt** *new plan*: sarcophagus rows as low cover, ossuary niches |
| `Gap` | **ruins**: `RuinedFeature` of the castle, the abbey, the watchtower or a cottage (the current broken square stays as *Ruined Cottage*); **stone circle** (a ring of standing stones: cover all round, a dais in the middle); camp (existing) | **den** or **nest** (bones, a straw bed, in a cave chamber: where the food chain sleeps); a collapsed passage (`RuinedFeature` of a corridor) |
| `Lane` | waymarker stones, a wooden bridge over a gully, a fence along the path near a hamlet | torches along the passage (the existing `TorchStand`) |
| `Frontage` | banners along a curtain wall, crenels | iron sconces, chains |

### TECH: vertical city and shrine grounds (Japan perfected)

| Slot | City | Shrine grounds |
|---|---|---|
| `Plot` | **tower core**: a block rising the room's height with a lift (the existing lift) and a raised landing; **transit platform**: a raised strip, barriers, a timetable sign; shopfronts (existing pavilions) | hall (existing), **pagoda**: a tiered tower (stacked fixtures, a stair to its first tier), teahouse, bell tower *new* |
| `Gap` | **rooftop garden** (a small shrine-set gap: a pocket of the other world at feature scale), a public plaza with a fountain | **raked garden**: low stones as cover in the gravel; **purification fountain** at the path's foot; **ema wall** / offering terminal |
| `Lane` | **skybridge** (the existing overpass as a feature), signs and kiosks at intervals, barrier lines | **gate path** (the existing gates, now a route), **lantern avenue** (stone lanterns in pairs every 2 tiles, both sides), a guardian pair at the top step |
| `Frontage` | gallery rails with signage, vending machines along a wall | vermilion fences along terrace edges |

## 4. Rules every step follows

* **Seeded output.** Every step that moves code (rename, extract) keeps every existing seed's
  build the same, checked by a test that builds the same rooms before and after. New features draw
  from new streams (`RandomStream` layers: `feature`, `decay`, `route`) and new sets are opt-in
  per world.
* **Serialized data.** Renamed classes keep their GUIDs (file and .meta move together); renamed
  fields use `FormerlySerializedAs`. Shipped assets are migrated, never silently emptied.
* **Plain C#.** Features are ScriptableObjects that only hold data and call plain C# parts;
  `WorldSite` and `SiteParts` have no Unity lifecycle. EditMode tests for each part and for each
  shipped compound.
* **Gameplay checks stay where they are.** Every part builds through `RoomStructure`'s existing
  checks (room stays whole, routes and doorway fronts open), so the posts, cover, concealment and
  sight planners read features as they read anything else.
* **Docs.** Each step updates ROOM_GENERATION.md (a new section, *World features*), SETUP.md (new
  assets), FEATURES.md (what the player sees) and TASKS.md (Verify).

## 5. Steps

Each step is its own commit and can be stopped after.

1. **Generalise, no visible change.** `HighlandSite` → `WorldSite`, `HighlandSiteKind` →
   `WorldFeature`, `HighlandSiteChoice` → `FeatureChoice`; move to `Worlds/Features/`. Extract
   `SiteParts` from the duplicated code (`TryMiddleBuilding`/`TryPut`/`RollSize`, `TryStand`/`TryGate`,
   `StandWalls`). Existing tests (`HighlandSiteTests`, `HighlandTests`) pass unchanged; an added test
   checks that highland and shrine rooms build the same for a set of seeds.
   **As built.** Done as planned, with three differences:
   * Only the parts that already had two users were extracted: `SiteSize` (roll a size, hold it
     to a building's least, turn it, shrink it a tile at a time) now serves every feature, the
     shrine's halls, the pavilions and the pocket; `WorldSite.TryBuildingRound` (the hamlet's) and
     `WorldSite.TryStandProp` (the camp's) became site parts. The ruins' wall run and the shrine's
     gate stay where they are until their second user arrives (steps 3 and 6), so nothing is
     shared before it is needed.
   * `HighlandStructureRule` › *Site Kinds* is now *Features* (`_features`, each `Feature` and
     `Weight`); the one asset using it, `BioHighlandsStructureRule`, was migrated in its file, so
     no `FormerlySerializedAs` is needed.
   * `WorldSite.Covers` and `Tiles` were never called and are gone.

   Checked outside Unity: the runtime compiles with no new errors; 240 builds (the shipped highland,
   shrine grounds and TECH plaza, 40 seeds, with and without a hosted place) come out identical to
   the commit before, field by field; the structure tests pass (68, one needs Unity).

2. **Sites from every builder.** `TownStructureRule` hands its lots out as `Plot`s, its empty lots
   as `Gap`s and its alleys and streets as `Lane`s; `TerracedGroundsStructureRule` its terraces as
   `Plot`s and its gate path as a `Lane`; `CaveChamber` as a `Chamber`. With no `FeatureSet`
   assigned they build exactly as today.
   **As built.** With step 4's `FeatureSet` brought forward, since sites with nothing to read
   them would be dead code:
   * `SiteSlot` is Plot, Gap, Lane, Alley and Chamber (Frontage waits for a builder that hands one
     out). `WorldSite.Round` (a plateau) and `WorldSite.Area` (a lot, a stretch of way, with its
     `Path`) replace the constructor; `WorldSite.WayInto` is the one way-in fallback.
   * `FeatureSet` (`SlotFeatures`: features by weight, an open weight, a most per room) with
     `Pick` and `BuildOn`. The highland reads its Plot features from `BioHighlandsFeatureSet`
     (its old list and open weight, moved into the new asset) with the same draws.
   * The town hands out its empty lots (a lot left open by chance, or one no plan could build on)
     as Gaps and every stretch of way between two lots as an Alley or a Lane, its path down the
     middle; a way's site has no buildings of its own to keep clear of, since it runs between them.
     The margin streets round the edge are the way in and are not handed out.
   * The shrine grounds hand out the gate path as a Lane. Their courtyards, and a cave's chambers,
     come from `OpenGroundStructureRule`, a layer that finds the open ground any world leaves
     (`OpenGround`), rather than from code in each builder; the cave rule is unchanged.
   * Town, shrine and open-ground features build from streams of their own (`random.Fork`), so the
     buildings are as without them. No shipped asset lists a set but the highland, so nothing new
     appears in play yet: that is step 4.

   Checked outside Unity: 400 builds (the shipped highland, shrine grounds, TECH plaza and VOID's
   city and town streets, 40 seeds, with and without a hosted place) identical to step 1;
   `WorldSiteTests` (9) pass; the runtime compiles with no new errors.

3. **`RouteFeature`**, and the shrine's gates move onto it (same draws, test as in step 1). Then
   the **noir alley** and the **lantern avenue** as the first new routes.
   **As built.** `RouteFeature` with `RoutePiece`s in three stances: Over (gates, taking no
   floor), Against Wall (on a tall wall beside the path, never a door or a doorway's front, set back
   with `PropWallClearance.WallSpot`, now shared with the hallway's wall pieces) and Beside (props
   of a height beside the path, in pairs or taking turns between sides, never on a route and only
   where the room stays whole). The path is never taken, so a lane stays a way through and what
   lines it is cover along it. The shrine rule's `_gate`, `_gateSpacing` and `_maxGates` became
   `TechGatePathFeature` in `TechShrineFeatureSet`, laid right after the path as the gates were,
   so the shipped grounds build exactly as before. Checked outside Unity as the earlier steps.

   **The first routes in play.** TECH's gate path gained a lantern avenue: pairs of a new
   placeholder `ShrineLantern` (1.2 m, low cover to match its height) every 2 tiles, laid after the
   gates so they never take a gate's posts; the shrine still hosts its place in every room with
   the same halls. VOID's city alleys (`VoidCityFeatureSet`): most dark, lined with pipes and a
   breaker panel against their walls, one in six lit by a single lamp; they take no floor, so the
   alleys stay open flanks and every building and wall stands where it did (only fixtures added).
   Dumpsters and fire escapes wait: a one-tile alley has no floor beside its path, and a fire
   escape needs art and walkable decks.

4. **Shipped sets** (the `FeatureSet` itself came in step 2): VOID's city and town sets first
   (vacant lot, noir alley, dead-end alley, churchyard), an Open Ground layer in the shrine's and
   the cave's outside, and *Coverage…* listing features.
   **As built.** `CampFeature` became `ClusterFeature` (a centre prop and pieces in a ring or in
   rows, camps identical), so most set pieces are one class and data. `DeadEndFeature` closes one
   end of an alley (never one a route runs through), a burning barrel at its back: it gives VOID's
   dead ends a place at street scale and finally gives bins somewhere that blocks no way through.
   Shipped: BIO highlands' stone circle, BIO depths' survivors' camp (an Open Ground layer in the
   cave, chambers of radius 2 or more, about every other cave), TECH shrine's fountain court and
   raked garden (its outside now Layered: grounds, then Open Ground), VOID city's dead-end alley and
   burnt-out house (a VOID `RuinsFeature`), VOID town's burnt-out houses and graveyard (new
   placeholder `Headstone`). `ShippedFeatureSetsTests` builds each feature of each shipped set alone
   in its world and checks it stands. Measured outside Unity: every room stays whole and hosts its
   place as before; per room the town gains about 10 walls of burnt-out shell and 6 headstones,
   the city 1.2 dead ends, the shrine one or two courtyards; the open-ground search costs 1–4 ms a
   room. The Room Lab's *Coverage…* listing features came after: every feature a site tries is
   noted on the room (`WorldSite.TryBuild` → `RoomStructure.Features`), and the coverage report
   ends each world with a table of its features, how often tried and stood (`FeatureTally`).

5. **Piece log and `RuinedFeature`.** *Ruined Cottage* rebuilds today's ruins look from a cottage;
   the old `RuinsSiteKind` stays until the owner prefers the new one (its output differs).
   **As built.** Differently from section 2a in one way:
   * The piece log (`SitePieces`) is not written by each part. `WorldSite.TryOnCopy` builds the
     feature on a copy of the room and reads what it added (walls, columns, props on a tile of
     their own, the spots it noted) as the difference from the room before. Every feature,
     present and future, has a log without reporting anything, and the parts stay as they are.
     Doorways, spaces with their roofs and raised ground are not carried; a wrapper builds its
     own from what is there.
   * `RuinDecay` (share standing, ragged heights, stumps) is the ruins' wall and stump code, shared
     by `RuinsFeature` (fields moved into `_decay`, its two assets migrated, output identical) and
     `RuinedFeature`, which stands the log's walls (inner ones too) in broken runs that divide
     nothing, its columns and outline corners as stumps, a share of its props. The feature
     underneath draws from the site's stream as its intact version would; the decay from a stream
     of its own. No rubble yet: the only rubble prefab is ankle-high, and a tile that blocks the way
     without being cover only gets in the fight's way.
   * Shipped: `BioRuinedCottageFeature` and `BioRuinedKeepFeature` in the highlands' Plot list
     (weight 1 each, beside the old ruins, which stay until the owner decides), and VOID's
     `VoidBurntHouseFeature` is now a ruined `VoidHouseFeature` (the town's house plan): its
     inner walls fall too, so a burnt-out house reads as rooms rather than a square.
6. **`CompoundFeature`** and the **castle**, **watchtower** and **abbey**, then their ruined
   versions. Needs a tower top reached by a ladder: the existing `LedgeLadder` and `ElevatedArea`.
   **As built.** The system is in; the castle and watchtower are not shipped, because of what
   the highlands' ground allows:
   * `CompoundFeature` (parts at `SiteAnchor`s on one outline, `WorldSite.Part` sharing what is
     built, the first part the core that hosts), `WallFeature` (a wall round the outline, a gate
     toward the way in) and `TowerFeature`, now `RaisedFeature` (an `ElevatedArea` island two or more levels up, a parapet
     or railing, one long flight and a `LedgeLadder`). The ladder is a second way up: the room's
     reachability counts only stairs, so a tower climbed by a ladder alone would be refused.
     `SiteOutline` holds the outline's edges and the wall run, shared with the ruins (output identical).
   * **Raised floor only stands on level 0** (`RoomStructure.TryAddElevations`), and a highland's
     plateaus stand on its hills: no tower stood in 80 highland rooms. And a plateau is flat only
     about 5 × 5 tiles, where a castle (keep, curtain wall, corner towers) wants 11 × 11. So the
     castle is shown to build by a test on flat ground, and in the highlands only what fits ships:
     a **walled farm** (a cottage, or the place, in a yard wall). VOID's town, flat at level 0,
     gets a **water tower** on its empty lots (railing round the top: a vantage with no cover).
   * Not done: the abbey (its cloister needs a colonnade part) and ruined towers (the piece log
     doesn't carry raised floor). Owner's call (plan › Decisions): castles and watchtowers on the
     highlands need either raised floor on ground (`TryAddElevations` and the ground mesh) or the
     highland to plan them into its ground as it does its crags, and larger plateaus for a castle.

   **Completed** (the owner chose raised floor on any ground and an occasional great plateau):
   * `RoomStructure.TryAddElevationOn`: a feature's raised floor on flat floor of any level, its
     top its rise over it; the rules' own areas still stand on level 0 only, so their output is
     unchanged. `RoomLevels` puts back the level and ground an area was laid on when it is taken
     back; tiles under raised floor and its stairs stop being rolling ground.
   * **Watchtower** (`BioWatchtowerFeature`, 2 × 2, three levels up, parapet, flight and ladder) in
     the highlands' Plot list: about one room in four has one.
   * **Great plateau** (`HighlandStructureRule` › *Great Plateau Chance* 0.3, *Half Width* 5): the
     site farthest from the way in that has room for an 11 × 11 square within 4 tiles is moved
     there and flattened as a square, never a crag; the sites crowding it are left out
     (`HighlandSkeleton.ClearedRound`) and it is handed out as a new slot, `Grounds`, so a castle is
     only tried where it fits. Rolled from its own stream: rooms without one build as before.
   * **Castle** (`BioCastleFeature`, the set's Grounds): a 5 × 5 keep of the castle plan (it hosts
     the place: its great hall), a 4 m curtain wall with a two-tile gate toward the way in, up to two
     corner watchtowers. In 26 of 80 highland builds (36 × 24 and 48 × 36 alike), every room whole
     and hosting as before; the place is in the keep whenever the castle stands on the host site.
   * **Abbey** (`BioAbbeyFeature`, Grounds weight 1 beside the castle's 2): an Abbey Church (the
     Chapel place, hosting the room's own) inside a cloister, `ColonnadeFeature`: columns 3.5 m tall
     every second tile round the outline, cover to dodge between, never a wall.
   * **Ruined towers**: the piece log (`SitePieces`) now carries raised floor with the level it
     stood on, and `RuinDecay.TryStandRaised` stands it cut down lower (a level or more), its flights
     to match, its guard gone where it can be mantled, its ladders fallen. Shipped: a ruined castle
     (Grounds, weight 1) and a ruined watchtower (Plot, weight 1). The ruins that existed before carry
     no raised floor and build exactly as before.
   * Measured outside Unity (80 builds at 36 × 24): castles in 17, abbeys about 1 in 13, every room
     whole and hosting as before.
7. **TECH's pieces**: tower core, transit platform, pagoda, raked garden, purification fountain.
   **As built.** The raked garden shipped in step 4; the rest built on what the worlds' ground allows:
   * `TowerFeature` became `RaisedFeature` (one class for raised floor on a site) and gained
     `Flights` (Toward, or Both Ends: a platform walked across), a `Core` (solid block the room's full
     height along a side without stairs, behind the top where it fits, else beside:
     `RoomStructure.TryAddBlocks`, all or none, `RemoveBlocks` if the top then can't stand) and a
     piece `On Top` (on the top's middle, through `RoomStructure.StandFixture`, now the one way a
     prop is stood on a claimed tile). A one-level top is allowed; the ladder only goes up two or more.
   * **TECH's city plaza is terraced lanes** (0-1-0, stair landings every six tiles), and raised
     floor only stands on level 0, so its pieces stand on the level-0 lanes. Squares of open ground
     there are 5 × 5 at most and round, too tight for a top, its stairs and a core; so `OpenGround`
     gained **strips** (`OpenGroundShape.Strips`: long narrow areas with a path down them, longest
     first and nearest the room's middle among equals), and the city's set builds on 2 × 9 strips as
     Lanes: a **transit platform** (2 × 5 a metre up, half-wall barriers, steps at both ends, a kiosk
     on it) or a **tower core** (2 × 2 top three levels up, a 2 × 2 core block behind it, one long
     flight). One a room; every plaza room gets one (45% platforms, 55% cores over 80 builds). A
     Gap layer adds the shrine's fountain court in an open corner now and then. The lift the plan
     names for the core came after (see below).
   * **Pagoda** in the shrine's courtyards (Gap, weight 1): a 3 × 2 dais a metre up behind a parapet,
     one step up from the way in, a 5 m placeholder `Pagoda` (tiered roofs) on its middle as high
     cover. A 3 × 3 dais never fitted a courtyard (round sites of 5 × 5); it stands in about one
     shrine room in twenty, as most courtyards are on the terraces, off level 0.
   * **Purification fountain**: a fourth piece of `TechGatePathFeature`, one `Fountain` beside the
     path from its first straight tile on, laid after the gates and lanterns so they stand as before:
     every shrine room, about four tiles in.
   * **The core's lift** (added afterwards): a lift's shaft is now data of its own (`LiftShaft`;
     a gallery's is one, `Gallery.Lift`, and builds as before), placed by `RoomStructure.TryAddLift`
     against something solid, boarded from the raised top at the top and from the floor at the
     bottom. `RaisedFeature` › *Lift* lengthens the core a tile so the shaft fits in the corner; the
     tower core's landing is now 2 × 1 so core, landing, shaft and flight fit a 2 × 9 lane strip. Every
     tower core has its lift; rooms stay whole. Geometry compiled only: Unity to check.
   * Open Ground layers now find their sites one at a time and stop once their slot has had its
     most (`FeatureSet.BuildOn(slot, …)`), so the shrine's and cave's builds are unchanged but a room
     isn't searched further than it builds.

   Checked outside Unity: every world but the TECH plaza and shrine builds identically to step 6
   (highland, VOID city and town streets, cave: 400 builds); plaza and shrine rooms stay whole and
   host as before (80 builds each); `RaisedFeatureTests`, `WorldSiteTests` (strips, stopping when
   full) and `ShippedFeatureSetsTests` (now with TECH's city) pass. Plaza build 7.6 → 9.1 ms (30 × 24),
   18.5 → 20.2 ms (36 × 36).
8. **Depths' pieces**: crypt plan, den and nest.
   **As built.** The crypt is a building, not a feature: the depths' outside builds a whole room as
   one building already (`BuildingStructureRule`: dungeon, castle halls), so the crypt is a third
   plan there and its contents come from the world's set:
   * `SiteSlot.Vault` (appended): a room of a building no place furnishes. `BuildingStructureRule`
     › *Features* hands each bare room out as a Vault site (its way in the room's doorway from the
     hall) once the building stands, from a stream of its own (`vaults`), so the building, its
     rooms and the hosted place are as without it. Dungeon and castle halls have no bare rooms and
     no set, and build as before.
   * **Crypt** (`BioCryptBuildingPlan`, `BioCryptBuildingStructureRule`, weight 1 beside the cave's 2
     and the dungeon's and castle's 1 in `BioDepthsStructureRule`): a one-tile aisle under 2.4 m
     doorways, a Sanctum (Chapel) across the far end that the room's place takes, Burial Vaults
     filling both sides. `BioDepthsFeatureSet` › Vault: `BioBurialVaultFeature` (a cluster in rows:
     2–4 new placeholder `Sarcophagus`, 1 m, low cover) weight 3, open 1 (an empty vault).
   * **Den** and **nest** (`BioDenFeature`, `BioNestFeature`) in the cave's chambers beside the
     camp, weight 1 each (open 3, one a room): a `StrawBed` (0.3 m, seen over) or a `Nest` (a ring
     of twigs 2.4 m across, 1 m: low cover) with `BonePile`s (0.6 m) round it. New placeholders.
     Caves with a chamber piece: 38 → 64 in 80 (30 × 24); the camp is half as common as before.
   * Fixed on the way: a cluster's ring and rows were not held to their site (`WorldSite.InBounds`
     now), so a narrow vault's rows reached through its wall into the sanctum. No shipped site of
     any other world was affected (identical builds).
   * **Ossuary** (`BioOssuaryFeature`, Vault weight 1 beside the burial vault's 3): 3–5 new
     placeholder `OssuaryNiche`s (2 m) against a vault's walls. `ClusterLayout.Walls` stands a
     cluster's pieces against the site's tall walls (never a doorway), pushed back to the wall
     (`WorldSite.TryStandPropAgainstWall`); the wall check is `WorldSite.HasTallWall`, moved out of
     `RouteFeature` so both use it (routes build identically).
   * **Torches along the passages**: `WaysInStructureRule`, a layer last in the cave, hands each
     doorway's walkway to the centre out as a Lane; `BioPassageTorchesFeature` (a route: `TorchStand`
     beside the path every 5 tiles, 2 at most, alternating sides) stands on about half of them
     (open 1, two a room). About 2 torches a 30 × 24 cave; other layers build as before.
   * **Collapsed passage** (`CollapseFeature`, `BioCollapsedPassageFeature`; the owner's call: cover
     height and mantled over): not a `RuinedFeature` of a corridor (the cave has none), but a bank
     of new placeholder `Rockfall` (1.1 m, flat on top) across a way in where its open floor is 3–5
     tiles across, one tile at a side left open. Low cover across the passage; the player mantles
     it (a shortcut), enemies walk round through the gap. Lane weights now torches 2, collapse 1,
     open 1 (torches as often as before). About one cave in three has one; caves 12 → 14 ms.
   * Not done, by the owner's call: sleeping creatures in a den or nest.

   Checked outside Unity: every other world builds identically (highland, shrine, plaza, shrine
   outside, VOID's city and town streets: 480 builds); depths rooms stay whole and host as before
   or better (36 → 38 of 40 at 30 × 24); crypts 2.3 ms at 30 × 24 with about 24 sarcophagi; caves
   unchanged in time (about 12 ms). `DepthsTests` (new: the crypt's vaults and sanctum; a building
   with no set leaves its bare rooms bare) and `ShippedFeatureSetsTests` (now with the crypt; a set
   shared by several outsides needs each feature to stand in one) run outside Unity.
9. **Room Sweep by feature**: what each feature does to the fight-room mix (cover, concealment), so
   a vocabulary can be tuned toward its reality's priorities.
   **As built.** A section of the Room Sweep's report, not a sweep of its own: every swept room
   already notes the features its sites tried (`RoomStructure.Features`, step 4's coverage), so
   each `RoomSweepResult` keeps the ones that stood (`Features`, named as the coverage names them:
   `FeatureTally.Label`), and *By feature* (`FeatureEffects`) reads them per world: the share of the
   world's rooms a feature stood in, its stands per room, and, on concealed, covered, hazard and
   narrow %, exposure, sightline and miss, rooms with it less rooms without it. The comparison is
   place by place (a place sets a room's size and layout, which move every measure; a camp that only
   fits wide caves would otherwise be credited with their width): each place's difference of
   medians, then the median of those, over the places with rooms both ways (the *Places* column).
   It is a comparison of rooms, not a counterfactual: rooms differ in more than one feature, so
   small differences are noise. Run with *By form* on (worlds only appear then) and enough seeds
   that most places have rooms both ways. `FeatureEffectsTests` (outside Unity, with stand-ins for
   the result's readings); the report and window compiled outside Unity, not run: no numbers yet.
   Tuning from it (a world's `FeatureSet` weights toward features with a miss below 0) is the
   owner's, once a sweep has run.

10. **The vocabularies left** (section 3), the thinnest world first, a world per change.
   **VOID's streets, as built.** Its streets (Lane sites) had nothing on them and its city's empty
   lots only a burnt-out house:
   * `VoidStreetFeature` (a route, in both VOID sets' new Lane slot, weight 1, open 1, three a
     room): new placeholder `CarWreck` (2.8 × 1.6 m, 1.2 m: low cover) beside the way every 5 tiles,
     two at most, taking turns between sides, then one `StreetLamp` beside it. The way itself stays
     free. Lanes are handed out after the town's empty lots and alleys, so those build as before
     in the town (the city's empty lots now draw from a longer list).
   * `VoidVacantLotFeature` (a cluster, city Gap weight 1 beside the burnt-out house): a
     `BurningBarrel` with one or two car wrecks round it.
   * Measured outside Unity (80 builds each): every room whole and hosting; per 36 × 36 room about
     2.5 cars and 2.5 more lamps (on top of the dressing's 1–2); 30 × 24 about 1.7 cars. Every world
     but VOID's streets builds identically.
   **TECH's city, as built.**
   * Ways in became a slot of their own first (`SiteSlot.WayIn`, appended): `WaysInStructureRule`
     handed them out as Lanes, the slot the city's lane strips (platforms, tower cores, one a room)
     already use, so the city could not line its ways in with anything else. The depths' set moved
     its torches and collapse to Way In in its file; every world built identically (560 builds).
   * **Roof garden** (`TechRoofGardenFeature`, Gap weight 1 beside the fountain court's 1): a
     cluster, a `ShrineLantern` among rows of `Bush`es (1.1 m, low cover) and `RockSmall`s.
   * **Kiosks along the ways in** (`TechKioskRowFeature`, a route on the new Way In slot, weight 1,
     open 1, two a room, read by `TechCityWaysInStructureRule`, the plaza's last layer): a `Kiosk`
     (1.1 m) and up to two `VendingMachine`s (2 m) beside the way.
   * Measured outside Unity (80 builds each): rooms whole and hosting as before; the plaza's walls,
     raised floor and shopfronts identical. Gap pieces a room 0.88 → 0.97 (garden 0.57, fountain
     0.40). Kiosk rows about 1 a 36 × 36 room, none at 30 × 24: there the ways in met the raised walk
     at a bare ledge. That was a terrace bug (a doorway's landing in a raised lane never got its
     flight), fixed after: kiosk rows now about 0.95 a 30 × 24 room and 0.52 a 36 × 36 one (the
     landing's stair takes a tile of the way).
   * **Signs** (added after, at the owner's call): a new placeholder `SignGantry` (posts either side,
     a lit panel 2.55 m up) as the kiosk row's first piece, Over the way like a shrine gate, every 4
     tiles, two at most: about 1.8 a wide plaza room, the kiosks and vending machines as often as
     before.
   * The **skybridge** came later, as its own change (below): the plan thought `OverpassStructureRule`
     built one in the city, but it never ran there.

   **TECH's shrine, as built.**
   * The **teahouse** was already there: it is one of the grounds' halls (`TerracedGroundsStructureRule`
     › *Halls*: Shrine Hall, Teahouse, Gift Shop), so nothing was added for it.
   * **Guardian pair**: `RoutePiece` gained *From End* (walk the path from its far end back), and
     `TechGatePathFeature` a fifth piece, a pair of new placeholder `GuardianStatue`s (1.2 m, low
     cover) beside the path a tile short of where it arrives at the top hall's door, or the first
     straight tile back. Laid after the gates, lanterns and fountain, so those stand as before.
   * **Bell tower** (`TechBellTowerFeature`, courtyard Gap weight 1): a cluster, a new placeholder
     `BellTower` (a bell 2 m tall under a roof on four posts: high cover) with a lantern either side.
     A one-tile piece rather than raised floor: a dais the size of the pagoda's fits a courtyard in
     one room in twenty.
   * Measured outside Unity (80 builds each, 26 × 26 and 32 × 32): rooms whole and hosting as
     before; the grounds' halls, walls and other pieces identical. Guardians in 86% and 100% of
     rooms, 2–6 tiles from the hall (mostly 2–4); bell towers 0.09 and 0.25 a room.

   **BIO's highlands, as built.** Their paths were kept clear but handed out to nothing:
   * `HighlandStructureRule` now hands out each stretch of path outside the buildings (3 tiles or
     more) as a Lane, after the sites are built, from a stream of its own (`paths`), so the land,
     sites and buildings are as without them. `WorldSite.Along` (a path as a site) came first, in
     its own commit, shared by the shrine's gate path, the ways in and these.
   * **Waymarkers** (`BioWaymarkersFeature`, Lane weight 2): a new placeholder `Waymarker` stone
     (1.1 m, low cover) beside the path every 4 tiles, two at most, taking turns between sides.
   * **Fence** (`BioFencedPathFeature`, weight 1, open 1, three a room): pairs of `LowWall` (0.9 m)
     either side of up to three straight tiles in a row. Not tied to a hamlet: the plan's "near a
     hamlet" would need the path to know which sites it joins, and a fenced stretch reads as farmland
     anywhere on the highlands.
   * Measured outside Unity (80 builds each, 36 × 24 and 48 × 36): rooms whole and hosting as before;
     everything but the new pieces identical. About 1.5–2.1 waymarkers and 2.5–3 wall pieces a room.
     The paths are straight lines between sites (Bresenham), so only their stretches along a row or
     column get anything: a route stands only where the path runs straight through a tile.

   **VOID town's overgrown lot, as built.** The piece that hides without taking the floor was
   already there in part: `ConcealmentPatchSmall` (walk-through foliage with a `ConcealmentZone`,
   about a tile) is the dressing's, and gates already stand as fixtures that claim nothing.
   * `ClusterPiece.WalkThrough`: a cluster's piece laid with `WorldSite.TryLay` (free floor off
     the doorways' fronts and the centre, of the centre's level, claimed by nothing, tagged Access
     so furniture keeps off it) instead of stood as a prop.
   * `RoomTraitMeasure` counted concealment from furnished props only, so grass laid by the
     structure would have hidden the player but read as no concealment to the room's reading, the
     stealth route and the Room Sweep. It now counts the structure's fixtures too (concealed and
     hazard floor alike); no shipped fixture concealed before, so no other room reads differently.
   * **Overgrown lot** (`VoidOvergrownLotFeature`, town Gap weight 1): 10–14 pieces in rows a tile
     apart, mostly grass, a `LowWall` or two (a fallen fence). No swing set: it would be a new
     placeholder that adds nothing to the fight a fence doesn't.
   * Measured outside Unity (80 builds each): rooms whole and hosting; the town's buildings
     identical, its empty lots re-picked; an overgrown lot in about half of 36 × 36 rooms (0.12 at
     30 × 24), about 10 grass tiles each, almost none on a walkway.

   **VOID's frontages, as built.**
   * `SiteSlot.Frontage` (appended). `TownStructureRule` records the side each building's front
     door was written on (the side it already chose; no new draws) and hands out the strip of way a
     tile out along that wall as a Frontage, last among its sites, so the lots, alleys and streets
     build as before.
   * The front wall is a tall wall beside the strip, so a route's Against Wall pieces line it with
     no new code: they take no floor and never stand on the door or its front.
   * **Neon** (`VoidNeonFrontFeature`, city Frontage weight 1, open 2): a new placeholder
     `NeonSign`, emissive, no light. **Porch light** (`VoidPorchLightFeature`, town, weight 1, open
     1, three a room): a `StreetLamp` by the door.
   * Measured outside Unity (80 builds, 36 × 36): rooms whole and hosting; the buildings and every
     other piece identical. Neon 3.7 a city room; porch lights 2.2 a town room (lamps a town room
     3 → 5.2). About 84% of signs hang on their own front: a one-sided wall piece picks its side at
     random, so in a one-tile alley a sign can land on the building across the way.
   * Not done: stoops and awnings (a stoop is a step at the door, which the doorway's front keeps
     clear; an awning needs art), picket fences round a yard (the lot is all building), a neon sign
     only on bars (the site doesn't know its building's plan).

   **The rest of section 3** (the owner's call, after the above): the items never built, a world
   per change.

   **VOID town's back lane, as built.** The town has no alleys (*Alley Tiles* 0: turning them on
   would lay its lots out anew), so the back lane is a street of another kind:
   * `VoidBackLaneFeature` (a route in the town's Lane slot: weights street 2, back lane 1, open 1,
     three a room as before): a new placeholder `ClothesLine` Over the way like a shrine gate (posts
     at its edges, the floor either side kept free; the sheets hang to 2.1 m and have no colliders,
     so a jump never catches them), every 3 tiles, two at most, then a `RecyclingBin` (1.2 m, low
     cover) beside it every 3 tiles, two at most, taking turns between sides.
   * No lone porch light: the town's fronts already have them (Frontage), and a back lane reads as
     the unlit one.
   * Measured outside Unity (80 builds each, 36 × 36 and 30 × 24): rooms whole and hosting; the
     town's walls, buildings and lots identical, every other world too. About one back lane a room
     (1.2 clothes lines, 1 bin); the three-a-room cap is shared, so streets with cars 3 → 2 a 36 × 36
     room, cars 2.1 → 1.4, lamps 5.2 → 4.4.

   **TECH city's frontages, as built.** The shopfronts (pavilions) handed out nothing:
   * `FrontagesStructureRule`, a new layer last in the plaza (`TechCityFrontagesStructureRule`, after
     the ways in), hands out each annex's front (a pavilion's area and the wall its doorway is in)
     as a Frontage site, from a stream of its own (`frontages`), so the other layers build as before.
     The strip a tile out along a wall is `WorldSite.Front`, moved out of `TownStructureRule` (the
     town builds identically).
   * **Vending machines along a wall** (`TechVendingFrontFeature`, Frontage weight 1): a Walls
     cluster, one or two `VendingMachine`s (2 m, high cover) against the front beside its door, or
     against the room's wall where the front reaches the corner (about one in four).
   * **Signage** (`TechShopSignFeature`, weight 1, open 1): a new placeholder `ShopSign` (a cyan
     panel 2.15–2.75 m up, under the pavilion's 3 m top) against the front, taking no floor. A
     3-tile front's only wall tiles flank its door, and a route leaves the path's ends clear, so
     only fronts of 4 tiles or more get one.
   * Not done: **gallery rails with signage**: the galleries hand out no sites (their decks would
     need a Frontage of their own along the rail).
   * Measured outside Unity (80 builds each, 30 × 24 and 36 × 36): rooms whole and hosting as
     before; the plaza's walls, raised floor, galleries and shopfronts identical, every other world
     too. About 1.2 vending fronts (1.5 machines) and 0.4–0.6 signs a room.

   **TECH city's barrier lines, as built.** `TechBarrierLineFeature` (a route on the Way In slot):
   pairs of a new placeholder `Barrier` (2.8 m long, 1 m: low cover) either side of up to three
   straight tiles of the way, as BIO's fenced path does. Weights kiosk row 2, barrier line 1, open 1:
   the kiosk rows draw exactly as before (a roll under 2 of 4 is a roll under 1 of 2), so the
   barriers only take ways in that were left bare. Measured outside Unity (80 builds each): every
   other piece stands as before; about 0.4 barrier lines a 30 × 24 plaza (2.5 barriers), 0.2 a
   36 × 36 one. Not on the plaza's Lane strips: those already hold its one city piece a room.

   **TECH shrine's vermilion fences, as built.** The shrine's terraces were already railed along
   their edges (its terrace rules' *Railed*), so the fence is the railing itself rather than a
   feature beside it: `WorldForm` gained *Railing* (a prefab made as the build settings' *Railing
   Prefab* is; empty = that one), and `ElevationGeometryBuilder` rails each raised area as the world
   at its tiles (a shrine terrace in a city pocket is railed as the shrine) and the room's overpasses
   and galleries as the room's world. TECH Shrine's is a new placeholder `VermilionFence`. Geometry
   only: no structure, and so no seeded build, changes; compiled outside Unity, not seen.

   **BIO highland's bridges, as built.** A footbridge is an `Overpass` (a deck a level over the
   floor either end, two over what it crosses, a flight up at each end), as the Grand Atrium's and
   the Promenade's footbridges are:
   * The span search moved out of `OverpassStructureRule` into `Overpass.TryAcross` (the rule builds
     identically), and `HighlandStructureRule` uses it to hand out each gully a path goes down into
     as a new `SiteSlot.Crossing` (appended): from a bank tile on the path, straight along a row or
     column over a dip of 1–5 tiles to the far bank, a tile on the banks' level behind each. After
     the Lanes, from the same stream, so the lanes draw as before. The paths are Bresenham lines,
     mostly diagonal, so a crossing only has to start on the path and have the path dip under it,
     not run along it.
   * `BridgeFeature` (`BioBridgeFeature`, Crossing weight 2, open 1, one a room) lays the overpass
     on it; the room's guards refuse one that would cut floor off (most refusals) or stand over a
     doorway's front or the centre.
   * The highlands' railings, the bridge's among them, are a new placeholder `WoodenRailing`
     (`WorldForm` › *Railing*, from the vermilion fences). The deck is the floor material, as every
     overpass's.
   * Measured outside Unity (80 builds each): rooms whole and hosting as before; everything else
     identical, every other world too. A bridge in 16 of 80 rooms at 48 × 36, 2 of 80 at 36 × 24,
     1–5 deck tiles, all 2 levels over the gully. Probed first: every highland room has dips a deck
     could span (mostly a level deep), but few on a path; bridges off the paths were not built (a
     bridge from nowhere to nowhere).

   **TECH city's skybridges, as built.** Section 3 called the skybridge "the existing overpass as a
   feature", but `OverpassStructureRule` only ever ran in two indoor layouts (the Grand Atrium's
   sunken court, the Promenade's terraced walk); measured outside Unity, no plaza had an overpass
   (0 in 80 builds). Every plaza does have two galleries at level 6 on its long walls, so the
   skybridge is a deck between them (the owner's call):
   * `Skybridge` (a deck at the galleries' level from a deck tile of one to a deck tile of the
     other facing it, no stairs of its own: the galleries' are its ways up) and
     `RoomStructure.TryAddSkybridge`: both ends gallery decks at its level, facing, no ladder onto
     either from that side; every tile between at least the gallery clearance (3 levels) over the
     floor, not built on (a pillar, a tower core, a stair or a lift's shaft) and under no other
     deck. It takes no floor; the floor under it is tagged as under a deck, so nothing more is put
     there. Kept on the room's levels with the galleries (copied, absorbed).
   * `SkybridgeStructureRule` (`TechCitySkybridgeStructureRule`, last in the plaza: after the tower
     core it must not cross, and from a stream of its own): the spans between facing galleries,
     nearest the middle first, one picked among the three nearest; by chance (0.6) one a room.
   * Geometry: deck slabs railed along both sides by the room's world railing; the galleries'
     railings are left open where it meets them. Sight: its deck blocks sight as a gallery's.
     The Room Lab's plan view draws it (as an overpass's deck) and reads the clearance under it.
   * Not done: enemy patrols don't cross it (they don't walk the galleries either; an overpass's
     deck gets a stop, `RoomEnemyPlanner.CrossDecks`).
   * Measured outside Unity (80 builds each): a bridge in half the plazas, everything else
     identical, every other world too. It spans the plaza's short way: 22 tiles (66 m) at 30 × 24,
     34 tiles (102 m) at 36 × 36, 6 m up: a long, open lane over the fight, tuning for the owner
     (chance, or a longest span) once it is played.

   **Left**: the items marked *Not done* above.

## 6. Order and verification

The rework's steps 0–11 and about 290 other items in TASKS.md › Verify in the editor have not been
run in Unity. This plan builds directly on the least checked of them (highland sites, town
alleys, shrine grounds, cave chambers). **Recommended:** do the rework's step 0 and its Unity pass
first, or at least build a few seeds of each world in the Room Lab, before step 2. Step 1 is a pure
refactor with tests and could go in first, but it still needs Unity to run those tests.

## 7. Decisions for the owner

* **Old ruins.** Keep `RuinsSiteKind` alongside `RuinedFeature`, or replace it (changes BIO
  highland output for seeds that roll ruins).
* ~~**Castles and towers on the highlands.**~~ Decided: raised floor on any ground, and now and
  then a great plateau for a castle (step 6, Completed).
* **Climbable fire escapes and castle walls.** A walk along a curtain wall or up a fire escape needs
  the walkable decks still open in TASKS.md (Doorways on other levels). Until then they are
  wall fixtures (cover and looks) plus a ladder to a tower top.
* **Feature density.** Per slot as a share (simple) or per 64 tiles (matches the leanings).
* **Reality ownership.** Whether a feature may be lent across realities in a Breach room (a VOID
  alley in a room TECH is taking over), as dressing already is.
