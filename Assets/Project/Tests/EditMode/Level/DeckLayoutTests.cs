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

        private static LevelBuildSettings Settings
        {
            get
            {
                var settings = AssetDatabase.LoadAssetAtPath<LevelBuildSettings>(SettingsPath);
                Assert.IsNotNull(settings, $"Missing {SettingsPath}");
                return settings;
            }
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

        [Test]
        public void AFloorOverTheDeckBelowNeverSinks()
        {
            for (int seed = 1; seed <= 6; seed++)
            {
                (MapGraph graph, _, MapNode b) = TwoDecks();
                LevelLayout layout = new LevelLayoutBuilder(Settings).Build(graph, Spacing, new Seed((ulong)seed));
                LevelRoom upper = layout.Rooms[b.Id];

                Assert.IsTrue(layout.StandsOverTheDeckBelow(upper), $"seed {seed}: B is laid over A");
                Assert.AreEqual(0, upper.Structure.LowestLevel, $"seed {seed}");
                foreach (Vector2Int tile in upper.Footprint.Tiles)
                    Assert.GreaterOrEqual(upper.Structure.LevelOf(tile), 0, $"seed {seed}: {tile} is sunk into the storey below");
            }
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
                    Assert.GreaterOrEqual(CountNamed(lower.transform, settings.StairsPrefab.name), stairwell.Shaft.width * stairwell.Shaft.height,
                                          "a flight on every shaft tile, built with the lower deck");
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

        private static int CountNamed(Transform root, string prefabName)
        {
            int count = 0;
            foreach (Transform child in root.GetComponentsInChildren<Transform>(true))
                if (child.parent == root && child.name.StartsWith(prefabName)) count++;
            return count;
        }
    }
}
