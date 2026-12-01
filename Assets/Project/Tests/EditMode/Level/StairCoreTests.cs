using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using CGD.Core;
using CGD.Level;
using CGD.Map;

namespace CGD.Tests
{
    // Stairs between two rooms stacked one over the other: inside them, a stair core cut out of both
    // floors with a doorway into each (StairCorePlaces); or beside them, a shaft placed for the
    // shortest corridors (StairwellSites), never one a corridor has to wind round.
    public class StairCoreTests
    {
        private const string SettingsPath = "Assets/Project/Data/Level/DefaultLevelBuildSettings.asset";
        private const int Width = 2, Length = 8;
        private static readonly Vector2 Spacing = new(100f, 100f);
        private static readonly StairwellShape[] Turning = { StairwellShape.Switchback, StairwellShape.Straight };

        private static LevelBuildSettings _coresAlways, _coresNever;

        private static LevelBuildSettings CoresAlways => _coresAlways ??= RoomTestKit.WithDeckLinkChances(Asset, 0f, 1f);
        private static LevelBuildSettings CoresNever  => _coresNever ??= RoomTestKit.WithDeckLinkChances(Asset, 0f, 0f);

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
            if (_coresAlways != null) Object.DestroyImmediate(_coresAlways);
            if (_coresNever != null) Object.DestroyImmediate(_coresNever);
            _coresAlways = _coresNever = null;
        }

        // --- Where a core stands (pure) ---

        [Test]
        public void ACoreKeepsFloorAllRoundItAndItsDoorwaysOpenIntoTheRooms()
        {
            RoomFootprint lower = RoomFootprint.Rectangle(new RectInt(0, 0, 14, 11));
            RoomFootprint upper = RoomFootprint.Rectangle(new RectInt(1, 0, 12, 12));
            Assert.IsTrue(StairCorePlaces.TryFind(lower, upper, Turning, Width, Length, out StairCorePlaces.Core core));

            Assert.AreEqual(StairwellShape.Switchback, core.Place.Shape, "the compact shape is tried first");
            AssertCut(lower, core.LowerCut, core.LowerDoor, core.Place.LowerEntry, "lower");
            AssertCut(upper, core.UpperCut, core.UpperDoor, core.Place.UpperEntry, "upper");
            Assert.IsTrue(lower.Without(core.LowerCut).Count == lower.Count - core.LowerCut.Count, "every cut tile was the lower room's");
        }

        [Test]
        public void RoomsTooSmallForACoreGetNone()
        {
            RoomFootprint room = RoomFootprint.Rectangle(new RectInt(0, 0, 6, 6));
            Assert.IsFalse(StairCorePlaces.TryFind(room, room, Turning, Width, Length, out _));
        }

        [Test]
        public void RoomsSideBySideShareNoFloorForACore()
        {
            RoomFootprint lower = RoomFootprint.Rectangle(new RectInt(0, 0, 14, 12));
            RoomFootprint upper = RoomFootprint.Rectangle(new RectInt(20, 0, 14, 12));
            Assert.IsFalse(StairCorePlaces.TryFind(lower, upper, Turning, Width, Length, out _));
        }

        [Test]
        public void ACuttingKeepsTheRoomsDoorwaysAndFindsNoneIntoTheCore()
        {
            RoomFootprint room = RoomFootprint.Rectangle(new RectInt(0, 0, 14, 12));
            Assert.IsTrue(StairCorePlaces.TryFind(room, room, Turning, Width, Length, out StairCorePlaces.Core core));
            RoomFootprint cut = room.Without(core.LowerCut);

            Assert.AreEqual(room.Sockets.Count, cut.Sockets.Count, "a hole closed all round opens no doorway spot");
            Assert.AreEqual(room.Bounds, cut.Bounds);
        }

        // The build settings cut every room's outside corners at 45°: a core still fits, and keeps out
        // of the square each cut reaches, so the cut never closes the walk round it.
        [Test]
        public void ARoomWithCutCornersTakesACoreClearOfThem()
        {
            const int cornerCut = 1;
            var bounds = new RectInt(0, 0, 14, 12);
            RoomFootprint room = RoomFootprint.Rectangle(bounds);
            Assert.IsTrue(StairCorePlaces.TryFind(room, room, Turning, Width, Length, out StairCorePlaces.Core core, cornerCut));

            int reach = cornerCut + 1;
            foreach (Vector2Int tile in core.LowerCut)
            {
                bool nearX = tile.x < bounds.xMin + reach || tile.x >= bounds.xMax - reach;
                bool nearY = tile.y < bounds.yMin + reach || tile.y >= bounds.yMax - reach;
                Assert.IsFalse(nearX && nearY, $"{tile} is in a cut corner");
            }
        }

        // A room whose walls follow an outline (corners cut, or curved) walls the core's hole on its
        // tiles' edges: its two-tile ends and its lobby's one-tile sides are no curve's steps.
        [Test]
        public void ACoresHoleIsWalledSquareInARoomWithAnOutline([Values(false, true)] bool curved)
        {
            var bounds = new RectInt(0, 0, 16, 14);
            var tiles = new List<Vector2Int>();
            foreach (Vector2Int tile in bounds.allPositionsWithin) tiles.Add(tile);
            var room = new RoomFootprint(tiles, curvedWalls: curved);
            Assert.IsTrue(StairCorePlaces.TryFind(room, room, Turning, Width, Length, out StairCorePlaces.Core core, cornerCut: 1));
            RoomFootprint cut = room.Without(core.LowerCut);

            RoomOutlinePlan outline = RoomOutline.Plan(cut, (_, _) => false, chamfer: 1, smoothing: curved ? 2 : 0);
            RectInt hole = core.Place.Shaft;
            hole.min -= Vector2Int.one;
            hole.max += Vector2Int.one;
            int walls = 0;
            foreach ((Vector2 from, Vector2 to) in outline.Segments)
            {
                if (!Near(hole, from) || !Near(hole, to)) continue;
                walls++;
                Assert.IsTrue(Mathf.Approximately(from.x, to.x) || Mathf.Approximately(from.y, to.y), $"{from}-{to} runs on a tile edge");
                Assert.AreEqual(from, new Vector2(Mathf.Round(from.x), Mathf.Round(from.y)), $"{from} is a tile corner");
            }
            Assert.Greater(walls, 0, "the hole is walled");
            foreach (Vector2Int tile in outline.CutTiles)
                Assert.IsFalse(core.Place.Shaft.Contains(tile), $"{tile}: no corner of the hole is cut");
        }

        private static bool Near(RectInt area, Vector2 point) =>
            point.x >= area.xMin - 0.01f && point.x <= area.xMax + 0.01f && point.y >= area.yMin - 0.01f && point.y <= area.yMax + 0.01f;

        // A curved room keeps two tiles of floor round a core: its diagonals take half of the tiles along them.
        [Test]
        public void ARoomWithCurvedWallsTakesACoreTwoTilesInFromItsWalls()
        {
            var tiles = new List<Vector2Int>();
            foreach (Vector2Int tile in new RectInt(0, 0, 16, 14).allPositionsWithin) tiles.Add(tile);
            var room = new RoomFootprint(tiles, curvedWalls: true);
            Assert.IsTrue(StairCorePlaces.TryFind(room, room, Turning, Width, Length, out StairCorePlaces.Core core));

            foreach (Vector2Int tile in core.LowerCut)
                Assert.IsTrue(room.IsInterior(tile, 2), $"{tile} has two tiles of floor all round it");
        }

        private static void AssertCut(RoomFootprint room, List<Vector2Int> cut, Vector2Int door, Vector2Int entry, string which)
        {
            CollectionAssert.Contains(cut, entry, $"the {which} lobby is cut");
            foreach (Vector2Int tile in cut)
            {
                Assert.IsTrue(room.IsInterior(tile, 1), $"{which}: {tile} has floor all round it");
                Assert.GreaterOrEqual(Vector2.Distance(tile + Vector2.one * 0.5f, room.Anchor), 2f, $"{which}: {tile} is off the middle");
            }
            Assert.IsTrue(room.Contains(door) && !cut.Contains(door), $"{which}: the doorway stands on the room's floor");
            Assert.AreEqual(1, Mathf.Abs(door.x - entry.x) + Mathf.Abs(door.y - entry.y), $"{which}: the doorway opens onto the lobby");
        }

        // --- Where a shaft beside the rooms stands (pure) ---

        [Test]
        public void AShaftBesideStackedRoomsFacesThemWithTheShortestCorridors()
        {
            var room = new RectInt(0, 0, 14, 12);
            var ring = new RectInt(room.xMin - 1, room.yMin - 1, room.width + 2, room.height + 2);
            System.Func<Vector2Int, bool> free = tile => !ring.Contains(tile);

            StairwellSites.Site best = default;
            bool found = false;
            foreach (StairwellSites.Site site in StairwellSites.Ranked(room, room, Turning, Width, Length, free, free))
            {
                best = site;
                found = true;
                break;
            }

            Assert.IsTrue(found, "a shaft fits beside two rooms stacked right over each other");
            StairwellPlaces.Place place = best.Place;
            Assert.AreEqual(StairwellShape.Switchback, place.Shape, "the compact shape, where it is as close");
            foreach (Vector2Int entry in new[] { place.LowerEntry, place.UpperEntry })
            {
                Assert.IsFalse(place.Shaft.Contains(entry + place.OutwardAt(entry)), "the corridor comes from outside the shaft");
                Assert.AreEqual(2, StairwellSites.LeastTiles(room, place, entry), $"{entry}: a corridor of two tiles from the room's wall");
            }
        }

        // --- Built (needs the build settings) ---

        [Test]
        public void StackedRoomsGetAStairCoreCutFromBothFloors()
        {
            int cores = 0;
            for (int seed = 1; seed <= 6; seed++)
            {
                (MapGraph graph, MapNode a, MapNode b) = TwoDecks();
                LevelLayout layout = new LevelLayoutBuilder(CoresAlways).Build(graph, Spacing, new Seed((ulong)seed));
                string at = $"seed {seed}: " + string.Join("; ", layout.Warnings);
                Assert.AreEqual(1, layout.Stairwells.Count, at);
                LevelStairwell stairwell = layout.Stairwells[0];
                if (!stairwell.InsideRooms) continue;
                cores++;

                LevelRoom lower = layout.Rooms[a.Id], upper = layout.Rooms[b.Id];
                foreach (Vector2Int tile in stairwell.Shaft.allPositionsWithin)
                {
                    Assert.IsFalse(lower.Footprint.Contains(tile) || upper.Footprint.Contains(tile), $"{at}: {tile} is cut from both floors");
                    Assert.IsTrue(lower.Footprint.Bounds.Contains(tile) && upper.Footprint.Bounds.Contains(tile), $"{at}: {tile} is inside both rooms");
                    Assert.IsTrue(layout.IsWalkable(stairwell.LowerDeck, tile) && layout.IsWalkable(stairwell.UpperDeck, tile), at);
                }

                List<LevelDoorway> doorways = layout.Doorways.FindAll(d => d.Connection == stairwell.Connection);
                Assert.AreEqual(2, doorways.Count, $"{at}: a doorway in each room");
                LevelDoorway low = doorways.Find(d => d.Room == lower), high = doorways.Find(d => d.Room == upper);
                Assert.AreEqual(stairwell.LowerEntry, low.OutsideTile, $"{at}: the lower doorway opens onto the lower lobby");
                Assert.AreEqual(stairwell.UpperEntry, high.OutsideTile, $"{at}: the upper doorway onto the upper lobby");
                Assert.IsTrue(layout.IsCorridor(lower.Deck, stairwell.LowerEntry) && layout.IsCorridor(upper.Deck, stairwell.UpperEntry), at);
                CollectionAssert.Contains(lower.Structure.Entrances, low.RoomTile, $"{at}: the core's doorway is one of the room's ways in");
                Assert.AreEqual(0, layout.Ladders.Count, $"{at}: no hatch ladder beside the core");
            }
            Assert.Greater(cores, 0, "two stacked rooms have room for a core on some seed");
        }

        [Test]
        public void AStairwellBesideStackedRoomsNeverWindsRoundIt()
        {
            for (int seed = 1; seed <= 6; seed++)
            {
                (MapGraph graph, MapNode a, MapNode b) = TwoDecks();
                LevelLayout layout = new LevelLayoutBuilder(CoresNever).Build(graph, Spacing, new Seed((ulong)seed));
                string at = $"seed {seed}: " + string.Join("; ", layout.Warnings);
                Assert.AreEqual(1, layout.Stairwells.Count, at);
                LevelStairwell stairwell = layout.Stairwells[0];
                Assert.IsFalse(stairwell.InsideRooms, at);

                foreach (LevelCorridor corridor in layout.CorridorsOf(stairwell.Connection))
                {
                    LevelRoom room = corridor.Deck == stairwell.LowerDeck ? layout.Rooms[a.Id] : layout.Rooms[b.Id];
                    Vector2Int entry = corridor.Deck == stairwell.LowerDeck ? stairwell.LowerEntry : stairwell.UpperEntry;
                    int straight = Steps(room.Footprint.Bounds, entry);
                    Assert.LessOrEqual(corridor.Tiles.Count, straight + 4, $"{at}: the deck {corridor.Deck} corridor runs about straight to its entry");
                }
            }
        }

        [Test]
        public void TheRoomGeneratorBuildsStairsInsideOrOutsideAsItsDoorwaySays(
            [Values(RoomDoorwayLink.StairCoreUp, RoomDoorwayLink.StairCoreDown, RoomDoorwayLink.StairsUp, RoomDoorwayLink.StairsDown)] RoomDoorwayLink link)
        {
            for (int seed = 1; seed <= 4; seed++)
            {
                var recipe = new RoomRecipe { DoorNorth = false, DoorEast = true, DoorSouth = false, LinkEast = link };
                MapGraph graph = RoomRecipeGraph.Build(recipe, new Seed((ulong)seed).Stream());
                LevelLayout layout = recipe.LayoutBuilder(CoresAlways).Build(graph, Vector2.one, new Seed((ulong)seed));
                string at = $"seed {seed}: " + string.Join("; ", layout.Warnings);

                Assert.AreEqual(1, layout.Stairwells.Count, $"{at}: the two floors are joined");
                bool inside = layout.Stairwells[0].InsideRooms;
                if (!link.IsStairCore()) Assert.IsFalse(inside, $"{at}: outside, whatever the settings' chance");
                else if (!inside) Assert.IsTrue(layout.Warnings.Exists(w => w.StartsWith("No room for stairs inside")), $"{at}: a core left out says why");
            }
        }

        // Start, A on deck 0, then B and the Boss on the deck above, a row of cells eastward: B is laid over A.
        private static (MapGraph graph, MapNode a, MapNode b) TwoDecks()
        {
            var graph = new MapGraph();
            MapNode start = graph.AddNode(MapNodeType.Start, new Vector2(0f, 0f));
            MapNode a = graph.AddNode(MapNodeType.Combat, new Vector2(100f, 0f));
            MapNode b = graph.AddNode(MapNodeType.Combat, new Vector2(200f, 0f));
            MapNode boss = graph.AddNode(MapNodeType.Boss, new Vector2(300f, 0f));
            graph.Connect(start.Id, a.Id);
            graph.Connect(a.Id, b.Id);
            graph.Connect(b.Id, boss.Id);
            b.Deck = boss.Deck = 1;
            return (graph, a, b);
        }

        private static int Steps(RectInt bounds, Vector2Int tile)
        {
            int dx = Mathf.Max(0, Mathf.Max(bounds.xMin - tile.x, tile.x - (bounds.xMax - 1)));
            int dy = Mathf.Max(0, Mathf.Max(bounds.yMin - tile.y, tile.y - (bounds.yMax - 1)));
            return dx + dy;
        }
    }
}
