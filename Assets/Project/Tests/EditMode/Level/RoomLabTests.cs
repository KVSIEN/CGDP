using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using CGD.Core;
using CGD.Editor;
using CGD.Level;
using CGD.Factions;
using CGD.Map;

namespace CGD.Tests
{
    // The Room Lab builds one room through the level's own pipeline: the doorways asked for,
    // the same room from the same seed (and the same room the room generator scene builds from
    // it), and never floor that can't be walked to.
    public class RoomLabTests
    {
        private const string SettingsPath = "Assets/Project/Data/Level/DefaultLevelBuildSettings.asset";
        private const int Seeds = 20;

        private static RoomLabRecipe Recipe(MapNodeType type = MapNodeType.Combat)
        {
            var settings = AssetDatabase.LoadAssetAtPath<LevelBuildSettings>(SettingsPath);
            Assert.IsNotNull(settings, $"Missing {SettingsPath}");
            // As the old fixed recipe: one type, no faction or section, tier 1, direct doorways.
            var room = new RoomChoice
            {
                AnyType = false, Type = type, Faction = RoomChoice.None, Section = RoomChoice.None, Tier = 1,
                LinkNorth = RoomDoorwayLink.Direct, LinkEast = RoomDoorwayLink.Direct,
                LinkSouth = RoomDoorwayLink.Direct, LinkWest = RoomDoorwayLink.Direct,
            };
            // As the settings say (worlds off), so these read the rooms they always have.
            return new RoomLabRecipe { BuildSettings = settings, BuildWorlds = false, Room = room };
        }

        // One seed of every place for every faction: everything builds, and the report covers it.
        [Test]
        public void ASweepBuildsEveryPlaceForEveryFaction()
        {
            RoomLabRecipe recipe = Recipe();
            recipe.Content = AssetDatabase.LoadAssetAtPath<MapContentSettings>("Assets/Project/Data/Map/Content/StandardMapContentSettings.asset");
            Assert.IsNotNull(recipe.Content);

            var sweep = new RoomSweep(recipe, seeds: 1);
            Assert.That(sweep.Total, Is.GreaterThan(0));
            while (sweep.Step()) { }

            Assert.IsTrue(sweep.IsFinished);
            Assert.AreEqual(0, sweep.Failed, "rooms the pipeline could not build");
            Assert.AreEqual(sweep.Total, sweep.Results.Count);

            string report = RoomSweepReport.Write(sweep);
            foreach (FactionDefinition faction in recipe.Content.Factions)
                StringAssert.Contains($"| {faction.DisplayName} |", report);
        }

        [Test]
        public void TheRoomGetsADoorwayOnEveryWallAsked()
        {
            RoomLabRecipe recipe = Recipe();   // north, east and south

            for (int seed = 0; seed < Seeds; seed++)
            {
                RoomSample sample = RoomSampleBuilder.Build(recipe, seed.ToString());
                Assert.IsTrue(sample.IsValid, sample.Message);
                if (sample.Room.Landmark != null) continue;   // a landmark has its own doorways
                Assert.AreEqual(recipe.Room.DoorCount, sample.DoorwayCount, $"seed {seed}: {sample.Room.DisplayName}");
            }
        }

        [Test]
        public void TheSameSeedBuildsTheSameRoom()
        {
            RoomLabRecipe recipe = Recipe();
            RoomSample a = RoomSampleBuilder.Build(recipe, "banana");
            RoomSample b = RoomSampleBuilder.Build(recipe, "banana");

            Assert.AreEqual(a.Room.Function, b.Room.Function);
            Assert.AreEqual(a.Room.Footprint.Count, b.Room.Footprint.Count);
            Assert.AreEqual(a.Furnishing.Props.Count, b.Furnishing.Props.Count);
            for (int i = 0; i < a.Furnishing.Props.Count; i++)
                Assert.AreEqual(a.Furnishing.Props[i].Position, b.Furnishing.Props[i].Position);
        }

        // The Lab's made-up room and the room generator scene's are one room: the same choice and
        // seed lay out the same room, neighbours included, through either, with the worlds built
        // (as the scene's LevelBuilder › Build Worlds does) or not.
        [Test]
        public void ARoomBuildsAsTheRoomGeneratorSceneBuildsIt([Values(false, true)] bool buildWorlds)
        {
            RoomLabRecipe recipe = Recipe();
            recipe.BuildWorlds = buildWorlds;
            recipe.Room = new RoomChoice { DoorWest = true };   // everything Any, links included
            recipe.Content = AssetDatabase.LoadAssetAtPath<MapContentSettings>("Assets/Project/Data/Map/Content/StandardMapContentSettings.asset");

            for (int seed = 0; seed < 6; seed++)
            {
                string text = seed.ToString();
                RoomSample lab = RoomSampleBuilder.Build(recipe, text);
                Assert.IsTrue(lab.IsValid, lab.Message);

                // What the scene does in Play (RoomGenerator.BuildGraph and LayoutBuilder, then LevelBuilder's
                // layout), from the settings LevelBuilder builds with.
                LevelBuildSettings settings = buildWorlds ? recipe.BuildSettings.WithWorlds() : recipe.BuildSettings;
                Seed parsed = Seed.Parse(text);
                RoomRecipe room = recipe.Room.ToRecipe(parsed, settings, recipe.Content);
                MapGraph graph = RoomRecipeGraph.Build(room, parsed);
                LevelLayout scene = room.LayoutBuilder(settings).Build(graph, Vector2.one, parsed, recipe.Content);
                if (settings != recipe.BuildSettings) Object.DestroyImmediate(settings);

                Assert.AreEqual(graph.Nodes.Count, lab.Layout.Rooms.Count, $"seed {seed}: neighbours");
                foreach (MapNode node in graph.Nodes)
                {
                    LevelRoom ours = lab.Layout.Rooms[node.Id], theirs = scene.Rooms[node.Id];
                    Assert.AreEqual(theirs.Node.Type, ours.Node.Type, $"seed {seed}: room {node.Id}'s type");
                    Assert.AreEqual(theirs.Function, ours.Function, $"seed {seed}: room {node.Id}'s place");
                    Assert.AreEqual(theirs.Footprint.Bounds, ours.Footprint.Bounds, $"seed {seed}: room {node.Id}'s floor");
                    Assert.AreEqual(theirs.Form, ours.Form, $"seed {seed}: room {node.Id}'s world");
                    Assert.AreEqual(theirs.Outdoors, ours.Outdoors, $"seed {seed}: room {node.Id} outdoors");
                }
            }
        }

        [Test]
        public void NoFloorIsCutOffFromTheDoorways()
        {
            foreach (MapNodeType type in new[] { MapNodeType.Combat, MapNodeType.Treasure, MapNodeType.Shop, MapNodeType.Boss })
            {
                RoomLabRecipe recipe = Recipe(type);
                for (int seed = 0; seed < Seeds; seed++)
                {
                    RoomSample sample = RoomSampleBuilder.Build(recipe, seed.ToString());
                    Assert.IsTrue(sample.IsValid, sample.Message);
                    foreach (RoomIssue issue in sample.Issues)
                        StringAssert.DoesNotContain("can't be walked to", issue.Text, $"{type} seed {seed}: {sample.Room.DisplayName}");
                }
            }
        }

        // Every place for every faction: no furniture reaches into a wall, pillar, 45° wall, ledge
        // guard, stairs or another floor (PropObstruction) — on raised floors and angled walls too.
        [Test]
        public void NoFurnitureReachesIntoTheRoomsStructure()
        {
            RoomLabRecipe recipe = Recipe();
            recipe.Content = AssetDatabase.LoadAssetAtPath<MapContentSettings>("Assets/Project/Data/Map/Content/StandardMapContentSettings.asset");
            foreach (RoomFunction function in recipe.BuildSettings.Functions)
            {
                if (function == null || function.Landmark != null) continue;
                recipe.Room.PinPlace(function);
                for (int faction = 0; faction < recipe.Content.Factions.Count; faction++)
                    for (int seed = 1; seed <= 2; seed++)
                    {
                        recipe.Room.Faction = faction;
                        RoomSample sample = RoomSampleBuilder.Build(recipe, (seed * 7919 + faction).ToString());
                        Assert.IsTrue(sample.IsValid, sample.Message);
                        foreach (RoomIssue issue in sample.Issues)
                            StringAssert.DoesNotContain("reaches into", issue.Text, $"{sample.Room.LayoutName}, faction {faction}, seed {seed}");
                    }
            }
        }

        [Test]
        public void APinnedPlaceIsBuilt()
        {
            RoomLabRecipe recipe = Recipe();
            foreach (RoomFunction function in recipe.BuildSettings.Functions)
            {
                if (function == null || function.Landmark != null) continue;
                recipe.Room.PinPlace(function);
                RoomSample sample = RoomSampleBuilder.Build(recipe, "7");
                Assert.IsTrue(sample.IsValid, sample.Message);
                Assert.AreEqual(function, sample.Room.Function);
            }
        }

        [Test]
        public void WithoutBuildSettingsItSaysWhatIsMissing()
        {
            RoomSample sample = RoomSampleBuilder.Build(new RoomLabRecipe());
            Assert.IsFalse(sample.IsValid);
            StringAssert.Contains("Build Settings", sample.Message);
        }
    }
}
