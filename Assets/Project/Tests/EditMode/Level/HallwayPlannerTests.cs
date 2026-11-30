using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using CGD.Core;
using CGD.Level;
using CGD.Map;

namespace CGD.Tests
{
    // Hallway pieces stand against plain corridor wall on straight runs, off the corridor's ends,
    // kept apart, the same for the same seed; short passages hold nothing; a stairwell's corridor
    // has its cache by the shaft.
    public class HallwayPlannerTests
    {
        private static readonly HallwayDensity Dense = new(minCorridorTiles: 4, tilesPerPiece: 3f, spacing: 3,
                                                            stairwellCacheChance: 1f, emergencyMinTiles: 10, emergencyChance: 1f);

        // Room A, a corridor east along row 1 from x = 4 to `end`, and room B past it (on `deckB`).
        private static (LevelLayout layout, MapConnection link) Corridor(int end, int deckB = 0)
        {
            var graph = new MapGraph();
            MapNode a = graph.AddNode(MapNodeType.Combat, Vector2.zero);
            MapNode b = graph.AddNode(MapNodeType.Combat, Vector2.right);
            b.Deck = deckB;
            graph.Connect(a.Id, b.Id);
            var layout = new LevelLayout(1f, 8f);
            layout.AddRoom(new LevelRoom(a, RoomFootprint.Rectangle(new RectInt(0, 0, 4, 4)), null, 4f));
            layout.AddRoom(new LevelRoom(b, RoomFootprint.Rectangle(new RectInt(end + 1, 0, 4, 4)), null, 4f));
            var tiles = new List<Vector2Int>();
            for (int x = 4; x <= end; x++) tiles.Add(new Vector2Int(x, 1));
            MapConnection link = graph.GetConnection(a.Id, b.Id);
            layout.AddCorridor(link, 0, tiles);
            return (layout, link);
        }

        [Test]
        public void PiecesStandAgainstPlainWallOffTheEndsAndApart()
        {
            (LevelLayout layout, _) = Corridor(19);

            List<HallwaySpot> spots = HallwayPlanner.Plan(layout, Dense, new Seed(3));

            Assert.Greater(spots.Count, 2);
            for (int i = 0; i < spots.Count; i++)
            {
                HallwaySpot spot = spots[i];
                Assert.That(spot.Tile.x, Is.InRange(5, 18), "off the corridor's end tiles");
                Assert.IsFalse(layout.IsWalkable(0, spot.Tile + spot.Wall), "backed against wall");
                for (int j = i + 1; j < spots.Count; j++)
                    Assert.GreaterOrEqual(Mathf.Abs(spots[j].Tile.x - spot.Tile.x), Dense.Spacing, "kept apart");
            }
            Assert.IsTrue(spots.Exists(s => s.Kind == HallwayPieceKind.Emergency), "a long corridor has its supply case");
        }

        [Test]
        public void TheSameSeedPlansTheSameSpots()
        {
            (LevelLayout layout, _) = Corridor(19);

            List<HallwaySpot> first = HallwayPlanner.Plan(layout, Dense, new Seed(11));
            List<HallwaySpot> second = HallwayPlanner.Plan(layout, Dense, new Seed(11));

            Assert.AreEqual(first.Count, second.Count);
            for (int i = 0; i < first.Count; i++)
            {
                Assert.AreEqual(first[i].Tile, second[i].Tile);
                Assert.AreEqual(first[i].Wall, second[i].Wall);
                Assert.AreEqual(first[i].Kind, second[i].Kind);
            }
        }

        [Test]
        public void AShortPassageHoldsNothing()
        {
            (LevelLayout layout, _) = Corridor(6);

            Assert.IsEmpty(HallwayPlanner.Plan(layout, Dense, new Seed(3)));
        }

        [Test]
        public void AStairwellsCorridorHasItsCacheByTheShaft()
        {
            (LevelLayout layout, MapConnection link) = Corridor(19, deckB: 1);
            layout.AddStairwell(new LevelStairwell(link, 0, new RectInt(20, 1, 8, 2), new Vector2Int(19, 1), new Vector2Int(28, 1)));

            List<HallwaySpot> spots = HallwayPlanner.Plan(layout, Dense, new Seed(5));

            HallwaySpot cache = spots.Find(s => s.Kind == HallwayPieceKind.StairwellCache);
            Assert.AreEqual(HallwayPieceKind.StairwellCache, cache.Kind, "the stairwell's corridor has a cache");
            Assert.AreEqual(18, cache.Tile.x, "nearest the shaft, off the corridor's end tile");
        }

        [Test]
        public void AnOpenWellsCacheStandsAtTheBottomOfItsWell()
        {
            (LevelLayout layout, MapConnection link) = Corridor(19, deckB: 1);
            // Lanes along x from x = 20: the first on row 1, the well on row 2, the second on row 3; the landing at x = 24.
            layout.AddStairwell(new LevelStairwell(link, 0, new RectInt(20, 1, 5, 3), new Vector2Int(19, 1), new Vector2Int(19, 3), StairwellShape.OpenWell));

            List<HallwaySpot> caches = HallwayPlanner.Plan(layout, Dense, new Seed(5)).FindAll(s => s.Kind == HallwayPieceKind.StairwellCache);

            Assert.AreEqual(1, caches.Count);
            Assert.AreEqual(new Vector2Int(23, 2), caches[0].Tile, "in the well, by the landing");
            Assert.AreEqual(Vector2Int.right, caches[0].Wall, "backed against the landing's block");
        }

        [Test]
        public void ASwitchbacksCacheStandsInTheNookUnderItsUpperFlight()
        {
            (LevelLayout layout, MapConnection link) = Corridor(19, deckB: 1);
            // Lanes along x from the near end at x = 20: the first on row 1, the second on row 2, the landing at x = 24.
            var stairwell = new LevelStairwell(link, 0, new RectInt(20, 1, 5, 2), new Vector2Int(19, 1), new Vector2Int(19, 2), StairwellShape.Switchback);
            layout.AddStairwell(stairwell);

            List<HallwaySpot> spots = HallwayPlanner.Plan(layout, Dense, new Seed(5));

            List<HallwaySpot> caches = spots.FindAll(s => s.Kind == HallwayPieceKind.StairwellCache);
            Assert.AreEqual(1, caches.Count, "one cache, in the nook rather than the corridor");
            Assert.AreEqual(new Vector2Int(24, 2), caches[0].Tile, "under the upper flight's half of the landing");
            Assert.AreEqual(Vector2Int.right, caches[0].Wall, "backed against the far wall");
            Assert.AreEqual(0, caches[0].Deck, "on the lower deck's floor");
        }
    }
}
