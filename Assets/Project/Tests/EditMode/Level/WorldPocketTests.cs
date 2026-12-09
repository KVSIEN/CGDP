using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using CGD.Core;
using CGD.Editor;
using CGD.Level;
using CGD.Map;
using static CGD.Tests.RoomTestKit;

namespace CGD.Tests
{
    // Rework step 8, forms inside forms: a part of an outdoor room set aside, walled round and
    // built as the reality's other world (WorldPocketBuilder), and all six nestings of the shipped
    // worlds built through the Room Lab's pipeline.
    public class WorldPocketTests
    {
        private const string SettingsPath = "Assets/Project/Data/Level/DefaultLevelBuildSettings.asset";
        private const string ContentPath = "Assets/Project/Data/Map/Content/StandardMapContentSettings.asset";
        private static readonly Vector2Int[] Doors = { new(0, 12), new(23, 12) };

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

        // A pocket of a world whose outside is `inside`, 6–8 tiles a side.
        private WorldPocket PocketOf(RoomStructureRule inside)
        {
            var form = Make<WorldForm>();
            Set(form, "_outside", inside);
            var pocket = new WorldPocket();
            Set(pocket, "_form", form);
            Set(pocket, "_minSize", new Vector2Int(6, 6));
            Set(pocket, "_maxSize", new Vector2Int(8, 8));
            return pocket;
        }

        // Arrived by its first doorway, as RoomFlowPlanner would have it.
        private static RoomStructure Arrived(RoomStructure room)
        {
            room.SetArrival(room.Entrances[0]);
            return room;
        }

        [Test]
        public void TheRoomBuildsRoundThePocketAndThePocketWithinIt()
        {
            var outside = Make<FloorProbeRule>();
            var inside = Make<FloorProbeRule>();
            WorldPocket pocket = PocketOf(inside);
            for (int seed = 1; seed <= 10; seed++)
            {
                RoomStructure room = WorldPocketBuilder.Build(Arrived(Room(24, 24, Doors)), pocket, Stream(seed), (s, r) => outside.Apply(s, r));
                Assert.AreEqual(1, room.Pockets.Count, $"seed {seed}: a pocket");
                StructurePocket built = room.Pockets[0];

                foreach (Vector2Int tile in built.Area.allPositionsWithin)
                {
                    Assert.IsFalse(outside.Floor.Contains(tile), $"seed {seed}: the room's world saw no floor at {tile}");
                    Assert.IsTrue(inside.Floor.Contains(tile), $"seed {seed}: the pocket's world built on {tile}");
                    Assert.IsTrue(room.Has(tile, RoomTileTags.Enclosed), $"seed {seed}: {tile} set apart");
                }
                Assert.AreEqual(built.Area.width * built.Area.height, inside.Floor.Count, $"seed {seed}: the pocket's world saw its part alone");
                CollectionAssert.Contains(outside.Entrances, built.Mouth, $"seed {seed}: the room built round its doorway as a way in");
                CollectionAssert.AreEqual(new[] { built.Door }, inside.Entrances, $"seed {seed}: the pocket is entered by its doorway");
                CollectionAssert.DoesNotContain(room.Entrances, built.Mouth, $"seed {seed}: the room's own doorways are as they were");

                Assert.IsTrue(built.Area.xMin == 0 || built.Area.yMin == 0 || built.Area.xMax == 24 || built.Area.yMax == 24, $"seed {seed}: against a wall");
                foreach (Vector2Int tile in built.Area.allPositionsWithin)
                    foreach (Vector2Int side in new[] { Vector2Int.up, Vector2Int.down, Vector2Int.left, Vector2Int.right })
                    {
                        Vector2Int beyond = tile + side;
                        if (built.Area.Contains(beyond) || !room.Contains(beyond) || (tile == built.Door && beyond == built.Mouth)) continue;
                        Assert.IsTrue(room.IsPartitioned(tile, beyond), $"seed {seed}: walled between {tile} and {beyond}");
                    }
                Assert.IsFalse(room.IsPartitioned(built.Door, built.Mouth), $"seed {seed}: its doorway open");
                Assert.IsTrue(room.StaysConnected(System.Array.Empty<Vector2Int>()), $"seed {seed}: every tile reachable");
            }
        }

        [Test]
        public void WhatThePocketsWorldBuildsStaysWhereItWasBuilt()
        {
            WorldPocket pocket = PocketOf(Make<CaveStructureRule>());
            int rock = 0;
            for (int seed = 1; seed <= 10; seed++)
            {
                RoomStructure room = WorldPocketBuilder.Build(Arrived(Room(24, 24, Doors)), pocket, Stream(seed), (s, r) => { });
                if (room.Pockets.Count == 0) continue;
                RectInt area = room.Pockets[0].Area;
                foreach (StructurePillar pillar in room.Pillars)
                {
                    Assert.IsTrue(area.Contains(Vector2Int.FloorToInt(pillar.Position)), $"seed {seed}: rock only inside the pocket");
                    Assert.IsTrue(room.Has(Vector2Int.FloorToInt(pillar.Position), RoomTileTags.Structure), $"seed {seed}: its tile taken");
                    rock++;
                }
                room.AssignZones();
                Assert.IsTrue(room.StaysConnected(System.Array.Empty<Vector2Int>()), $"seed {seed}: every tile reachable");
            }
            Assert.Greater(rock, 0, "the cave's rock came with the pocket");
        }

        [Test]
        public void WithoutRoomForAPocketTheRoomIsBuiltAsBefore()
        {
            var outside = Make<FloorProbeRule>();
            WorldPocket pocket = PocketOf(Make<FloorProbeRule>());
            Set(pocket, "_minSize", new Vector2Int(9, 9));
            Set(pocket, "_maxSize", new Vector2Int(9, 9));
            RoomStructure room = WorldPocketBuilder.Build(Arrived(Room(12, 12, new Vector2Int(0, 6))), pocket, Stream(1), (s, r) => outside.Apply(s, r));
            Assert.AreEqual(0, room.Pockets.Count, "no pocket over a quarter of the floor");
            Assert.AreEqual(12 * 12, outside.Floor.Count, "the room's world built on all of it");
        }

        // A pocket of an underground world (a cave mouth in the highlands) stands under a roof of its
        // own, yet its floor is open ground of its world: that world's ground covers it, and only it.
        [Test]
        public void AnUndergroundPocketIsCoveredByItsOwnWorldsGround()
        {
            WorldPocket pocket = PocketOf(Make<FloorProbeRule>());
            var ground = Make<OvergrowthProfile>();
            Set(pocket.Form, "_outdoorGround", ground);
            Set(pocket.Form, "_outsideOpenToSky", false);
            RoomStructure structure = WorldPocketBuilder.Build(Arrived(Room(24, 24, Doors)), pocket, Stream(1), (s, r) => { });
            structure.AssignZones();
            Assert.AreEqual(1, structure.Pockets.Count, "a pocket");
            StructurePocket built = structure.Pockets[0];
            Assert.IsTrue(structure.IsRoofed(built.Door), "under its world's roof");
            Assert.IsFalse(structure.IsInRoofedSpace(built.Door), "but in no building");

            var world = Make<WorldForm>();
            Set(world, "_outside", Make<FloorProbeRule>());
            MapNode node = new MapGraph().AddNode(MapNodeType.Combat, Vector2.zero);
            var room = new LevelRoom(node, structure.Footprint, null, 8f, form: world, outdoors: true, pocket: pocket);
            room.AttachStructure(structure);
            var requests = new List<OvergrowthRequest>();
            OvergrowthSource.FromFactions(Make<LevelBuildSettings>()).AddRequests(room, requests);

            OvergrowthRequest pocketGround = requests.Find(request => request.Profile == ground);
            Assert.AreSame(ground, pocketGround.Profile, "the pocket's world's ground is asked for");
            foreach (Vector2Int tile in structure.Footprint.Tiles)
                Assert.AreEqual(built.Area.Contains(tile), pocketGround.Grows(tile), $"{tile}: the pocket's floor and nothing else");
        }

        [Test]
        public void TheSameSeedPlacesTheSamePocket()
        {
            WorldPocket pocket = PocketOf(Make<CaveStructureRule>());
            RoomStructure a = WorldPocketBuilder.Build(Arrived(Room(24, 24, Doors)), pocket, Stream(7), (s, r) => { });
            RoomStructure b = WorldPocketBuilder.Build(Arrived(Room(24, 24, Doors)), pocket, Stream(7), (s, r) => { });
            Assert.AreEqual(a.Pockets[0].Area, b.Pockets[0].Area);
            Assert.AreEqual(a.Pillars.Count, b.Pillars.Count);
        }

        // Each shipped world, pinned outdoors with its pocket in the Room Lab: the pocket is built
        // in most rooms, as the reality's other world, and the room stays whole.
        [Test]
        public void EachOfTheSixNestingsIsBuilt()
        {
            var settings = AssetDatabase.LoadAssetAtPath<LevelBuildSettings>(SettingsPath);
            var content = AssetDatabase.LoadAssetAtPath<MapContentSettings>(ContentPath);
            Assert.IsNotNull(settings);
            Assert.IsNotNull(content);
            var recipe = new RoomLabRecipe
            {
                BuildSettings = settings, Content = content,
                Room = new RoomChoice
                {
                    AnyType = false, Type = MapNodeType.Combat, Section = RoomChoice.None, Tier = 1,
                    LinkNorth = RoomDoorwayLink.Direct, LinkEast = RoomDoorwayLink.Direct,
                    LinkSouth = RoomDoorwayLink.Direct, LinkWest = RoomDoorwayLink.Direct,
                },
            };

            int nestings = 0;
            for (int faction = 0; faction < content.Factions.Count; faction++)
            {
                FactionDesign design = settings.DesignFor(content.Factions[faction]);
                if (design == null) continue;
                foreach (FormPreference preference in design.Forms)
                {
                    WorldForm form = preference.Form;
                    Assert.IsNotNull(form.Pocket, $"{form.name} has a pocket");
                    Assert.IsTrue(design.HasForm(form.Pocket.Form), $"{form.name}'s pocket is its reality's other world");
                    Assert.AreNotSame(form, form.Pocket.Form, $"{form.name}'s pocket is another world");
                    nestings++;

                    int built = 0;
                    for (int seed = 1; seed <= 4; seed++)
                    {
                        RoomRecipe room = recipe.Resolve(seed.ToString());
                        room.Faction = faction;
                        room.BreachFaction = MapNode.NoFaction;
                        room.Form = form;
                        room.Setting = FormSetting.OutdoorsWithPocket;
                        RoomSample sample = RoomSampleBuilder.Build(room, settings, content, seed.ToString());
                        Assert.IsTrue(sample.IsValid, $"{form.name}, seed {seed}: {sample.Message}");
                        Assert.AreSame(form.Pocket, sample.Room.Pocket, $"{form.name}, seed {seed}: the pin asks for the pocket");
                        RoomStructure structure = sample.Room.Structure;
                        Assert.IsTrue(structure.StaysConnected(System.Array.Empty<Vector2Int>()), $"{form.name}, seed {seed}: every tile reachable");
                        if (structure.Pockets.Count == 0) continue;

                        built++;
                        StructurePocket pocket = structure.Pockets[0];
                        Assert.AreSame(form.Pocket.Form, pocket.Form, $"{form.name}, seed {seed}");
                        Assert.AreSame(pocket.Form, sample.Room.FormAt(pocket.Door), $"{form.name}, seed {seed}: its tiles are its world's");
                        Assert.AreSame(form, sample.Room.FormAt(pocket.Mouth), $"{form.name}, seed {seed}: the room's are the room's");
                        StringAssert.Contains(" round ", sample.Room.WorldName);
                    }
                    Assert.GreaterOrEqual(built, 3, $"{form.name}: a pocket in most rooms pinned to have one");
                }
            }
            Assert.AreEqual(6, nestings, "three realities, two worlds each");
        }
    }
}
