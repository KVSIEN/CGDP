using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using CGD.Core;
using CGD.Level;
using CGD.Map;

namespace CGD.Tests
{
    // Rework step 10 in a level: an area's rooms out in its world, side by side, joined by open
    // thresholds (AreaThresholds) with no gate, door or sign, each room still its own node's.
    public class AreaLayoutTests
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

        private static void Set(object target, string name, object value) =>
            target.GetType().GetField(name, BindingFlags.NonPublic | BindingFlags.Instance).SetValue(target, value);

        private LevelBuildSettings Settings()
        {
            var asset = AssetDatabase.LoadAssetAtPath<LevelBuildSettings>(SettingsPath);
            Assert.IsNotNull(asset, $"Missing {SettingsPath}");
            LevelBuildSettings settings = Object.Instantiate(asset);
            _made.Add(settings);
            Set(settings, "_buildWorldForms", true);
            var areas = new AreaSettings();
            Set(areas, "_enabled", true);
            Set(settings, "_areas", areas);
            return settings;
        }

        // A row of fights of the faction whose design lists an open world, all pinned to it, outdoors.
        private static MapGraph Row(LevelBuildSettings settings, MapContentSettings content, int rooms, out WorldForm open)
        {
            open = null;
            int faction = -1;
            for (int i = 0; i < content.Factions.Count && open == null; i++)
                foreach (FormPreference preference in settings.DesignFor(content.Factions[i]).Forms)
                    if (preference.Form != null && preference.Form.MakesAreas)
                    {
                        open = preference.Form;
                        faction = i;
                        break;
                    }
            Assert.IsNotNull(open, "a faction builds an open world");

            var graph = new MapGraph();
            MapNode previous = null;
            for (int i = 0; i < rooms; i++)
            {
                MapNode node = graph.AddNode(MapNodeType.Combat, new Vector2(i * 100f, 0f));
                node.SetFaction(faction, 1f);
                node.Form = open;
                if (previous != null) graph.Connect(previous.Id, node.Id);
                previous = node;
            }
            return graph;
        }

        [Test]
        public void AnAreasRoomsStandSideBySideAcrossOpenThresholds()
        {
            LevelBuildSettings settings = Settings();
            var content = AssetDatabase.LoadAssetAtPath<MapContentSettings>(ContentPath);
            int wide = 0;
            for (int seed = 1; seed <= 4; seed++)
            {
                MapGraph graph = Row(settings, content, 4, out WorldForm open);
                LevelLayout layout = new LevelLayoutBuilder(settings).Build(graph, new Vector2(100f, 100f), new Seed((ulong)seed), content);
                Assert.Greater(layout.Areas.Count, 0, $"seed {seed}: an area");

                foreach (LevelArea area in layout.Areas)
                {
                    Assert.AreSame(open, area.Form);
                    foreach (int id in area.Rooms)
                    {
                        LevelRoom room = layout.Rooms[id];
                        Assert.IsTrue(room.Outdoors, $"seed {seed}: room {id} is out in its world");
                        Assert.AreSame(area, room.Area, $"seed {seed}: room {id} knows its area");
                    }
                    foreach (MapConnection link in area.Links)
                    {
                        int tiles = 0;
                        foreach (LevelDoorway doorway in layout.Doorways)
                        {
                            if (doorway.Connection != link) continue;
                            Assert.IsTrue(doorway.IsThreshold, $"seed {seed}: a threshold");
                            Assert.IsFalse(doorway.HasGate, $"seed {seed}: no door across a threshold");
                            Assert.IsTrue(layout.TryGetThreshold(doorway.OutsideTile, out LevelThreshold threshold), $"seed {seed}: its tile is a threshold's");
                            Assert.GreaterOrEqual(threshold.Height, layout.Rooms[link.A].WallHeight - 0.01f);
                            tiles++;
                        }
                        Assert.Greater(tiles, 0, $"seed {seed}: the link joins its rooms");
                        if (tiles > 2) wide++;
                    }
                }
            }
            Assert.Greater(wide, 0, "some thresholds open wider than a doorway");
        }

        [Test]
        public void WithAreasOffEveryLinkIsADoorway()
        {
            LevelBuildSettings settings = Settings();
            Set(settings, "_areas", new AreaSettings());
            var content = AssetDatabase.LoadAssetAtPath<MapContentSettings>(ContentPath);
            MapGraph graph = Row(settings, content, 4, out _);
            LevelLayout layout = new LevelLayoutBuilder(settings).Build(graph, new Vector2(100f, 100f), new Seed(3), content);
            Assert.AreEqual(0, layout.Areas.Count);
            foreach (LevelDoorway doorway in layout.Doorways) Assert.IsFalse(doorway.IsThreshold);
        }
    }
}
