using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using CGD.Core;
using CGD.Level;
using CGD.Map;

namespace CGD.Tests
{
    // The worlds a faction's rooms are built as (FactionDesign › Forms): which form a room gets,
    // fewer toward the frontier, and that switching forms on changes nothing else a room rolls.
    public class WorldFormTests
    {
        private const string SettingsPath = "Assets/Project/Data/Level/DefaultLevelBuildSettings.asset";
        private const string ContentPath = "Assets/Project/Data/Map/Content/StandardMapContentSettings.asset";

        private readonly List<Object> _made = new();

        [TearDown]
        public void DestroyMade()
        {
            foreach (Object made in _made) Object.DestroyImmediate(made);
            _made.Clear();
        }

        private static void SetField(object target, string name, object value) =>
            target.GetType().GetField(name, BindingFlags.NonPublic | BindingFlags.Instance).SetValue(target, value);

        private T Make<T>() where T : ScriptableObject
        {
            var made = ScriptableObject.CreateInstance<T>();
            _made.Add(made);
            return made;
        }

        private FactionDesign DesignWith(params (WorldForm form, float weight)[] forms)
        {
            var design = Make<FactionDesign>();
            var list = new List<FormPreference>();
            foreach ((WorldForm form, float weight) in forms) list.Add(new FormPreference { Form = form, Weight = weight });
            SetField(design, "_forms", list);
            return design;
        }

        [Test]
        public void ADesignWithoutFormsBuildsNoForm()
        {
            var style = new FactionStyle(Make<FactionDesign>());
            for (int seed = 1; seed <= 20; seed++)
                Assert.IsNull(style.PickForm(new Seed((ulong)seed).Stream()));
            Assert.IsNull(new FactionStyle(null).PickForm(new Seed(1).Stream()));
        }

        [Test]
        public void AtFullStrengthEveryRoomGetsOneOfTheDesignsForms()
        {
            WorldForm first = Make<WorldForm>(), second = Make<WorldForm>(), never = Make<WorldForm>();
            var style = new FactionStyle(DesignWith((first, 2f), (second, 1f), (never, 0f)));
            int firsts = 0;
            for (int seed = 1; seed <= 300; seed++)
            {
                WorldForm form = style.PickForm(new Seed((ulong)seed).Stream());
                Assert.That(form == first || form == second, "a listed form with weight, never one weighted 0");
                if (form == first) firsts++;
            }
            Assert.That(firsts, Is.InRange(160, 240), "the form weighted 2 comes about twice as often as the one weighted 1");
        }

        [Test]
        public void TowardTheFrontierFewerRoomsGetAForm()
        {
            WorldForm form = Make<WorldForm>();
            FactionDesign design = DesignWith((form, 1f));
            int core = 0, frontier = 0;
            for (int seed = 1; seed <= 300; seed++)
            {
                if (new FactionStyle(design, 1f).PickForm(new Seed((ulong)seed).Stream()) != null) core++;
                if (new FactionStyle(design, 0.4f).PickForm(new Seed((ulong)seed).Stream()) != null) frontier++;
                Assert.IsNull(new FactionStyle(design, 0f).PickForm(new Seed((ulong)seed).Stream()));
            }
            Assert.AreEqual(300, core);
            Assert.That(frontier, Is.InRange(90, 150), "about 40% of frontier rooms");
        }

        [Test]
        public void TheSameSeedPicksTheSameForm()
        {
            WorldForm a = Make<WorldForm>(), b = Make<WorldForm>();
            var style = new FactionStyle(DesignWith((a, 1f), (b, 1f)), 0.6f);
            for (int seed = 1; seed <= 50; seed++)
                Assert.AreSame(style.PickForm(new Seed((ulong)seed).Stream()), style.PickForm(new Seed((ulong)seed).Stream()));
        }

        // --- In a level ---------------------------------------------------------------------

        private LevelBuildSettings Settings(bool buildForms)
        {
            var asset = AssetDatabase.LoadAssetAtPath<LevelBuildSettings>(SettingsPath);
            Assert.IsNotNull(asset, $"Missing {SettingsPath}");
            LevelBuildSettings settings = Object.Instantiate(asset);
            _made.Add(settings);
            SetField(settings, "_buildWorldForms", buildForms);
            return settings;
        }

        private static MapContentSettings Content()
        {
            var content = AssetDatabase.LoadAssetAtPath<MapContentSettings>(ContentPath);
            Assert.IsNotNull(content, $"Missing {ContentPath}");
            return content;
        }

        // A row of rooms, each held at full strength by the factions in turn.
        private static MapGraph Row(MapContentSettings content, int rooms)
        {
            var graph = new MapGraph();
            MapNode previous = null;
            for (int i = 0; i < rooms; i++)
            {
                MapNode node = graph.AddNode(MapNodeType.Combat, new Vector2(i * 100f, 0f));
                node.SetFaction(i % content.Factions.Count, 1f);
                if (previous != null) graph.Connect(previous.Id, node.Id);
                previous = node;
            }
            return graph;
        }

        private static LevelLayout Place(LevelBuildSettings settings, MapGraph graph, MapContentSettings content, int seed) =>
            new LevelLayoutBuilder(settings).PlaceRooms(graph, new Vector2(100f, 100f), new Seed((ulong)seed), content);

        [Test]
        public void EveryFactionDesignListsForms()
        {
            var settings = AssetDatabase.LoadAssetAtPath<LevelBuildSettings>(SettingsPath);
            foreach (FactionDesign design in settings.FactionDesigns)
            {
                Assert.AreEqual(2, design.Forms.Count, $"{design.name}: a first and a second form");
                foreach (FormPreference preference in design.Forms) Assert.IsNotNull(preference.Form, design.name);
            }
        }

        [Test]
        public void WithFormsOffNoRoomGetsOne()
        {
            MapContentSettings content = Content();
            LevelLayout layout = Place(Settings(false), Row(content, 6), content, 7);
            foreach (LevelRoom room in layout.Rooms.Values) Assert.IsNull(room.Form, room.LayoutName);
        }

        [Test]
        public void WithFormsOnEachFactionRoomIsOneOfItsFactionsForms()
        {
            MapContentSettings content = Content();
            LevelBuildSettings settings = Settings(true);
            for (int seed = 1; seed <= 5; seed++)
                foreach (LevelRoom room in Place(settings, Row(content, 6), content, seed).Rooms.Values)
                {
                    FactionDesign design = settings.DesignFor(room.Faction);
                    // Hand-built landmarks are never a form.
                    if (design == null || design.Forms.Count == 0 || room.Landmark != null) continue;
                    Assert.IsTrue(design.HasForm(room.Form), $"{room.LayoutName}: {room.Form} isn't one of {design.name}'s forms");
                }
        }

        [Test]
        public void SwitchingFormsOnChangesNothingElseARoomRolls()
        {
            MapContentSettings content = Content();
            for (int seed = 1; seed <= 5; seed++)
            {
                LevelLayout off = Place(Settings(false), Row(content, 6), content, seed);
                LevelLayout on  = Place(Settings(true), Row(content, 6), content, seed);
                foreach (LevelRoom room in off.Rooms.Values)
                {
                    LevelRoom same = on.Rooms[room.Node.Id];
                    Assert.AreSame(room.Function, same.Function, $"seed {seed}, room {room.Node.Id}: place");
                    Assert.AreSame(room.RoomLayout, same.RoomLayout, $"seed {seed}, room {room.Node.Id}: layout");
                    Assert.AreEqual(room.Footprint.Count, same.Footprint.Count, $"seed {seed}, room {room.Node.Id}: floor plan");
                    Assert.AreEqual(room.Center, same.Center, $"seed {seed}, room {room.Node.Id}: position");
                }
            }
        }

        // The faction index whose design has a form with streets (VOID), and that form.
        private static int StreetFaction(LevelBuildSettings settings, MapContentSettings content, out WorldForm form)
        {
            for (int i = 0; i < content.Factions.Count; i++)
            {
                FactionDesign design = settings.DesignFor(content.Factions[i]);
                if (design == null) continue;
                foreach (FormPreference preference in design.Forms)
                    if (preference.Form != null && preference.Form.HasOutdoors) { form = preference.Form; return i; }
            }
            Assert.Fail("no faction has a world with streets");
            form = null;
            return -1;
        }

        // A row of rooms all held by one faction, all pinned to one form.
        private static MapGraph RowOf(int faction, WorldForm form, int rooms)
        {
            var graph = new MapGraph();
            MapNode previous = null;
            for (int i = 0; i < rooms; i++)
            {
                MapNode node = graph.AddNode(MapNodeType.Combat, new Vector2(i * 100f, 0f));
                node.SetFaction(faction, 1f);
                node.Form = form;
                if (previous != null) graph.Connect(previous.Id, node.Id);
                previous = node;
            }
            return graph;
        }

        [Test]
        public void StreetsAndInteriorsTakeTurns()
        {
            MapContentSettings content = Content();
            LevelBuildSettings settings = Settings(true);
            int faction = StreetFaction(settings, content, out WorldForm form);
            int outdoors = 0;
            for (int seed = 1; seed <= 8; seed++)
            {
                MapGraph graph = RowOf(faction, form, 8);
                LevelLayout layout = Place(settings, graph, content, seed);
                foreach (MapConnection connection in graph.Connections)
                {
                    LevelRoom a = layout.Rooms[connection.A], b = layout.Rooms[connection.B];
                    Assert.IsFalse(a.Outdoors && b.Outdoors, $"seed {seed}: rooms {a.Node.Id} and {b.Node.Id} are both streets");
                }
                foreach (LevelRoom room in layout.Rooms.Values)
                {
                    if (!room.Outdoors) continue;
                    outdoors++;
                    Assert.AreSame(form.Outside, room.StructureRules[0], "an outdoor room is built as its world's streets");
                }
            }
            Assert.Greater(outdoors, 0, "some rooms are out in the streets");
        }

        [Test]
        public void ASettingPinWinsOverTheTurns()
        {
            MapContentSettings content = Content();
            LevelBuildSettings settings = Settings(false);
            int faction = StreetFaction(settings, content, out WorldForm form);
            MapGraph graph = RowOf(faction, form, 3);
            foreach (MapNode node in graph.Nodes) node.FormSetting = FormSetting.Outdoors;
            graph.Nodes[1].FormSetting = FormSetting.Indoors;

            LevelLayout layout = Place(settings, graph, content, 5);
            Assert.IsTrue(layout.Rooms[graph.Nodes[0].Id].Outdoors);
            Assert.IsFalse(layout.Rooms[graph.Nodes[1].Id].Outdoors);
            Assert.IsTrue(layout.Rooms[graph.Nodes[2].Id].Outdoors);
        }

        [Test]
        public void APlaceTheWorldKeepsIndoorsIsOutdoorsOnlyWhenPinned()
        {
            MapContentSettings content = Content();
            LevelBuildSettings settings = Settings(true);
            int faction = StreetFaction(settings, content, out WorldForm form);
            Assert.Greater(form.KeptIndoors.Count, 0, $"{form.name} keeps some places indoors");
            // One that every room can be: a one-of-a-kind place goes to the first room only.
            RoomFunction place = form.KeptIndoors.First(kept => kept != null && !kept.IsUnique);
            Assert.IsFalse(form.BuildsOutside(place));

            for (int seed = 1; seed <= 6; seed++)
            {
                MapGraph graph = RowOf(faction, form, 6);
                foreach (MapNode node in graph.Nodes) node.Place = place;
                graph.Nodes[5].FormSetting = FormSetting.Outdoors;
                LevelLayout layout = Place(settings, graph, content, seed);
                for (int i = 0; i < 5; i++)
                    Assert.IsFalse(layout.Rooms[graph.Nodes[i].Id].Outdoors, $"seed {seed}: room {i} is one of the world's interiors");
                Assert.IsTrue(layout.Rooms[graph.Nodes[5].Id].Outdoors, $"seed {seed}: a pin still puts it outdoors");
            }
        }

        [Test]
        public void APocketPinGivesAnOutdoorRoomItsWorldsPocket()
        {
            MapContentSettings content = Content();
            LevelBuildSettings settings = Settings(false);
            int faction = StreetFaction(settings, content, out WorldForm form);
            Assert.IsNotNull(form.Pocket, $"{form.name} has a pocket");
            MapGraph graph = RowOf(faction, form, 3);
            graph.Nodes[0].FormSetting = FormSetting.OutdoorsWithPocket;
            graph.Nodes[1].FormSetting = FormSetting.Indoors;
            graph.Nodes[2].FormSetting = FormSetting.OutdoorsWithPocket;

            LevelLayout layout = Place(settings, graph, content, 5);
            Assert.AreSame(form.Pocket, layout.Rooms[graph.Nodes[0].Id].Pocket);
            Assert.IsNull(layout.Rooms[graph.Nodes[1].Id].Pocket, "an interior holds no pocket");
            Assert.IsTrue(layout.Rooms[graph.Nodes[2].Id].Outdoors);
            Assert.AreSame(form.Pocket, layout.Rooms[graph.Nodes[2].Id].Pocket);
        }

        [Test]
        public void WithFormsOffNoRoomIsOutdoors()
        {
            MapContentSettings content = Content();
            foreach (LevelRoom room in Place(Settings(false), Row(content, 6), content, 9).Rooms.Values)
                Assert.IsFalse(room.Outdoors, room.LayoutName);
        }

                [Test]
        public void APinnedFormIsBuiltOnlyInARoomOfItsFaction()
        {
            MapContentSettings content = Content();
            LevelBuildSettings settings = Settings(false);
            MapGraph graph = Row(content, 2);
            MapNode own = graph.Nodes[0], other = graph.Nodes[1];
            RoomFunction place = null;
            foreach (RoomFunction function in settings.Functions)
                if (function != null && function.Landmark == null) { place = function; break; }
            own.Place = other.Place = place;
            WorldForm form = settings.DesignFor(content.Factions[own.Faction]).Forms[1].Form;
            own.Form = form;
            other.Form = form;

            LevelLayout layout = Place(settings, graph, content, 3);
            Assert.AreSame(form, layout.Rooms[own.Id].Form, "pinned forms are built even with forms off");
            Assert.IsNull(layout.Rooms[other.Id].Form, "another faction's room ignores the pin");
        }
    }
}
