using NUnit.Framework;
using UnityEditor;
using CGD.Core;
using CGD.Level;
using CGD.Map;

namespace CGD.Tests
{
    // The made-up room's choices (the room generator scene's and the Room Lab's): a seed always
    // makes the same room, one pinned choice never changes what the others roll to, a room shared
    // by two factions never has the same one twice, and a recipe becomes a graph of the room and
    // its neighbours, the first the way in.
    public class RoomChoiceTests
    {
        private const string ContentPath = "Assets/Project/Data/Map/Content/StandardMapContentSettings.asset";

        private static MapContentSettings Content => AssetDatabase.LoadAssetAtPath<MapContentSettings>(ContentPath);

        [Test]
        public void ASeedAlwaysRollsTheSameRoom()
        {
            var choice = new RoomChoice { SeedText = "41" };

            RoomRecipe first = choice.ToRecipe(choice.ResolveSeed(), null, Content);
            RoomRecipe second = choice.ToRecipe(choice.ResolveSeed(), null, Content);

            Assert.AreEqual(first.Type, second.Type);
            Assert.AreEqual(first.Faction, second.Faction);
            Assert.AreEqual(first.Section, second.Section);
            Assert.AreEqual(first.Tier, second.Tier);
        }

        [Test]
        public void PinningTheTypeLeavesTheOtherRollsAlone()
        {
            var open = new RoomChoice { SeedText = "7" };
            var pinned = new RoomChoice { SeedText = "7", AnyType = false, Type = MapNodeType.Stealth };

            RoomRecipe rolled = open.ToRecipe(open.ResolveSeed(), null, Content);
            RoomRecipe fixedType = pinned.ToRecipe(pinned.ResolveSeed(), null, Content);

            Assert.AreEqual(MapNodeType.Stealth, fixedType.Type);
            Assert.AreEqual(rolled.Faction, fixedType.Faction);
            Assert.AreEqual(rolled.Section, fixedType.Section);
            Assert.AreEqual(rolled.Tier, fixedType.Tier);
        }

        [Test]
        public void ABreachComesFromAnotherFactionThanTheHolder()
        {
            Assume.That(Content.Factions.Count, Is.GreaterThan(1));
            for (int seed = 0; seed < 40; seed++)
            {
                var choice = new RoomChoice { AnyType = false, Type = MapNodeType.Breach };

                RoomRecipe recipe = choice.ToRecipe(new Seed((ulong)seed), null, Content);

                Assert.AreNotEqual(recipe.Faction, recipe.BreachFaction, $"seed {seed}");
                Assert.That(recipe.BreachFaction, Is.InRange(0, Content.Factions.Count - 1));
            }
        }

        [Test]
        public void AMixedRoomIsHeldByTwoDifferentFactions()
        {
            Assume.That(Content.Factions.Count, Is.GreaterThan(1));
            for (int seed = 0; seed < 40; seed++)
            {
                var choice = new RoomChoice { AnyType = false, Type = MapNodeType.Combat, Faction = RoomChoice.Mixed };

                RoomRecipe recipe = choice.ToRecipe(new Seed((ulong)seed), null, Content);

                Assert.That(recipe.Faction, Is.InRange(0, Content.Factions.Count - 1), $"seed {seed}");
                Assert.That(recipe.BreachFaction, Is.InRange(0, Content.Factions.Count - 1), $"seed {seed}");
                Assert.AreNotEqual(recipe.Faction, recipe.BreachFaction, $"seed {seed}");
            }
        }

        [Test]
        public void APinnedSecondFactionIsKeptAndTheHolderRolledAroundIt()
        {
            Assume.That(Content.Factions.Count, Is.GreaterThan(1));
            for (int seed = 0; seed < 40; seed++)
            {
                var choice = new RoomChoice { Faction = RoomChoice.Mixed, SecondFaction = 0 };

                RoomRecipe recipe = choice.ToRecipe(new Seed((ulong)seed), null, Content);

                Assert.AreEqual(0, recipe.BreachFaction, $"seed {seed}");
                Assert.AreNotEqual(0, recipe.Faction, $"seed {seed}");
            }
        }

        [Test]
        public void AOneFactionRoomHasNoSecondAndANoneRoomHasNoFaction()
        {
            var one = new RoomChoice { AnyType = false, Type = MapNodeType.Combat, Faction = 0 };
            var none = new RoomChoice { AnyType = false, Type = MapNodeType.Combat, Faction = RoomChoice.None };

            RoomRecipe held = one.ToRecipe(new Seed(3UL), null, Content);
            RoomRecipe plain = none.ToRecipe(new Seed(3UL), null, Content);

            Assert.AreEqual(0, held.Faction);
            Assert.AreEqual(MapNode.NoFaction, held.BreachFaction);
            Assert.AreEqual(MapNode.NoFaction, plain.Faction);
            Assert.AreEqual(MapNode.NoFaction, plain.BreachFaction);
        }

        [Test]
        public void TheFloorLevelsKeepAnyDepthAndHeight()
        {
            var choice = new RoomChoice { LowestLevel = -50, HighestLevel = 30 };

            RoomRecipe recipe = choice.ToRecipe(new Seed(1UL), null, Content);

            Assert.AreEqual(-50, recipe.LowestLevel);
            Assert.AreEqual(30, recipe.HighestLevel);
        }

        [Test]
        public void FloorLevelsPastTheBuildsRangeAreKeptAndAnyTakesTheBuilds()
        {
            var settings = UnityEngine.ScriptableObject.CreateInstance<LevelBuildSettings>();
            var serialized = new SerializedObject(settings);
            serialized.FindProperty("_lowestLevel").intValue = -3;
            serialized.FindProperty("_highestLevel").intValue = 3;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            try
            {
                RoomRecipe past = new RoomChoice { LowestLevel = -25, HighestLevel = 40 }.ToRecipe(new Seed(1UL), settings, Content);
                RoomRecipe any = new RoomChoice().ToRecipe(new Seed(1UL), settings, Content);

                Assert.AreEqual(-25, past.LowestLevel);
                Assert.AreEqual(40, past.HighestLevel);
                Assert.AreEqual(-3, any.LowestLevel);
                Assert.AreEqual(3, any.HighestLevel);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(settings);
            }
        }

        [Test]
        public void TheFloorLevelsAlwaysTakeInTheDoorwaysLevel()
        {
            var choice = new RoomChoice { LowestLevel = 2, HighestLevel = -3 };

            RoomRecipe recipe = choice.ToRecipe(new Seed(1UL), null, Content);

            Assert.AreEqual(0, recipe.LowestLevel);
            Assert.AreEqual(0, recipe.HighestLevel);
        }

        [Test]
        public void AnEmptySeedRollsAFreshOneAndATypedSeedIsKept()
        {
            var typed = new RoomChoice { SeedText = " banana " };

            Assert.AreEqual(Seed.Parse("banana"), typed.ResolveSeed());
            Assert.AreNotEqual(new RoomChoice().ResolveSeed(), new RoomChoice().ResolveSeed());
        }

        [Test]
        public void ASeedRollsTheSameNeighbours()
        {
            var recipe = new RoomRecipe { Type = MapNodeType.Combat, DoorNorth = true, DoorEast = true, DoorSouth = true, DoorWest = true };

            MapGraph first = RoomRecipeGraph.Build(recipe, new Seed(11));
            MapGraph second = RoomRecipeGraph.Build(recipe, new Seed(11));

            Assert.AreEqual(1 + recipe.DoorCount, first.Nodes.Count);
            for (int i = 0; i < first.Nodes.Count; i++)
                Assert.AreEqual(first.Nodes[i].Type, second.Nodes[i].Type, $"node {i}");
        }

        [Test]
        public void WithRollsEachNeighbourIsARoomJoinedOnlyToTheRoomAndTheFirstIsTheStart()
        {
            var recipe = new RoomRecipe { Type = MapNodeType.Combat, DoorNorth = true, DoorEast = true, DoorSouth = true, DoorWest = true };

            MapGraph graph = RoomRecipeGraph.Build(recipe, new Seed(7).Stream());

            Assert.AreEqual(1 + recipe.DoorCount, graph.Nodes.Count);
            Assert.AreEqual(MapNodeType.Start, graph.Nodes[1].Type);
            for (int i = 1; i < graph.Nodes.Count; i++)
            {
                Assert.AreNotEqual(MapNodeType.Junction, graph.Nodes[i].Type);
                var linked = new System.Collections.Generic.List<int>();
                graph.GetNeighbors(graph.Nodes[i].Id, linked);
                Assert.AreEqual(1, linked.Count, $"neighbour {i} has one doorway");
            }
        }

        [Test]
        public void EachDoorwaysLinkJoinsItsNeighbourAsAMapLinkWould()
        {
            var recipe = new RoomRecipe
            {
                DoorNorth = true, DoorEast = true, DoorSouth = true, DoorWest = true,
                LinkNorth = RoomDoorwayLink.Direct, LinkEast = RoomDoorwayLink.Corridor,
                LinkSouth = RoomDoorwayLink.StairsUp, LinkWest = RoomDoorwayLink.StairsDown,
            };

            MapGraph graph = RoomRecipeGraph.Build(recipe, new Seed(7).Stream());

            (bool direct, int deck)[] expected = { (true, 0), (false, 0), (false, 1), (false, -1) };
            for (int i = 0; i < expected.Length; i++)
            {
                MapNode neighbour = graph.Nodes[i + 1];
                MapConnection link = graph.GetConnection(RoomRecipeGraph.RoomId, neighbour.Id);
                Assert.AreEqual(expected[i].direct, link.Direct, $"side {i}: direct");
                Assert.AreEqual(expected[i].deck, neighbour.Deck, $"side {i}: deck");
            }
        }

        [Test]
        public void TheStartIsTheFirstNeighbourOnItsDeck()
        {
            var recipe = new RoomRecipe { DoorNorth = true, DoorEast = false, DoorSouth = false, LinkNorth = RoomDoorwayLink.StairsDown };

            MapGraph graph = RoomRecipeGraph.Build(recipe, new Seed(1));

            Assert.AreEqual(-1, graph.FindFirst(MapNodeType.Start).Deck);
        }

        [Test]
        public void PinningADoorwaysLinkNeverChangesTheRestOfTheRoom()
        {
            var open = new RoomChoice { SeedText = "9", DoorWest = true };
            var pinned = new RoomChoice { SeedText = "9", DoorWest = true, LinkNorth = RoomDoorwayLink.StairsUp };

            RoomRecipe a = open.ToRecipe(open.ResolveSeed(), null, Content);
            RoomRecipe b = pinned.ToRecipe(pinned.ResolveSeed(), null, Content);

            Assert.AreEqual(RoomDoorwayLink.StairsUp, b.LinkNorth);
            Assert.AreEqual(a.Type, b.Type);
            Assert.AreEqual(a.Faction, b.Faction);
            Assert.AreEqual(a.LinkEast, b.LinkEast);
            Assert.AreEqual(a.LinkSouth, b.LinkSouth);
            Assert.AreEqual(a.LinkWest, b.LinkWest);
            Assert.AreNotEqual(RoomDoorwayLink.Any, a.LinkNorth, "an Any link is rolled");
        }

        [Test]
        public void AMixedRoomKeepsItsSecondFactionWhateverItsType()
        {
            var recipe = new RoomRecipe { Type = MapNodeType.Combat, Faction = 0, BreachFaction = 1 };

            MapGraph graph = RoomRecipeGraph.Build(recipe, new Seed(1));

            Assert.IsTrue(graph.TryGetNode(RoomRecipeGraph.RoomId, out MapNode room));
            Assert.AreEqual(1, room.BreachFaction);
        }
    }
}
