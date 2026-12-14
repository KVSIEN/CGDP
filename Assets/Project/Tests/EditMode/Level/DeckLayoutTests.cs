using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using CGD.Core;
using CGD.Level;
using CGD.Map;

namespace CGD.Tests
{
    // Rooms on stacked decks: each deck is its own floor plan, a room climbed to stands over the
    // room it is climbed from, and every link between decks gets a stairwell, a shaft free on both
    // decks with a corridor to it from each room.
    public class DeckLayoutTests
    {
        private const string SettingsPath = "Assets/Project/Data/Level/DefaultLevelBuildSettings.asset";
        private static readonly Vector2 Spacing = new(100f, 100f);

        private static LevelBuildSettings _stairwellsOnly;

        // The default settings with every link between decks a stairwell beside its rooms (what these
        // tests are about); ALinkBetweenDecksCanRunThroughATallHall and StairCoreTests test the other ways.
        private static LevelBuildSettings Settings => _stairwellsOnly ??= RoomTestKit.WithDeckLinkChances(Asset, 0f, 0f);

        private static LevelBuildSettings Asset
        {
            get
            {
                var settings = AssetDatabase.LoadAssetAtPath<LevelBuildSettings>(SettingsPath);
                Assert.IsNotNull(settings, $"Missing {SettingsPath}");
                return settings;
            }
        }

        [OneTimeTearDown]
        public void DestroySettings()
        {
            if (_stairwellsOnly != null) Object.DestroyImmediate(_stairwellsOnly);
            _stairwellsOnly = null;
        }

        // Start, A on deck 0, then B and the Boss on deck `upper`, a row of cells eastward.
        private static (MapGraph graph, MapNode a, MapNode b) TwoDecks(int upper = 1)
        {
            var graph = new MapGraph();
            MapNode start = graph.AddNode(MapNodeType.Start, new Vector2(0f, 0f));
            MapNode a = graph.AddNode(MapNodeType.Combat, new Vector2(100f, 0f));
            MapNode b = graph.AddNode(MapNodeType.Combat, new Vector2(200f, 0f));
            MapNode boss = graph.AddNode(MapNodeType.Boss, new Vector2(300f, 0f));
            graph.Connect(start.Id, a.Id);
            graph.Connect(a.Id, b.Id);
            graph.Connect(b.Id, boss.Id);
            b.Deck = boss.Deck = upper;
            return (graph, a, b);
        }

        [Test]
        public void EachDeckKeepsItsOwnTiles()
        {
            var graph = new MapGraph();
            MapNode low = graph.AddNode(MapNodeType.Combat, Vector2.zero);
            MapNode high = graph.AddNode(MapNodeType.Combat, Vector2.zero);
            high.Deck = 1;
            var layout = new LevelLayout(1f, 8f);
            var footprint = RoomFootprint.Rectangle(new RectInt(0, 0, 4, 4));
            var lowRoom = new LevelRoom(low, footprint, null, 4f);
            var highRoom = new LevelRoom(high, footprint, null, 4f);
            layout.AddRoom(lowRoom);
            layout.AddRoom(highRoom);

            var tile = new Vector2Int(1, 1);
            Assert.AreSame(lowRoom, layout.RoomAt(0, tile));
            Assert.AreSame(highRoom, layout.RoomAt(1, tile));
            Assert.AreSame(lowRoom, layout.RoomAt(tile), "the deckless lookup reads the Start deck");
            CollectionAssert.AreEqual(new[] { 0, 1 }, new List<int>(layout.Decks));
            Assert.AreEqual(8f, layout.FloorHeight(1, tile));
            Assert.AreSame(highRoom, layout.RoomAtLocal(new Vector3(1.5f, 8.2f, 1.5f)), "standing on the upper deck");
            Assert.AreSame(lowRoom, layout.RoomAtLocal(new Vector3(1.5f, 1.7f, 1.5f)), "standing on the lower deck");
        }

        [Test]
        public void AnOpenAirRoomKeepsItsSkyUntilADeckStandsOverIt()
        {
            var park = ScriptableObject.CreateInstance<RoomFunction>();
            var serialized = new SerializedObject(park);
            serialized.FindProperty("_openCeiling").boolValue = true;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            try
            {
                var graph = new MapGraph();
                MapNode below = graph.AddNode(MapNodeType.Combat, Vector2.zero);
                MapNode aside = graph.AddNode(MapNodeType.Combat, Vector2.zero);
                MapNode over = graph.AddNode(MapNodeType.Combat, Vector2.zero);
                aside.Deck = over.Deck = 1;
                var layout = new LevelLayout(1f, 8f);
                var parkRoom = new LevelRoom(below, RoomFootprint.Rectangle(new RectInt(0, 0, 4, 4)), park, 4f);
                layout.AddRoom(parkRoom);
                layout.AddRoom(new LevelRoom(aside, RoomFootprint.Rectangle(new RectInt(10, 0, 4, 4)), null, 4f));
                Assert.IsTrue(layout.IsOpenToTheSky(parkRoom), "a deck above, but none of it over the park");

                layout.AddRoom(new LevelRoom(over, RoomFootprint.Rectangle(new RectInt(3, 3, 4, 4)), null, 4f));
                Assert.IsFalse(layout.IsOpenToTheSky(parkRoom), "a room above stands over a corner of the park");
            }
            finally
            {
                Object.DestroyImmediate(park);
            }
        }

        [Test]
        public void AOneDeckMapHasNoStairwells()
        {
            (MapGraph graph, _, _) = TwoDecks(upper: 0);
            LevelLayout layout = new LevelLayoutBuilder(Settings).Build(graph, Spacing, new Seed(1UL));

            Assert.IsEmpty(layout.Stairwells);
            Assert.IsFalse(layout.HasSeveralDecks);
        }

        [Test]
        public void ARoomClimbedToStandsOverTheRoomBelow()
        {
            (MapGraph graph, MapNode a, MapNode b) = TwoDecks();
            LevelLayout layout = new LevelLayoutBuilder(Settings).PlaceRooms(graph, Spacing, new Seed(1UL));

            LevelRoom lower = layout.Rooms[a.Id], upper = layout.Rooms[b.Id];
            Assert.IsTrue(lower.Footprint.Bounds.Overlaps(upper.Footprint.Bounds), "B is laid over A, not beside it");
        }

        // Sinking is held by what stands below (DeckClearance), not forbidden outright.
        [Test]
        public void AFloorOverTheDeckBelowNeverSinksIntoTheStoreyUnderIt()
        {
            LevelBuildSettings settings = Settings;
            for (int seed = 1; seed <= 6; seed++)
            {
                (MapGraph graph, MapNode a, MapNode b) = TwoDecks();
                LevelLayout layout = new LevelLayoutBuilder(settings).Build(graph, Spacing, new Seed((ulong)seed));
                LevelRoom lower = layout.Rooms[a.Id], upper = layout.Rooms[b.Id];

                Assert.IsTrue(layout.StandsOverTheDeckBelow(upper), $"seed {seed}: B is laid over A");
                float ceilingBelow = layout.DeckBase(lower.Deck) + lower.WallHeight + settings.FloorThickness;
                foreach (Vector2Int tile in upper.Footprint.Tiles)
                {
                    if (!lower.Footprint.Contains(tile)) continue;
                    float slabUnder = layout.FloorHeight(upper.Deck, tile) - settings.FloorThickness;
                    Assert.GreaterOrEqual(slabUnder, ceilingBelow - 1e-3f, $"seed {seed}: {tile} is sunk into A's ceiling");
                }
            }
        }

        // The room generator scene's room is laid out by the same builder as a map: a doorway set to
        // stairs gets a stairwell to a neighbour on the next deck, a corridor one a hallway.
        [Test]
        public void TheRoomGeneratorsDoorwaysGetStairwellsAndCorridorsAsAMapsLinksDo([Values(RoomDoorwayLink.StairsUp, RoomDoorwayLink.StairsDown)] RoomDoorwayLink stairs)
        {
            for (int seed = 1; seed <= 4; seed++)
            {
                var recipe = new RoomRecipe { DoorNorth = true, DoorEast = true, DoorSouth = false, LinkNorth = RoomDoorwayLink.Corridor, LinkEast = stairs };
                MapGraph graph = RoomRecipeGraph.Build(recipe, new Seed((ulong)seed).Stream());
                LevelLayout layout = recipe.LayoutBuilder(Settings).Build(graph, Vector2.one, new Seed((ulong)seed));
                string at = $"seed {seed}: " + string.Join("; ", layout.Warnings);

                Assert.IsTrue(layout.HasSeveralDecks, at);
                Assert.AreEqual(1, layout.Stairwells.Count, at);
                Assert.AreSame(graph.GetConnection(RoomRecipeGraph.RoomId, graph.Nodes[2].Id), layout.Stairwells[0].Connection, at);
                MapConnection hallway = graph.GetConnection(RoomRecipeGraph.RoomId, graph.Nodes[1].Id);
                int longest = 0;
                foreach (LevelCorridor corridor in layout.CorridorsOf(hallway)) longest = Mathf.Max(longest, corridor.Tiles.Count);
                Assert.Greater(longest, 1, $"{at}: the corridor doorway has a hallway, not one shared doorway tile");
            }
        }

        // A hatch ladder joins a room to the one stacked over it, on a tile both share and keep clear.
        [Test]
        public void AHatchLadderStandsOnATileBothStackedRoomsShareAndKeepClear()
        {
            int placed = 0;
            for (int seed = 1; seed <= 6; seed++)
            {
                (MapGraph graph, MapNode a, MapNode b) = TwoDecks();
                LevelLayout layout = new LevelLayoutBuilder(Settings).Build(graph, Spacing, new Seed((ulong)seed));
                layout.Ladders.Clear();
                LadderPlanner.Plan(layout, 1f, new Seed((ulong)seed));
                if (layout.Ladders.Count == 0) continue;
                placed++;

                LevelLadder ladder = layout.Ladders[0];
                LevelRoom lower = layout.Rooms[a.Id], upper = layout.Rooms[b.Id];
                string at = $"seed {seed}: {ladder.Tile} back {ladder.Back}";
                Assert.AreSame(graph.GetConnection(a.Id, b.Id), ladder.Connection, at);
                Assert.IsTrue(lower.Footprint.Contains(ladder.Tile) && upper.Footprint.Contains(ladder.Tile), $"{at}: under and over the hatch");
                Assert.IsTrue(upper.Footprint.Contains(ladder.Exit), $"{at}: stepped off onto the upper room's floor");
                foreach ((LevelRoom room, Vector2Int tile) in new[] { (lower, ladder.Tile), (upper, ladder.Tile), (upper, ladder.Exit) })
                {
                    Assert.AreEqual(0, room.Structure.LevelOf(tile), $"{at}: flat floor at {tile}");
                    Assert.IsTrue(room.Structure.Has(tile, RoomTileTags.Stairs) && room.Structure.Has(tile, RoomTileTags.Access), $"{at}: {tile} kept clear");
                }
                Assert.AreSame(ladder, layout.LadderAt(lower.Deck, ladder.Tile), at);
                Assert.AreSame(ladder, layout.LadderAt(upper.Deck, ladder.Tile), at);
            }
            Assert.Greater(placed, 0, "rooms stacked one over the other share a clear tile on some seed");
        }

        [Test]
        public void ALinkBetweenDecksGetsAStairwellFreeOnBothDecks([Values(1, -1)] int upper)
        {
            for (int seed = 1; seed <= 6; seed++)
            {
                (MapGraph graph, MapNode a, MapNode b) = TwoDecks(upper);
                LevelLayout layout = new LevelLayoutBuilder(Settings).Build(graph, Spacing, new Seed((ulong)seed));
                string at = $"seed {seed}: " + string.Join("; ", layout.Warnings);

                Assert.AreEqual(1, layout.Stairwells.Count, at);
                LevelStairwell stairwell = layout.Stairwells[0];
                Assert.AreSame(graph.GetConnection(a.Id, b.Id), stairwell.Connection, at);
                Assert.AreEqual(Mathf.Min(0, upper), stairwell.LowerDeck, at);

                foreach (Vector2Int tile in stairwell.Shaft.allPositionsWithin)
                {
                    Assert.IsNull(layout.RoomAt(stairwell.LowerDeck, tile), $"{at}: the shaft is out of every room below");
                    Assert.IsNull(layout.RoomAt(stairwell.UpperDeck, tile), $"{at}: and above");
                    Assert.IsTrue(layout.IsWalkable(stairwell.LowerDeck, tile) && layout.IsWalkable(stairwell.UpperDeck, tile), at);
                }

                var corridors = new List<LevelCorridor>(layout.CorridorsOf(stairwell.Connection));
                Assert.AreEqual(2, corridors.Count, $"{at}: a corridor on each deck");
                LevelCorridor low = corridors.Find(c => c.Deck == stairwell.LowerDeck), high = corridors.Find(c => c.Deck == stairwell.UpperDeck);
                Assert.IsNotNull(low, at);
                Assert.IsNotNull(high, at);
                CollectionAssert.Contains(low.Tiles, stairwell.LowerEntry, $"{at}: the lower corridor reaches the shaft's low end");
                CollectionAssert.Contains(high.Tiles, stairwell.UpperEntry, $"{at}: the upper corridor its high end");

                int doorways = layout.Doorways.FindAll(d => d.Connection == stairwell.Connection).Count;
                Assert.AreEqual(2, doorways, $"{at}: a doorway in each room");
                Assert.IsTrue(stairwell.Switchback, $"{at}: a switchback fits beside two rooms");
                AssertTouchesShaftOnlyAtItsEntry(low, stairwell, stairwell.LowerEntry, at);
                AssertTouchesShaftOnlyAtItsEntry(high, stairwell, stairwell.UpperEntry, at);
            }
        }

        [Test]
        public void ADecksViewSeesItsOwnRoomsAndCountsHeightFromItsFloor()
        {
            (MapGraph graph, MapNode a, MapNode b) = TwoDecks();
            LevelLayout layout = new LevelLayoutBuilder(Settings).Build(graph, Spacing, new Seed(1UL));
            LevelLayout upper = layout.ViewOf(1);

            Assert.IsTrue(upper.Rooms.ContainsKey(b.Id));
            Assert.IsFalse(upper.Rooms.ContainsKey(a.Id), "deck 0's rooms aren't in deck 1's view");
            Assert.AreEqual(0f, upper.DeckBase(1), "heights count from the view's own floor");
            Assert.AreEqual(-layout.DeckHeight, upper.DeckBase(0));
            Vector2Int inB = default;
            foreach (Vector2Int tile in upper.Rooms[b.Id].Footprint.Tiles) { inB = tile; break; }
            Assert.AreSame(upper.Rooms[b.Id], upper.RoomAt(inB), "the deckless lookup reads the view's deck");
            Assert.AreEqual(layout.Stairwells.Count, upper.Stairwells.Count);
            foreach (LevelDoorway doorway in upper.Doorways) Assert.AreEqual(1, doorway.Room.Deck);
        }

        [Test]
        public void ARoomUnderADeckKeepsBelowItsFloor()
        {
            (MapGraph graph, MapNode a, MapNode b) = TwoDecks();
            LevelBuildSettings settings = Settings;
            LevelLayout layout = new LevelLayoutBuilder(settings).PlaceRooms(graph, Spacing, new Seed(1UL));

            float most = settings.DeckHeight - settings.FloorThickness * 2f;
            Assert.LessOrEqual(layout.Rooms[a.Id].WallHeight, most, "deck 0 has a deck over it");
            float own = layout.Rooms[b.Id].Function != null && layout.Rooms[b.Id].Function.WallHeight > 0f
                ? layout.Rooms[b.Id].Function.WallHeight : settings.WallHeight;
            Assert.AreEqual(own, layout.Rooms[b.Id].WallHeight, "the top deck keeps its rooms' own height");
        }

        // A link up a deck from a tall hall runs through it: the hall rises into the deck above,
        // the upper room's corridor runs on that deck to a doorway a deck up the hall's wall, and the
        // hall's gallery opens under that doorway, its stair down to the floor; no stairwell. Built,
        // both decks' geometry goes up without a hitch. Where the hall has no wall for it, a stairwell.
        [Test]
        public void ALinkBetweenDecksCanRunThroughATallHall()
        {
            LevelBuildSettings settings = RoomTestKit.WithThroughHallChance(Asset, 1f);
            var atrium = AssetDatabase.LoadAssetAtPath<RoomFunction>("Assets/Project/Data/Level/Functions/GrandAtriumRoomFunction.asset");
            var galleria = AssetDatabase.LoadAssetAtPath<RoomLayout>("Assets/Project/Data/Level/Functions/Layouts/GrandAtrium/GalleriaRoomLayout.asset");
            Assert.IsNotNull(atrium);
            Assert.IsNotNull(galleria);
            int through = 0;
            try
            {
                for (int seed = 1; seed <= 6; seed++)
                {
                    var recipe = new RoomRecipe { Place = atrium, Layout = galleria, DoorNorth = false, DoorEast = true, DoorSouth = false, LinkEast = RoomDoorwayLink.HallUp };
                    MapGraph graph = RoomRecipeGraph.Build(recipe, new Seed((ulong)seed).Stream());
                    LevelLayout layout = recipe.LayoutBuilder(settings).Build(graph, Vector2.one, new Seed((ulong)seed));
                    string at = $"seed {seed}: " + string.Join("; ", layout.Warnings);
                    LevelRoom hall = layout.Rooms[RoomRecipeGraph.RoomId];
                    LevelDoorway high = layout.Doorways.Find(d => d.Room == hall && d.OpensOnDeckAbove);
                    if (high == null)
                    {
                        Assert.AreEqual(1, layout.Stairwells.Count, $"{at}: not through the hall, so a stairwell");
                        continue;
                    }
                    through++;

                    Assert.IsEmpty(layout.Stairwells, at);
                    Assert.Greater(hall.WallHeight, layout.DeckHeight, $"{at}: the hall rises into the deck above");
                    Assert.AreEqual(Mathf.RoundToInt(layout.DeckHeight / RoomElevation.StepHeight), high.Level, at);
                    Assert.AreEqual(hall.Deck + 1, high.CorridorDeck, at);
                    Gallery gallery = hall.Structure.GalleryAbove(high.RoomTile);
                    Assert.IsNotNull(gallery, $"{at}: the doorway opens onto a gallery");
                    Assert.AreEqual(high.Level, gallery.Level, at);
                    Assert.IsNull(layout.RoomAt(hall.Deck + 1, high.RoomTile), $"{at}: nothing over the hall on the deck above");
                    foreach (LevelCorridor corridor in layout.CorridorsOf(high.Connection))
                        Assert.AreEqual(hall.Deck + 1, corridor.Deck, $"{at}: the corridor runs on the deck above");
                    CollectionAssert.DoesNotContain(layout.Warnings, $"The doorway a deck up {hall.Node.Type} #{hall.Node.Id}'s wall has no gallery to open onto.");

                    var assets = new GeneratedAssets();
                    var lower = new GameObject("Lower");
                    var upper = new GameObject("Upper");
                    try
                    {
                        var geometry = new LevelGeometryBuilder(settings, assets);
                        geometry.Build(layout.ViewOf(hall.Deck), lower.transform);
                        geometry.Build(layout.ViewOf(hall.Deck + 1), upper.transform);
                        geometry.PlaceDoors(layout.ViewOf(hall.Deck), lower.transform);
                        geometry.PlaceDoors(layout.ViewOf(hall.Deck + 1), upper.transform);
                    }
                    finally
                    {
                        Object.DestroyImmediate(lower);
                        Object.DestroyImmediate(upper);
                        assets.DestroyAll();
                    }
                }
                Assert.Greater(through, 0, "a galleria has a wall for it at least once in six");
            }
            finally
            {
                Object.DestroyImmediate(settings);
            }
        }

        [Test]
        public void TheDeckAtAStairwellsFootBuildsItsFlightsAndLeavesItOpen()
        {
            (MapGraph graph, _, _) = TwoDecks();
            LevelBuildSettings settings = Settings;
            LevelLayout layout = new LevelLayoutBuilder(settings).Build(graph, Spacing, new Seed(1UL));
            Assert.AreEqual(1, layout.Stairwells.Count, string.Join("; ", layout.Warnings));

            var assets = new GeneratedAssets();
            var lower = new GameObject("Lower");
            var upper = new GameObject("Upper");
            try
            {
                var geometry = new LevelGeometryBuilder(settings, assets);
                geometry.Build(layout.ViewOf(0), lower.transform);
                geometry.Build(layout.ViewOf(1), upper.transform);

                LevelStairwell stairwell = layout.Stairwells[0];
                if (settings.StairsPrefab != null)
                    Assert.GreaterOrEqual(CountNamed(lower.transform, settings.StairsPrefab.name), FlightTiles(stairwell),
                                          "a flight on every shaft tile but a landing's, built with the lower deck");
                else
                    Assert.IsNotNull(lower.transform.Find("Stairs"), "the lower deck builds the shaft's flights");
            }
            finally
            {
                Object.DestroyImmediate(lower);
                Object.DestroyImmediate(upper);
                assets.DestroyAll();
            }
        }

        // Shaft tiles are open floor on both decks, so a corridor beside the shaft would open onto it.
        private static void AssertTouchesShaftOnlyAtItsEntry(LevelCorridor corridor, LevelStairwell stairwell, Vector2Int entry, string at)
        {
            foreach (Vector2Int tile in corridor.Tiles)
            {
                if (tile == entry) continue;
                foreach (Vector2Int step in new[] { Vector2Int.up, Vector2Int.down, Vector2Int.left, Vector2Int.right })
                    Assert.IsFalse(stairwell.Shaft.Contains(tile + step), $"{at}: {tile} of the deck {corridor.Deck} corridor opens onto the shaft");
            }
        }

        private static int FlightTiles(LevelStairwell stairwell)
        {
            int count = 0;
            foreach (Vector2Int tile in stairwell.Shaft.allPositionsWithin)
                if (stairwell.TryGetFlight(tile, out _, out _)) count++;
            return count;
        }

        private static int CountNamed(Transform root, string prefabName)
        {
            int count = 0;
            foreach (Transform child in root.GetComponentsInChildren<Transform>(true))
                if (child.parent == root && child.name.StartsWith(prefabName)) count++;
            return count;
        }
    }
}
