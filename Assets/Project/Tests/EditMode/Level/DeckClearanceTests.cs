using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using CGD.Level;
using CGD.Map;

namespace CGD.Tests
{
    // Floor levels between stacked decks follow the space each room has: a floor over the deck
    // below sinks only as far as the ceilings under it leave room for, a room with nothing of the
    // deck above over it keeps its own height, and a point is on the deck whose floor it stands on.
    public class DeckClearanceTests
    {
        private const string SettingsPath = "Assets/Project/Data/Level/DefaultLevelBuildSettings.asset";
        private const string HangarPath = "Assets/Project/Data/Level/Functions/HangarRoomFunction.asset";
        private const float DeckHeight = 8f;

        private static LevelBuildSettings Settings
        {
            get
            {
                var settings = AssetDatabase.LoadAssetAtPath<LevelBuildSettings>(SettingsPath);
                Assert.IsNotNull(settings, $"Missing {SettingsPath}");
                return settings;
            }
        }

        private MapGraph _graph;

        [SetUp]
        public void NewGraph() => _graph = new MapGraph();

        // Each room its own node of one graph, so no two share an id.
        private LevelRoom Room(LevelLayout layout, int deck, RectInt area, float height, RoomFunction function = null)
        {
            MapNode node = _graph.AddNode(MapNodeType.Combat, Vector2.zero);
            node.Deck = deck;
            var room = new LevelRoom(node, RoomFootprint.Rectangle(area), function, height);
            layout.AddRoom(room);
            return room;
        }

        private static int LowestOver(LevelLayout layout, LevelRoom room, LevelBuildSettings settings) =>
            new DeckClearance(layout, settings, new CorridorClimbs(layout), settings.HighestLevel).LowestLevelOver(room);

        [TestCase(4f, -3)]
        [TestCase(6f, -1)]
        [TestCase(7.6f, 0)]
        public void AFloorOverTheDeckBelowSinksAsFarAsTheCeilingsUnderItLeaveRoom(float heightBelow, int lowest)
        {
            LevelBuildSettings settings = Settings;
            var layout = new LevelLayout(settings.TileSize, DeckHeight);
            Room(layout, 0, new RectInt(0, 0, 6, 6), heightBelow);
            LevelRoom upper = Room(layout, 1, new RectInt(2, 2, 6, 6), 4f);

            // 8 m between the decks, less the ceiling below and both slabs.
            Assert.AreEqual(lowest, LowestOver(layout, upper, settings));
        }

        [Test]
        public void AFloorWithNothingUnderItIsHeldOnlyByTheRangeAskedFor()
        {
            LevelBuildSettings settings = Settings;
            var layout = new LevelLayout(settings.TileSize, DeckHeight);
            Room(layout, 0, new RectInt(0, 0, 4, 4), 7.6f);
            LevelRoom upper = Room(layout, 1, new RectInt(20, 20, 4, 4), 4f);

            Assert.AreEqual(RoomElevation.AnyLowest, LowestOver(layout, upper, settings));
        }

        [Test]
        public void ARoomWithNothingOfTheDeckAboveOverItKeepsItsOwnHeight()
        {
            LevelBuildSettings settings = Settings;
            var hangar = AssetDatabase.LoadAssetAtPath<RoomFunction>(HangarPath);
            Assert.IsNotNull(hangar, $"Missing {HangarPath}");
            Assert.Greater(settings.WallHeightOf(hangar), settings.MostHeightUnderADeck, "the hangar is taller than a room under a deck may be");

            var layout = new LevelLayout(settings.TileSize, settings.DeckHeight);
            LevelRoom open = Room(layout, 0, new RectInt(0, 0, 6, 6), settings.MostHeightUnderADeck, hangar);
            LevelRoom covered = Room(layout, 0, new RectInt(30, 0, 6, 6), settings.MostHeightUnderADeck, hangar);
            Room(layout, 1, new RectInt(32, 2, 4, 4), 4f);
            Room(layout, 1, new RectInt(6, 0, 4, 4), 4f);   // beside the open one, on the ring its walls stand on

            DeckClearance.LiftCeilings(layout, settings);

            Assert.AreEqual(settings.MostHeightUnderADeck, covered.WallHeight, "a room of the deck above stands over it");
            Assert.AreEqual(settings.MostHeightUnderADeck, open.WallHeight, "the room beside it stands on its wall's ring");

            var clear = new LevelLayout(settings.TileSize, settings.DeckHeight);
            LevelRoom alone = Room(clear, 0, new RectInt(0, 0, 6, 6), settings.MostHeightUnderADeck, hangar);
            Room(clear, 1, new RectInt(20, 0, 4, 4), 4f);
            DeckClearance.LiftCeilings(clear, settings);
            Assert.AreEqual(settings.WallHeightOf(hangar), alone.WallHeight, "nothing over it: its own height");
            Assert.IsTrue(DeckClearance.ReachesIntoDeckAbove(clear, alone, settings), "so the deck above keeps off it");
        }

        [Test]
        public void APointIsOnTheDeckWhoseFloorItStandsOn()
        {
            var layout = new LevelLayout(1f, DeckHeight);
            LevelRoom tall = Room(layout, 0, new RectInt(0, 0, 4, 4), 10f);
            LevelRoom lower = Room(layout, 0, new RectInt(10, 0, 4, 4), 4f);
            LevelRoom upper = Room(layout, 1, new RectInt(10, 0, 4, 4), 4f);

            Assert.AreSame(tall, layout.RoomAtLocal(new Vector3(1.5f, 9f, 1.5f)), "high in a tall room with no deck over it");
            Assert.AreSame(lower, layout.RoomAtLocal(new Vector3(11.5f, 0.5f, 1.5f)));
            Assert.AreSame(upper, layout.RoomAtLocal(new Vector3(11.5f, DeckHeight + 0.5f, 1.5f)));
            Assert.AreEqual(1, layout.DeckAtLocal(new Vector3(30f, DeckHeight + 0.5f, 30f)), "off every floor the height decides");
        }

        [Test]
        public void ARoomsStoreyIsItsDecksUnlessItsWallsReachPast()
        {
            var layout = new LevelLayout(1f, DeckHeight);
            LevelRoom plain = Room(layout, 0, new RectInt(0, 0, 4, 4), 4f);
            LevelRoom tall = Room(layout, 0, new RectInt(10, 0, 4, 4), 10f);
            Room(layout, 1, new RectInt(20, 0, 4, 4), 4f);

            Assert.AreEqual(layout.StoreyOf(0), layout.StoreyOf(plain));
            Assert.AreEqual(10f, layout.StoreyOf(tall).y, 1e-4f);
        }
    }
}
