using System.Collections.Generic;
using System.Reflection;
using CGD.Algorithms;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using CGD.Core;
using CGD.Level;

namespace CGD.Tests
{
    // TECH's shrine grounds (TerracedGroundsStructureRule): terraces climbing the room, the
    // room's place in a hall at the top, other halls on the terraces and a gate path up to it.
    public class ShrineGroundsTests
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

        private T Make<T>() where T : ScriptableObject
        {
            var made = ScriptableObject.CreateInstance<T>();
            _made.Add(made);
            return made;
        }

        private static RandomStream Stream(int seed) => new(new Seed((ulong)seed));

        // A 24 × 24 grounds 8 m tall, its way in halfway along the west wall.
        private static RoomStructure Grounds(params Vector2Int[] doors)
        {
            if (doors.Length == 0) doors = new[] { new Vector2Int(0, 12) };
            var footprint = RoomFootprint.Rectangle(new RectInt(0, 0, 24, 24));
            RoomStructure room = new RoomStructurePlanner().Prepare(footprint, 8f, doors);
            room.AllowLevels(RoomElevation.AnyLowest, RoomElevation.AnyHighest);
            room.SetArrival(doors[0]);
            room.AssignZones();
            return room;
        }

        // A climb of 0-1-2 up from the west or south wall, the top lane twice as wide, never shifted:
        // the doorways stay at its foot.
        private TerracesStructureRule Climb()
        {
            var rule = Make<TerracesStructureRule>();
            var serialized = new SerializedObject(rule);
            SerializedProperty lanes = serialized.FindProperty("_lanes");
            (int level, float weight)[] profile = { (0, 1f), (1, 1f), (2, 2f) };
            lanes.arraySize = profile.Length;
            for (int i = 0; i < profile.Length; i++)
            {
                lanes.GetArrayElementAtIndex(i).FindPropertyRelative("Level").intValue = profile[i].level;
                lanes.GetArrayElementAtIndex(i).FindPropertyRelative("Weight").floatValue = profile[i].weight;
            }
            serialized.FindProperty("_direction").enumValueIndex = (int)TerraceDirection.Either;
            serialized.FindProperty("_shiftToDoorways").boolValue = false;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            return rule;
        }

        private TerracedGroundsStructureRule Rule(RoomFunction hall, GameObject gate)
        {
            var rule = Make<TerracedGroundsStructureRule>();
            Set(rule, "_terraces", new RoomStructureRule[] { Climb() });
            Set(rule, "_halls", new[] { new PavilionKind { Function = hall, Name = "Hall", MinSize = new Vector2Int(3, 3), MaxSize = new Vector2Int(3, 4) } });
            Set(rule, "_hallCount", new IntRange(1, 2));
            Set(rule, "_tilesEach", 100);
            if (gate != null) Set(rule, "_features", GatePath(gate));
            return rule;
        }

        // A feature set whose gate path has a gate every three tiles, five at most, posts on open floor.
        private FeatureSet GatePath(GameObject gate)
        {
            var route = Make<RouteFeature>();
            Set(route, "_pieces", new[] { new RoutePiece { Prefab = gate, Stance = RouteStance.Over, Spacing = 3, Most = 5, BothSides = true } });
            var set = Make<FeatureSet>();
            Set(set, "_slots", new[] { new SlotFeatures { Slot = SiteSlot.Lane, Features = new[] { new FeatureChoice { Feature = route, Weight = 1f } } } });
            return set;
        }

        private GameObject Gate()
        {
            var gate = new GameObject("Gate");
            _made.Add(gate);
            return gate;
        }

        private static StructureSpace? SpaceOf(RoomStructure room, RoomFunction function)
        {
            foreach (StructureSpace space in room.Spaces)
                if (space.Function == function) return space;
            return null;
        }

        private static int HighestLevel(RoomStructure room)
        {
            int highest = int.MinValue;
            foreach (Vector2Int tile in room.Footprint.Tiles) highest = Mathf.Max(highest, room.LevelOf(tile));
            return highest;
        }

        [Test]
        public void ThePlaceIsARoofedHallOnTheHighestTerrace()
        {
            var place = Make<RoomFunction>();
            TerracedGroundsStructureRule rule = Rule(Make<RoomFunction>(), Gate());
            for (int seed = 1; seed <= 10; seed++)
            {
                RoomStructure room = Grounds();
                rule.Apply(room, Stream(seed), new HostedPlace(place, null));
                room.AssignZones();

                Assert.Greater(HighestLevel(room), 0, $"seed {seed}: the grounds climb");
                StructureSpace? hall = SpaceOf(room, place);
                Assert.IsTrue(hall.HasValue, $"seed {seed}: the place has a hall");
                Assert.IsTrue(hall.Value.Roofed, $"seed {seed}: a hall is a roofed building");
                Assert.AreEqual(HighestLevel(room), room.LevelOf(hall.Value.Tile), $"seed {seed}: on the top terrace");
            }
        }

        [Test]
        public void TheGroundsStayWholeAndTheDoorwaysOnLevelZero()
        {
            TerracedGroundsStructureRule rule = Rule(Make<RoomFunction>(), Gate());
            for (int seed = 1; seed <= 10; seed++)
            {
                RoomStructure room = Grounds(new Vector2Int(0, 12), new Vector2Int(12, 0));
                rule.Apply(room, Stream(seed), new HostedPlace(Make<RoomFunction>(), null));
                Assert.IsTrue(room.StaysConnected(System.Array.Empty<Vector2Int>()), $"seed {seed}: every tile reachable both ways");
                foreach (Vector2Int entrance in room.Entrances)
                    Assert.AreEqual(0, room.LevelOf(entrance), $"seed {seed}: the doorway at {entrance}");
            }
        }

        [Test]
        public void GatesStandOverThePathWithClearFloorEitherSide()
        {
            TerracedGroundsStructureRule rule = Rule(Make<RoomFunction>(), Gate());
            int gates = 0;
            for (int seed = 1; seed <= 10; seed++)
            {
                RoomStructure room = Grounds();
                rule.Apply(room, Stream(seed), new HostedPlace(Make<RoomFunction>(), null));
                foreach (StructureFixture fixture in room.Fixtures)
                {
                    gates++;
                    var tile = new Vector2Int(Mathf.FloorToInt(fixture.Position.x), Mathf.FloorToInt(fixture.Position.y));
                    Assert.IsTrue(room.Has(tile, RoomTileTags.Walkway), $"seed {seed}: the gate at {tile} is on the path");
                    var across = new Vector2Int(fixture.Facing.y, fixture.Facing.x);
                    foreach (Vector2Int side in new[] { tile + across, tile - across })
                    {
                        Assert.IsTrue(room.Has(side, RoomTileTags.Access), $"seed {seed}: kept clear beside the gate at {tile}");
                        Assert.AreEqual(room.LevelOf(tile), room.LevelOf(side), $"seed {seed}: a post at {side} on the path's level");
                    }
                }
            }
            Assert.Greater(gates, 0, "the paths have gates");
        }

        [Test]
        public void WithoutAGateThePathIsStillKeptClear()
        {
            TerracedGroundsStructureRule rule = Rule(Make<RoomFunction>(), null);
            RoomStructure room = Grounds();
            rule.Apply(room, Stream(4), new HostedPlace(Make<RoomFunction>(), null));
            Assert.AreEqual(0, room.Fixtures.Count);
        }

        [Test]
        public void TheOtherHallsAreTheRulesOwn()
        {
            var shrine = Make<RoomFunction>();
            var place = Make<RoomFunction>();
            TerracedGroundsStructureRule rule = Rule(shrine, Gate());
            int halls = 0;
            for (int seed = 1; seed <= 10; seed++)
            {
                RoomStructure room = Grounds();
                rule.Apply(room, Stream(seed), new HostedPlace(place, null));
                foreach (StructureSpace space in room.Spaces)
                {
                    if (space.Function == place) continue;
                    Assert.AreSame(shrine, space.Function);
                    halls++;
                }
            }
            Assert.Greater(halls, 0, "the grounds have halls of their own");
        }

        [Test]
        public void TheSameSeedBuildsTheSameGrounds()
        {
            var place = Make<RoomFunction>();
            TerracedGroundsStructureRule rule = Rule(Make<RoomFunction>(), Gate());
            RoomStructure a = Grounds(), b = Grounds();
            rule.Apply(a, Stream(7), new HostedPlace(place, null));
            rule.Apply(b, Stream(7), new HostedPlace(place, null));
            Assert.AreEqual(a.Spaces.Count, b.Spaces.Count);
            Assert.AreEqual(a.Fixtures.Count, b.Fixtures.Count);
            foreach (Vector2Int tile in a.Footprint.Tiles)
                Assert.AreEqual(a.LevelOf(tile), b.LevelOf(tile), $"{tile}");
        }

        [Test]
        public void TechsShrineHasGroundsThatHostItsPlace()
        {
            var form = AssetDatabase.LoadAssetAtPath<WorldForm>("Assets/Project/Data/Level/Worlds/TechShrineWorldForm.asset");
            Assert.IsNotNull(form);
            Assert.IsTrue(form.HasOutdoors);
            Assert.IsInstanceOf<LayeredStructureRule>(form.Outside, "the grounds, then their open ground");
            var layers = (RoomStructureRule[])typeof(LayeredStructureRule).GetField("_layers", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(form.Outside);
            Assert.IsInstanceOf<TerracedGroundsStructureRule>(layers[0], "the grounds host the place");
            Assert.IsInstanceOf<OpenGroundStructureRule>(layers[layers.Length - 1], "courtyards on what is left");
            Assert.IsNotNull(form.OutdoorGround, "raked gravel outside the halls");
        }
    }
}
