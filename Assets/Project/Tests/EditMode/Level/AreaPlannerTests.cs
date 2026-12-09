using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using CGD.Core;
using CGD.Level;
using CGD.Map;

namespace CGD.Tests
{
    // Rework step 10: neighbouring map rooms of one open world grouped into areas (AreaPlanner),
    // by the rules the plan decided.
    public class AreaPlannerTests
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

        private WorldForm World(bool open)
        {
            var form = ScriptableObject.CreateInstance<WorldForm>();
            var outside = ScriptableObject.CreateInstance<CaveStructureRule>();
            _made.Add(form);
            _made.Add(outside);
            Set(form, "_outside", outside);
            Set(form, "_makesAreas", open);
            return form;
        }

        private static AreaSettings On(int least = 2, int most = 4)
        {
            var settings = new AreaSettings();
            Set(settings, "_enabled", true);
            Set(settings, "_rooms", new IntRange(least, most));
            return settings;
        }

        // A row of rooms of `types`, all of faction 0, each built as `form`.
        private static MapGraph Row(out Dictionary<int, WorldForm> forms, WorldForm form, params MapNodeType[] types)
        {
            var graph = new MapGraph();
            forms = new Dictionary<int, WorldForm>();
            MapNode previous = null;
            for (int i = 0; i < types.Length; i++)
            {
                MapNode node = graph.AddNode(types[i], new Vector2(i * 100f, 0f));
                node.SetFaction(0, 1f);
                forms[node.Id] = form;
                if (previous != null) graph.Connect(previous.Id, node.Id);
                previous = node;
            }
            return graph;
        }

        private static MapNodeType[] Fights(int count)
        {
            var types = new MapNodeType[count];
            for (int i = 0; i < count; i++) types[i] = MapNodeType.Combat;
            return types;
        }

        private T Make<T>() where T : ScriptableObject
        {
            var made = ScriptableObject.CreateInstance<T>();
            _made.Add(made);
            return made;
        }

        private static List<LevelArea> Plan(MapGraph graph, Dictionary<int, WorldForm> forms, AreaSettings settings, int seed = 1) =>
            AreaPlanner.Plan(graph, forms, settings, new Seed((ulong)seed));

        [Test]
        public void NeighbouringRoomsOfAnOpenWorldMakeAreasOfTwoToFour()
        {
            for (int seed = 1; seed <= 20; seed++)
            {
                MapGraph graph = Row(out var forms, World(open: true), Fights(9));
                List<LevelArea> areas = Plan(graph, forms, On(), seed);
                Assert.Greater(areas.Count, 0, $"seed {seed}");
                var seen = new HashSet<int>();
                for (int a = 0; a < areas.Count; a++)
                {
                    LevelArea area = areas[a];
                    Assert.That(area.Rooms.Count, Is.InRange(2, 4), $"seed {seed}: area {a}'s size");
                    Assert.AreEqual(area.Rooms.Count - 1, area.Links.Count, $"seed {seed}: its links are a tree");
                    foreach (MapConnection link in area.Links)
                        Assert.IsTrue(area.Holds(link.A) && area.Holds(link.B), $"seed {seed}: a link between two of its rooms");
                    foreach (int room in area.Rooms) Assert.IsTrue(seen.Add(room), $"seed {seed}: room {room} in one area only");
                }
            }
        }

        [Test]
        public void StructuralEncounterAndTwoRealityRoomsStayOut()
        {
            MapNodeType[] types =
            {
                MapNodeType.Start, MapNodeType.Combat, MapNodeType.Lockdown, MapNodeType.Combat, MapNodeType.Breach,
                MapNodeType.Combat, MapNodeType.Boss, MapNodeType.Combat, MapNodeType.Exit,
            };
            for (int seed = 1; seed <= 10; seed++)
            {
                MapGraph graph = Row(out var forms, World(open: true), types);
                Assert.AreEqual(0, Plan(graph, forms, On(), seed).Count, $"seed {seed}: no two neighbours may join");
            }
        }

        [Test]
        public void EnclosedWorldsOtherFactionsDecksAndLocksKeepRoomsApart()
        {
            MapGraph enclosed = Row(out var enclosedForms, World(open: false), Fights(4));
            Assert.AreEqual(0, Plan(enclosed, enclosedForms, On()).Count, "an enclosed world makes no areas");

            MapGraph factions = Row(out var factionForms, World(open: true), Fights(4));
            for (int i = 0; i < factions.Nodes.Count; i++) factions.Nodes[i].SetFaction(i % 2, 1f);
            Assert.AreEqual(0, Plan(factions, factionForms, On()).Count, "neighbours of two factions");

            MapGraph decks = Row(out var deckForms, World(open: true), Fights(4));
            for (int i = 0; i < decks.Nodes.Count; i++) decks.Nodes[i].Deck = i;
            Assert.AreEqual(0, Plan(decks, deckForms, On()).Count, "neighbours on different decks");

            MapGraph locked = Row(out var lockedForms, World(open: true), Fights(4));
            foreach (MapConnection connection in locked.Connections) connection.Type = ConnectionType.Locked;
            Assert.AreEqual(0, Plan(locked, lockedForms, On()).Count, "joined only by locked links");

            WorldForm a = World(open: true), b = World(open: true);
            MapGraph worlds = Row(out var worldForms, a, Fights(4));
            for (int i = 1; i < worlds.Nodes.Count; i += 2) worldForms[worlds.Nodes[i].Id] = b;
            Assert.AreEqual(0, Plan(worlds, worldForms, On()).Count, "neighbours of two worlds");
        }

        // A pinned place the world can't stand outside keeps its room out of every area: a landmark
        // (its own interior) or a place the world keeps indoors (WorldForm.BuildsOutside).
        [Test]
        public void RoomsPinnedToAPlaceTheWorldKeepsIndoorsStayOut()
        {
            WorldForm world = World(open: true);
            var kept = Make<RoomFunction>();
            var landmark = Make<RoomFunction>();
            Set(landmark, "_landmark", Make<LandmarkRoomDefinition>());
            Set(world, "_keptIndoors", new[] { kept });

            foreach (RoomFunction place in new[] { kept, landmark })
            {
                MapGraph graph = Row(out var forms, world, Fights(3));
                graph.Nodes[1].Place = place;
                for (int seed = 1; seed <= 10; seed++)
                    foreach (LevelArea area in Plan(graph, forms, On(), seed))
                        Assert.IsFalse(area.Holds(graph.Nodes[1].Id), $"seed {seed}: the room pinned to {place.name}");
            }
        }

        // A room leaving its area splits it where it stood: the pieces of two rooms or more stay
        // areas, with the links among them; a piece of one is none.
        [Test]
        public void ARoomLeavingSplitsTheAreaWhereItStood()
        {
            MapGraph graph = Row(out var forms, World(open: true), Fights(5));
            var links = new List<MapConnection>(graph.Connections);
            var rooms = new List<int>();
            foreach (MapNode node in graph.Nodes) rooms.Add(node.Id);
            var area = new LevelArea(forms[rooms[0]], rooms, links);

            List<LevelArea> middle = area.Without(rooms[2]);
            Assert.AreEqual(2, middle.Count, "two pieces of two");
            CollectionAssert.AreEqual(new[] { rooms[0], rooms[1] }, middle[0].Rooms);
            CollectionAssert.AreEqual(new[] { rooms[3], rooms[4] }, middle[1].Rooms);
            CollectionAssert.AreEqual(new[] { links[0] }, middle[0].Links);
            CollectionAssert.AreEqual(new[] { links[3] }, middle[1].Links);

            List<LevelArea> nearEnd = area.Without(rooms[1]);
            Assert.AreEqual(1, nearEnd.Count, "the room cut off at the end is no area");
            CollectionAssert.AreEqual(new[] { rooms[2], rooms[3], rooms[4] }, nearEnd[0].Rooms);
            Assert.AreEqual(2, nearEnd[0].Links.Count);

            var pair = new LevelArea(area.Form, new[] { rooms[0], rooms[1] }, new[] { links[0] });
            Assert.AreEqual(0, pair.Without(rooms[0]).Count, "one room left is no area");
        }

        [Test]
        public void OffOrTheSameSeed()
        {
            MapGraph graph = Row(out var forms, World(open: true), Fights(8));
            Assert.AreEqual(0, Plan(graph, forms, new AreaSettings()).Count, "off by default");

            List<LevelArea> first = Plan(graph, forms, On(), 5), second = Plan(graph, forms, On(), 5);
            Assert.AreEqual(first.Count, second.Count);
            for (int i = 0; i < first.Count; i++) CollectionAssert.AreEqual(first[i].Rooms, second[i].Rooms);
        }
    }
}
