using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using CGD.Core;
using CGD.Level;
using static CGD.Tests.RoomTestKit;

namespace CGD.Tests
{
    // A world's streets (TownStructureRule as an IPlaceHost): the room's own place gets a building
    // of its own among the town's, one room furnished by the place with its front door on a
    // street (or its own building, when a plan on the lot list hosts it), and alleys narrow some
    // gaps between the lots.
    public class WorldStreetsTests
    {
        private readonly List<Object> _made = new();

        [TearDown]
        public void DestroyMade()
        {
            foreach (Object made in _made) Object.DestroyImmediate(made);
            _made.Clear();
        }

        private static void Set(object target, string name, object value)
        {
            FieldInfo field = null;
            for (System.Type type = target.GetType(); field == null && type != null; type = type.BaseType)
                field = type.GetField(name, BindingFlags.NonPublic | BindingFlags.Instance);
            field.SetValue(target, value);
        }

        private static RandomStream Stream(int seed) => new(new Seed((ulong)seed));

        private T Make<T>() where T : ScriptableObject
        {
            var made = ScriptableObject.CreateInstance<T>();
            _made.Add(made);
            return made;
        }

        // Streets of one-room "houses" furnished by `house`.
        private TownStructureRule Streets(RoomFunction house, int alleyTiles = 0, float alleyChance = 0.5f)
        {
            var spec = new BuildingSpaceSpec();
            Set(spec, "_name", "Room");
            Set(spec, "_function", house);
            Set(spec, "_count", new IntRange(1, 1));
            Set(spec, "_width", new IntRange(2, 3));
            Set(spec, "_fills", true);
            var plan = Make<BuildingPlan>();
            Set(plan, "_spaces", new[] { spec });

            var lot = new TownLot();
            Set(lot, "_plan", plan);
            Set(lot, "_weight", 1f);
            var rule = Make<TownStructureRule>();
            Set(rule, "_lots", new[] { lot });
            Set(rule, "_lotSize", new IntRange(6, 8));
            Set(rule, "_emptyLotChance", 0f);
            Set(rule, "_alleyTiles", alleyTiles);
            Set(rule, "_alleyChance", alleyChance);
            return rule;
        }

        [Test]
        public void AOneRoomBuildingFillsItsLotWithItsFrontDoorOnTheStreet()
        {
            var place = Make<RoomFunction>();
            var lot = new RectInt(4, 6, 7, 5);
            foreach (Vector2Int front in new[] { Vector2Int.up, Vector2Int.down, Vector2Int.left, Vector2Int.right })
            {
                BuildingBlueprint blueprint = BuildingLayoutPlanner.OneRoom(lot, front, place, null);
                Assert.IsNotNull(blueprint, $"front {front}");
                Assert.AreEqual(1, blueprint.Spaces.Count);
                Assert.AreEqual(lot, blueprint.Spaces[0].Rect);
                Assert.AreSame(place, blueprint.Spaces[0].Function);
                Assert.IsTrue(lot.Contains(blueprint.FrontDoor.A), "the door's inside is in the lot");
                Assert.IsFalse(lot.Contains(blueprint.FrontDoor.B), "the door's outside is the street");
                Assert.AreEqual(front, blueprint.FrontDoor.B - blueprint.FrontDoor.A);
                Assert.AreEqual(BuildingPlan.DefaultDoorHeight, blueprint.DoorHeight);
            }
            Assert.IsNull(BuildingLayoutPlanner.OneRoom(new RectInt(0, 0, 1, 5), Vector2Int.up, place, null), "too narrow to walk into");
        }

        [Test]
        public void TheRoomsPlaceGetsABuildingOfItsOwnAmongTheStreets()
        {
            var house = Make<RoomFunction>();
            var bar = Make<RoomFunction>();
            TownStructureRule streets = Streets(house);
            for (int seed = 1; seed <= 10; seed++)
            {
                RoomStructure town = Room(30, 30, new Vector2Int(0, 15), new Vector2Int(29, 15));
                streets.Apply(town, Stream(seed), new HostedPlace(bar, null));
                town.AssignZones();

                int bars = 0, houses = 0;
                foreach (StructureSpace space in town.Spaces)
                {
                    if (space.Function == bar) { bars++; Assert.IsTrue(space.Roofed, $"seed {seed}: the bar is a building"); }
                    if (space.Function == house) houses++;
                }
                Assert.AreEqual(1, bars, $"seed {seed}: one building is the room's place");
                Assert.Greater(houses, 0, $"seed {seed}: the other lots keep the town's buildings");
                foreach (Vector2Int entrance in town.Entrances)
                    Assert.IsFalse(town.IsRoofed(entrance), $"seed {seed}: the way in is a street");
            }
        }

        [Test]
        public void APlaceWithABuildingOfItsOwnIsThatBuilding()
        {
            var house = Make<RoomFunction>();
            var bar = Make<RoomFunction>();
            var stock = Make<RoomFunction>();
            var saloon = new BuildingSpaceSpec();
            Set(saloon, "_name", "Saloon");
            Set(saloon, "_function", bar);
            Set(saloon, "_count", new IntRange(1, 1));
            Set(saloon, "_width", new IntRange(3, 4));
            var stockRoom = new BuildingSpaceSpec();
            Set(stockRoom, "_name", "Stock Room");
            Set(stockRoom, "_function", stock);
            Set(stockRoom, "_count", new IntRange(1, 1));
            Set(stockRoom, "_width", new IntRange(2, 2));
            var plan = Make<BuildingPlan>();
            Set(plan, "_displayName", "Bar");
            Set(plan, "_spaces", new[] { saloon, stockRoom });
            Set(plan, "_hosts", new[] { bar });

            TownStructureRule streets = Streets(house);
            var lots = new List<TownLot>((TownLot[])typeof(TownStructureRule).GetField("_lots", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(streets));
            var own = new TownLot();
            Set(own, "_plan", plan);
            Set(own, "_weight", 1f);
            lots.Add(own);
            Set(streets, "_lots", lots.ToArray());

            for (int seed = 1; seed <= 10; seed++)
            {
                RoomStructure town = Room(30, 30, new Vector2Int(0, 15), new Vector2Int(29, 15));
                streets.Apply(town, Stream(seed), new HostedPlace(bar, null));

                int bars = 0, stockRooms = 0;
                foreach (StructureSpace space in town.Spaces)
                {
                    if (space.Function == bar)
                    {
                        bars++;
                        Assert.AreEqual("Bar", space.Name, $"seed {seed}: the place's room is named as its building");
                    }
                    if (space.Function == stock) stockRooms++;
                }
                Assert.AreEqual(1, bars, $"seed {seed}: the place is one room of its own building");
                Assert.AreEqual(1, stockRooms, $"seed {seed}: the rest of its building as its plan says");
            }
        }

        [Test]
        public void WithoutAPlaceTheStreetsHostNothing()
        {
            var house = Make<RoomFunction>();
            RoomStructure town = Room(30, 30, new Vector2Int(0, 15));
            Streets(house).Apply(town, Stream(4));
            foreach (StructureSpace space in town.Spaces)
                Assert.That(space.Function == house || space.Function == null || !space.Roofed, "every building is one of the town's own (halls aside)");
        }

        [Test]
        public void AlleysLeaveRoomForMoreBuildings()
        {
            var house = Make<RoomFunction>();
            int withStreets = 0, withAlleys = 0;
            for (int seed = 1; seed <= 10; seed++)
            {
                RoomStructure wide = Room(40, 40, new Vector2Int(0, 20));
                Streets(house).Apply(wide, Stream(seed));
                RoomStructure narrow = Room(40, 40, new Vector2Int(0, 20));
                Streets(house, alleyTiles: 1, alleyChance: 1f).Apply(narrow, Stream(seed));
                withStreets += RoofedTiles(wide);
                withAlleys  += RoofedTiles(narrow);
            }
            Assert.Greater(withAlleys, withStreets, "one-tile alleys between the lots leave more ground built on");
        }

        // Every building plan (the noir office block, police station, bar and diner included) builds
        // on lots the size VOID's streets give out, with every room it requires.
        [Test]
        public void EveryBuildingPlanFitsAStreetLot()
        {
            string[] guids = AssetDatabase.FindAssets("t:BuildingPlan", new[] { "Assets/Project/Data/Level/Buildings" });
            Assert.GreaterOrEqual(guids.Length, 9, "the town's five plans and VOID's four");
            foreach (string guid in guids)
            {
                var plan = AssetDatabase.LoadAssetAtPath<BuildingPlan>(AssetDatabase.GUIDToAssetPath(guid));
                var planner = new BuildingLayoutPlanner(plan);
                foreach (int size in new[] { 7, 9 })
                {
                    bool built = false;
                    for (int seed = 1; seed <= 6 && !built; seed++)
                    {
                        BuildingBlueprint blueprint = planner.Plan(new RectInt(0, 0, size, size), Vector2Int.down, Stream(seed));
                        built = blueprint != null && blueprint.Missing.TrueForAll(missing => !IsRequired(plan, missing));
                    }
                    Assert.IsTrue(built, $"{plan.name} doesn't build its required rooms on a {size}×{size} lot");
                }
            }
        }

        private static bool IsRequired(BuildingPlan plan, string room)
        {
            foreach (BuildingSpaceSpec spec in plan.Spaces)
                if (spec != null && spec.Name == room && spec.Required) return true;
            return false;
        }

                private static int RoofedTiles(RoomStructure structure)
        {
            structure.AssignZones();
            int roofed = 0;
            foreach (Vector2Int tile in structure.Footprint.Tiles)
                if (structure.IsRoofed(tile)) roofed++;
            return roofed;
        }
    }
}
