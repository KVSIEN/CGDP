using System.Collections.Generic;
using System.Reflection;
using CGD.Algorithms;
using NUnit.Framework;
using UnityEngine;
using CGD.Core;
using CGD.Level;
using static CGD.Tests.RoomTestKit;

namespace CGD.Tests
{
    // Buildings, whole-room (a layout) or on a town's lots: the plan tiles the whole lot, every
    // room is reachable from the hall through its doorway, the walls leave the room whole, and a
    // town keeps its streets open round buildings that are each their own roofed zone.
    public class BuildingLayoutTests
    {
        private static BuildingPlan Plan(int hallTiles = 1, params BuildingSpaceSpec[] spaces)
        {
            var plan = ScriptableObject.CreateInstance<BuildingPlan>();
            Set(plan, "_hallTiles", hallTiles);
            Set(plan, "_spaces", spaces);
            return plan;
        }

        private static BuildingSpaceSpec Spec(string name, int min, int max, int widthMin = 3, int widthMax = 4,
                                              BuildingSpacePlacement placement = BuildingSpacePlacement.Anywhere, bool fills = false)
        {
            var spec = new BuildingSpaceSpec();
            Set(spec, "_name", name);
            Set(spec, "_count", new IntRange(min, max));
            Set(spec, "_width", new IntRange(widthMin, widthMax));
            Set(spec, "_placement", placement);
            Set(spec, "_fills", fills);
            return spec;
        }

        private static BuildingPlan School() => Plan(1,
            Spec("Principal", 1, 1, 3, 3, BuildingSpacePlacement.Entrance),
            Spec("Classroom", 2, 4, 3, 4, fills: true),
            Spec("Restroom", 1, 2, 2, 3),
            Spec("Gym", 1, 1, 3, 4, BuildingSpacePlacement.Back));

        private static void Set(object target, string name, object value)
        {
            FieldInfo field = null;
            for (System.Type type = target.GetType(); field == null && type != null; type = type.BaseType)
                field = type.GetField(name, BindingFlags.NonPublic | BindingFlags.Instance);
            field.SetValue(target, value);
        }

        private static RandomStream Stream(int seed) => new(new Seed((ulong)seed));

        [Test]
        public void ThePlanTilesTheWholeLotWithNoOverlap()
        {
            BuildingPlan plan = School();
            try
            {
                for (int seed = 0; seed < Seeds; seed++)
                    foreach (Vector2Int front in GridNeighbours.Four)
                    {
                        var lot = new RectInt(3, 5, 14, 11);
                        BuildingBlueprint blueprint = new BuildingLayoutPlanner(plan).Plan(lot, front, Stream(seed));
                        Assert.IsNotNull(blueprint, $"seed {seed}, front {front}");

                        var seen = new HashSet<Vector2Int>();
                        foreach (PlannedSpace space in blueprint.Spaces)
                            foreach (Vector2Int tile in space.Rect.allPositionsWithin)
                            {
                                Assert.IsTrue(lot.Contains(tile), $"seed {seed}: {space.Name} left the lot at {tile}");
                                Assert.IsTrue(seen.Add(tile), $"seed {seed}: {tile} is in two spaces");
                            }
                        Assert.AreEqual(lot.width * lot.height, seen.Count, $"seed {seed}, front {front}: floor left unassigned");
                    }
            }
            finally { Object.DestroyImmediate(plan); }
        }

        [Test]
        public void EveryRoomIsReachableFromTheFrontDoorThroughDoorways()
        {
            BuildingPlan plan = School();
            try
            {
                for (int seed = 0; seed < Seeds; seed++)
                {
                    var lot = new RectInt(0, 0, 16, 12);
                    BuildingBlueprint blueprint = new BuildingLayoutPlanner(plan).Plan(lot, Vector2Int.up, Stream(seed));

                    var owner = new Dictionary<Vector2Int, int>();
                    for (int i = 0; i < blueprint.Spaces.Count; i++)
                        foreach (Vector2Int tile in blueprint.Spaces[i].Rect.allPositionsWithin) owner[tile] = i;

                    var reached = new HashSet<int> { owner[blueprint.FrontDoor.A] };
                    Assert.IsTrue(blueprint.Spaces[owner[blueprint.FrontDoor.A]].IsHall, $"seed {seed}: the front door doesn't open onto the hall");
                    for (bool grew = true; grew;)
                    {
                        grew = false;
                        foreach (BuildingDoor door in blueprint.Doors)
                        {
                            int a = owner[door.A], b = owner[door.B];
                            Assert.AreEqual(1, Mathf.Abs(door.A.x - door.B.x) + Mathf.Abs(door.A.y - door.B.y), $"seed {seed}: a doorway between tiles that don't touch");
                            if (reached.Contains(a) != reached.Contains(b)) { reached.Add(a); reached.Add(b); grew = true; }
                        }
                    }
                    Assert.AreEqual(blueprint.Spaces.Count, reached.Count, $"seed {seed}: a room with no way in");
                }
            }
            finally { Object.DestroyImmediate(plan); }
        }

        [Test]
        public void ABuildingHasABackDoorOnlyWhereItsPlanAsksAndTheLotAllows()
        {
            BuildingPlan plan = School();
            try
            {
                var lot = new RectInt(0, 0, 16, 12);
                for (int seed = 0; seed < Seeds; seed++)
                {
                    Assert.IsNull(new BuildingLayoutPlanner(plan).Plan(lot, Vector2Int.up, Stream(seed), rearDoor: true).RearDoor, $"seed {seed}: a back door nothing asked for");
                }

                Set(plan, "_rearDoorChance", 1f);
                for (int seed = 0; seed < Seeds; seed++)
                {
                    Assert.IsNull(new BuildingLayoutPlanner(plan).Plan(lot, Vector2Int.up, Stream(seed)).RearDoor, $"seed {seed}: a back door in a room's own building");
                    BuildingDoor rear = new BuildingLayoutPlanner(plan).Plan(lot, Vector2Int.up, Stream(seed), rearDoor: true).RearDoor.Value;
                    Assert.IsTrue(lot.Contains(rear.A), $"seed {seed}: the back door starts outside the building");
                    Assert.AreEqual(lot.yMin - 1, rear.B.y, $"seed {seed}: the back door isn't on the wall opposite the front");
                    Assert.AreEqual(rear.A.x, rear.B.x);
                }
            }
            finally { Object.DestroyImmediate(plan); }
        }

        [Test]
        public void ConnectingDoorsJoinNeighbouringRoomsAndLeaveEveryRoomReachable()
        {
            BuildingPlan plan = School();
            Set(plan, "_connectingDoorChance", 1f);
            try
            {
                int joined = 0;
                for (int seed = 0; seed < Seeds; seed++)
                {
                    BuildingBlueprint blueprint = new BuildingLayoutPlanner(plan).Plan(new RectInt(0, 0, 16, 12), Vector2Int.up, Stream(seed));
                    var owner = new Dictionary<Vector2Int, int>();
                    for (int i = 0; i < blueprint.Spaces.Count; i++)
                        foreach (Vector2Int tile in blueprint.Spaces[i].Rect.allPositionsWithin) owner[tile] = i;

                    foreach (BuildingDoor door in blueprint.Doors)
                    {
                        Assert.AreEqual(1, Mathf.Abs(door.A.x - door.B.x) + Mathf.Abs(door.A.y - door.B.y), $"seed {seed}: a doorway between tiles that don't touch");
                        Assert.AreNotEqual(owner[door.A], owner[door.B], $"seed {seed}: a door inside one room");
                        if (!blueprint.Spaces[owner[door.A]].IsHall && !blueprint.Spaces[owner[door.B]].IsHall) joined++;
                    }
                }
                Assert.Greater(joined, 0, "no two rooms were joined");
            }
            finally { Object.DestroyImmediate(plan); }
        }

        [Test]
        public void ABuildingsFrontSiteCarriesItsSign()
        {
            var sign = new GameObject("Sign");
            try
            {
                RoomStructure town = Room(30, 30, new Vector2Int(0, 15));
                WorldSite front = WorldSite.Front(town, new RectInt(5, 5, 6, 6), Vector2Int.up, new List<RectInt>(), sign);
                Assert.AreSame(sign, front.Sign, "the front forgot its building's sign");
                Assert.IsNull(WorldSite.Front(town, new RectInt(5, 5, 6, 6), Vector2Int.up, new List<RectInt>()).Sign, "a front with no sign has one");
            }
            finally { Object.DestroyImmediate(sign); }
        }

        [Test]
        public void ABlindDoorStandsOnAHallWallWhereThereIsNoDoor()
        {
            BuildingPlan plan = School();
            var door = new GameObject("Door");
            Set(plan, "_blindDoorChance", 1f);
            Set(plan, "_blindDoor", door);
            try
            {
                for (int seed = 0; seed < Seeds; seed++)
                {
                    BuildingBlueprint blueprint = new BuildingLayoutPlanner(plan).Plan(new RectInt(0, 0, 16, 12), Vector2Int.up, Stream(seed));
                    Assert.AreEqual(1, blueprint.BlindDoors.Count, $"seed {seed}: no blind door");

                    var owner = new Dictionary<Vector2Int, int>();
                    for (int i = 0; i < blueprint.Spaces.Count; i++)
                        foreach (Vector2Int tile in blueprint.Spaces[i].Rect.allPositionsWithin) owner[tile] = i;

                    BuildingDoor blind = blueprint.BlindDoors[0];
                    Assert.IsTrue(blueprint.Spaces[owner[blind.A]].IsHall, $"seed {seed}: the blind door isn't on the hall");
                    Assert.IsFalse(blueprint.Spaces[owner[blind.B]].IsHall, $"seed {seed}: the blind door isn't on a wall");
                    Assert.AreEqual(1, Mathf.Abs(blind.A.x - blind.B.x) + Mathf.Abs(blind.A.y - blind.B.y));
                    Assert.IsFalse(blueprint.Doors.Exists(d => (d.A == blind.A && d.B == blind.B) || (d.A == blind.B && d.B == blind.A)),
                                   $"seed {seed}: the blind door stands in a real doorway");
                }
            }
            finally
            {
                Object.DestroyImmediate(door);
                Object.DestroyImmediate(plan);
            }
        }

        [Test]
        public void RequiredRoomsAreBuiltWhenTheyFit()
        {
            BuildingPlan plan = School();
            try
            {
                for (int seed = 0; seed < Seeds; seed++)
                {
                    BuildingBlueprint blueprint = new BuildingLayoutPlanner(plan).Plan(new RectInt(0, 0, 20, 14), Vector2Int.right, Stream(seed));
                    Assert.IsEmpty(blueprint.Missing, $"seed {seed}: {string.Join(", ", blueprint.Missing)} didn't fit");
                    foreach (string name in new[] { "Principal", "Classroom", "Restroom", "Gym", "Hall" })
                        Assert.IsTrue(blueprint.Spaces.Exists(s => s.Name == name), $"seed {seed}: no {name}");
                }
            }
            finally { Object.DestroyImmediate(plan); }
        }

        [Test]
        public void ARoomTakesItsPinnedLayoutAndTheOthersTakeNone()
        {
            var layout = ScriptableObject.CreateInstance<RoomLayout>();
            BuildingSpaceSpec classroom = Spec("Classroom", 2, 4, 3, 4, fills: true);
            Set(classroom, "_layout", layout);
            BuildingPlan plan = Plan(1, Spec("Principal", 1, 1, 3, 3, BuildingSpacePlacement.Entrance), classroom);
            try
            {
                BuildingBlueprint blueprint = new BuildingLayoutPlanner(plan).Plan(new RectInt(0, 0, 14, 10), Vector2Int.up, Stream(3));
                foreach (PlannedSpace space in blueprint.Spaces)
                    Assert.AreSame(space.Name == "Classroom" ? layout : null, space.Layout, space.Name);
            }
            finally
            {
                Object.DestroyImmediate(plan);
                Object.DestroyImmediate(layout);
            }
        }

        [Test]
        public void ZoneRulesInASingleZoneSpaceKeepTheMainSpaceAndDropTheRest()
        {
            RoomPropPlacement any = Placement(1, 1);
            RoomPropPlacement main = Placement(1, 1);
            main.Zone = PropZone.Largest;
            RoomPropPlacement others = Placement(1, 1);
            others.Zone = PropZone.Others;

            Assert.AreSame(any, any.ForSingleZone());
            Assert.AreEqual(PropZone.Any, main.ForSingleZone().Zone);
            Assert.AreEqual(PropZone.Largest, main.Zone, "the original is untouched");
            Assert.IsNull(others.ForSingleZone());
        }

        [Test]
        public void ARoomWithALayoutIsFurnishedByIt()
        {
            var layout = ScriptableObject.CreateInstance<RoomLayout>();
            Set(layout, "_props", new List<RoomPropPlacement> { Placement(2, 2) });
            var function = ScriptableObject.CreateInstance<RoomFunction>();
            try
            {
                RoomStructure room = Room(6, 6, new Vector2Int(0, 3));
                room.AssignZones();
                room.AddSpace(new Vector2Int(2, 2), function, "Surgery", layout);

                RoomPropPlanner planner = Planner(room, 1);
                foreach (RoomPropPlacement placement in function.PropsWith(room.Spaces[0].Layout))
                    planner.Add(placement.ForSingleZone(), zones: new[] { room.ZoneOf(room.Spaces[0].Tile) });
                Assert.AreEqual(2, planner.Planned.Count, "the layout's set pieces furnish the room");
            }
            finally
            {
                Object.DestroyImmediate(function);
                Object.DestroyImmediate(layout);
            }
        }

        [Test]
        public void BuildingsInATownAreRoofedAndTheStreetsAreNot()
        {
            BuildingPlan plan = School();
            var lot = new TownLot();
            Set(lot, "_plan", plan);
            Set(lot, "_weight", 1f);
            var rule = ScriptableObject.CreateInstance<TownStructureRule>();
            Set(rule, "_lots", new[] { lot });
            Set(rule, "_emptyLotChance", 0f);
            try
            {
                RoomStructure town = Room(30, 30, new Vector2Int(0, 15), new Vector2Int(29, 15));
                rule.Apply(town, Stream(2));
                town.AssignZones();
                Assert.IsTrue(town.HasRoofs);

                int roofed = 0;
                foreach (Vector2Int tile in town.Footprint.Tiles)
                    if (town.IsRoofed(tile)) roofed++;
                Assert.Greater(roofed, 0, "no building has a roof");
                Assert.Less(roofed, town.Footprint.Count, "the streets are roofed too");
                foreach (Vector2Int entrance in town.Entrances)
                    Assert.IsFalse(town.IsRoofed(entrance), "the way in from a corridor is under a roof");
            }
            finally
            {
                Object.DestroyImmediate(rule);
                Object.DestroyImmediate(plan);
            }
        }

        [Test]
        public void ABuildingsRoofStopsAtItsStoreyHeightAndTheStreetsKeepTheRoomsWalls()
        {
            BuildingPlan plan = School();
            var lot = new TownLot();
            Set(lot, "_plan", plan);
            Set(lot, "_weight", 1f);
            var rule = ScriptableObject.CreateInstance<TownStructureRule>();
            Set(rule, "_lots", new[] { lot });
            Set(rule, "_emptyLotChance", 0f);
            Set(rule, "_storeyHeight", 2.5f);
            try
            {
                RoomStructure town = Room(30, 30, new Vector2Int(0, 15), new Vector2Int(29, 15));
                rule.Apply(town, Stream(2));
                town.AssignZones();

                int lowRoofs = 0;
                foreach (Vector2Int tile in town.Footprint.Tiles)
                {
                    if (town.IsInRoofedSpace(tile))
                    {
                        Assert.AreEqual(2.5f, town.RoofHeight(tile), $"the roof over {tile} is the storey's");
                        lowRoofs++;
                    }
                    else Assert.AreEqual(town.WallHeight, town.RoofHeight(tile), $"{tile} is not under a building");
                }
                Assert.Greater(lowRoofs, 0, "no building has a roof");
                int innerWalls = 0;
                foreach (PartitionEdge edge in town.Partitions)
                    if (edge.Height > 0f)
                    {
                        Assert.AreEqual(2.5f, edge.Height, "a wall inside a building stops at its roof");
                        innerWalls++;
                    }
                Assert.Greater(innerWalls, 0, "the buildings have no inner walls");
            }
            finally
            {
                Object.DestroyImmediate(rule);
                Object.DestroyImmediate(plan);
            }
        }

        [Test]
        public void LotsOnlyMergeForPlansThatWantALargeLot()
        {
            BuildingPlan plan = School();
            var lot = new TownLot();
            Set(lot, "_plan", plan);
            Set(lot, "_weight", 1f);
            var rule = ScriptableObject.CreateInstance<TownStructureRule>();
            Set(rule, "_lots", new[] { lot });
            Set(rule, "_emptyLotChance", 0f);
            Set(rule, "_mergedMost", 40);
            try
            {
                int Roofed(float mergeChance)
                {
                    Set(rule, "_mergeChance", mergeChance);
                    RoomStructure town = Room(40, 40, new Vector2Int(0, 20), new Vector2Int(39, 20));
                    rule.Apply(town, Stream(3));
                    town.AssignZones();
                    int roofed = 0;
                    foreach (Vector2Int tile in town.Footprint.Tiles)
                        if (town.IsRoofed(tile)) roofed++;
                    return roofed;
                }

                int plain = Roofed(0f);
                Assert.AreEqual(plain, Roofed(1f), "a plan that wants no large lot was given a merged one");

                Set(plan, "_largeLot", true);
                Assert.Greater(Roofed(1f), 0, "merged lots got no building");
            }
            finally
            {
                Object.DestroyImmediate(rule);
                Object.DestroyImmediate(plan);
            }
        }

        [Test]
        public void ABuildingThatIsTheWholeRoomHasNoRoofOfItsOwn()
        {
            BuildingPlan plan = School();
            var rule = ScriptableObject.CreateInstance<BuildingStructureRule>();
            Set(rule, "_plan", plan);
            try
            {
                RoomStructure room = Room(16, 12, new Vector2Int(0, 6));
                rule.Apply(room, Stream(1));
                room.AssignZones();
                Assert.Greater(room.Spaces.Count, 3);
                Assert.IsFalse(room.HasRoofs, "the room's own ceiling covers it");
            }
            finally
            {
                Object.DestroyImmediate(rule);
                Object.DestroyImmediate(plan);
            }
        }

        [Test]
        public void RoomsThePlanHadNoSpaceForAreNotedOnTheStructure()
        {
            BuildingPlan plan = Plan(1, Spec("Closet", 20, 20, 2, 2));
            try
            {
                RoomStructure room = Room(12, 10);
                BuildingBlueprint blueprint = new BuildingLayoutPlanner(plan).Plan(new RectInt(0, 0, 12, 10), Vector2Int.up, Stream(1));
                Assert.IsNotEmpty(blueprint.Missing, "twenty closets can't all fit");

                Assert.IsTrue(BuildingBlueprintWriter.Write(room, blueprint, shell: false, keepRoutesOpen: true));
                CollectionAssert.AreEqual(blueprint.Missing, room.LeftOut);
                Assert.IsTrue(room.Copy().LeftOut.Count == room.LeftOut.Count, "a copy keeps what was left out");
            }
            finally { Object.DestroyImmediate(plan); }
        }

        [Test]
        public void ALotTooSmallForThePlanGetsNoBuilding()
        {
            BuildingPlan plan = School();
            try
            {
                Assert.IsNull(new BuildingLayoutPlanner(plan).Plan(new RectInt(0, 0, 2, 8), Vector2Int.up, Stream(1)), "too narrow for a hall and a room");
                Assert.IsNull(new BuildingLayoutPlanner(plan).Plan(new RectInt(0, 0, 8, 3), Vector2Int.up, Stream(1)), "too shallow");
            }
            finally { Object.DestroyImmediate(plan); }
        }

        [Test]
        public void ABuildingRoomIsWalledIntoOneZonePerSpaceAndStaysWhole()
        {
            BuildingPlan plan = School();
            var rule = ScriptableObject.CreateInstance<BuildingStructureRule>();
            Set(rule, "_plan", plan);
            try
            {
                for (int seed = 0; seed < Seeds; seed++)
                {
                    RoomStructure room = Room(16, 12, new Vector2Int(0, 6), new Vector2Int(15, 3));
                    rule.Apply(room, Stream(seed));
                    room.AssignZones();

                    Assert.Greater(room.Spaces.Count, 3, $"seed {seed}: no building");
                    Assert.IsTrue(room.StaysConnected(System.Array.Empty<Vector2Int>()), $"seed {seed}: the walls cut the room");
                    Assert.AreEqual(room.Spaces.Count, room.ZoneCount, $"seed {seed}: spaces and zones differ");

                    var zones = new HashSet<int>();
                    foreach (StructureSpace space in room.Spaces)
                        Assert.IsTrue(zones.Add(room.ZoneOf(space.Tile)), $"seed {seed}: two spaces share a zone");
                    foreach (Vector2Int entrance in room.Entrances)
                        Assert.IsFalse(room.Has(entrance, RoomTileTags.Structure), $"seed {seed}: a doorway is built over");
                }
            }
            finally
            {
                Object.DestroyImmediate(rule);
                Object.DestroyImmediate(plan);
            }
        }

        [Test]
        public void ATownKeepsOpenStreetsAndWalledBuildings()
        {
            BuildingPlan plan = School();
            var lot = new TownLot();
            Set(lot, "_plan", plan);
            Set(lot, "_weight", 1f);
            var rule = ScriptableObject.CreateInstance<TownStructureRule>();
            Set(rule, "_lots", new[] { lot });
            Set(rule, "_emptyLotChance", 0f);
            try
            {
                int withBuildings = 0;
                for (int seed = 0; seed < Seeds; seed++)
                {
                    RoomStructure town = Room(30, 30, new Vector2Int(0, 15), new Vector2Int(29, 15));
                    rule.Apply(town, Stream(seed));
                    town.AssignZones();

                    Assert.IsTrue(town.StaysConnected(System.Array.Empty<Vector2Int>()), $"seed {seed}: a building or the street is cut off from the doorways");
                    if (town.ZoneCount < 4) continue;
                    withBuildings++;

                    int streetZone = town.ZoneOf(town.Entrances[0]);
                    Assert.AreEqual(streetZone, town.ZoneOf(town.Entrances[1]), $"seed {seed}: the two ways in lead to different streets");
                }
                Assert.Greater(withBuildings, Seeds / 2, "most towns should have several buildings");
            }
            finally
            {
                Object.DestroyImmediate(rule);
                Object.DestroyImmediate(plan);
            }
        }

        [Test]
        public void AStreetFunctionFurnishesOnlyTheStreet()
        {
            BuildingPlan plan = School();
            var lot = new TownLot();
            Set(lot, "_plan", plan);
            Set(lot, "_weight", 1f);
            var street = ScriptableObject.CreateInstance<RoomFunction>();
            Set(street, "_props", new List<RoomPropPlacement> { Placement(3, 3) });
            var rule = ScriptableObject.CreateInstance<TownStructureRule>();
            Set(rule, "_lots", new[] { lot });
            Set(rule, "_emptyLotChance", 0f);
            Set(rule, "_streetFunction", street);
            try
            {
                RoomStructure town = Room(30, 30, new Vector2Int(0, 15));
                rule.Apply(town, Stream(5));
                town.AssignZones();
                Assert.AreEqual("Street", town.Spaces[town.Spaces.Count - 1].Name, "the street is the last space");

                StructureSpace streetSpace = town.Spaces[town.Spaces.Count - 1];
                var planner = Planner(town, 5);
                foreach (StructureSpace space in town.Spaces)
                    if (space.Function != null) planner.Add(space.Function.PropsWith(null), zones: new[] { town.ZoneOf(space.Tile) });

                Assert.AreEqual(3, planner.Planned.Count);
                foreach (PlannedProp prop in planner.Planned)
                    Assert.AreEqual(town.ZoneOf(streetSpace.Tile), town.ZoneOf(TileOf(prop)), "a street prop stands inside a building");
            }
            finally
            {
                Object.DestroyImmediate(rule);
                Object.DestroyImmediate(street);
                Object.DestroyImmediate(plan);
            }
        }
    }
}
