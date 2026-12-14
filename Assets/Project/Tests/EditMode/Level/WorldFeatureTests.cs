using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using CGD.Core;
using CGD.Level;

namespace CGD.Tests
{
    // The features a world's sites are built as (WorldFeature): a building, a building from a plan
    // (a keep of several rooms), a hamlet round a green, ruins and clusters (a camp, a graveyard), each on flat ground, and
    // the place hosted by the features that can; and the sizes they share (SiteSize).
    public class WorldFeatureTests
    {
        private readonly List<Object> _made = new();

        [TearDown]
        public void DestroyMade()
        {
            foreach (Object made in _made) Object.DestroyImmediate(made);
            _made.Clear();
        }

        private T Make<T>() where T : ScriptableObject
        {
            var made = ScriptableObject.CreateInstance<T>();
            _made.Add(made);
            return made;
        }

        private static void Set(object target, string name, object value)
        {
            FieldInfo field = null;
            for (System.Type type = target.GetType(); field == null && type != null; type = type.BaseType)
                field = type.GetField(name, BindingFlags.NonPublic | BindingFlags.Instance);
            field.SetValue(target, value);
        }

        private static RandomStream Stream(int seed) => new(new Seed((ulong)seed));

        // A flat 24 × 24 room, entered from the west; the site 4 tiles round, clear of the room's centre spot.
        private static WorldSite Site(out RoomStructure room)
        {
            var doors = new[] { new Vector2Int(0, 4) };
            room = new RoomStructurePlanner().Prepare(RoomFootprint.Rectangle(new RectInt(0, 0, 24, 24)), 6f, doors);
            room.SetArrival(doors[0]);
            return WorldSite.Round(room, SiteSlot.Plot, new Vector2Int(17, 17), 4, doors[0], new List<RectInt>());
        }

        private PavilionKind Kind(string name, int min, int max) =>
            new() { Function = Make<RoomFunction>(), Name = name, MinSize = new Vector2Int(min, min), MaxSize = new Vector2Int(max, max) };

        private static int Spaces(RoomStructure room, RoomFunction except = null)
        {
            int count = 0;
            foreach (StructureSpace space in room.Spaces) if (space.Function != except) count++;
            return count;
        }

        [Test]
        public void ABuildingFeatureHostsThePlaceOrStandsOneOfItsBuildings()
        {
            var feature = Make<BuildingFeature>();
            Set(feature, "_buildings", new[] { Kind("Cottage", 3, 4) });
            var place = Make<RoomFunction>();

            WorldSite site = Site(out RoomStructure hosted);
            Assert.IsTrue(feature.TryBuild(site, new HostedPlace(place, null), Stream(1)));
            Assert.AreEqual(place, hosted.Spaces[0].Function);

            site = Site(out RoomStructure plain);
            Assert.IsTrue(feature.TryBuild(site, null, Stream(1)));
            Assert.AreEqual("Cottage", plain.Spaces[0].Name);
        }

        [Test]
        public void AKeepIsABuildingOfSeveralRoomsWithThePlaceAtTheBack()
        {
            var plan = AssetDatabase.LoadAssetAtPath<BuildingPlan>("Assets/Project/Data/Level/Buildings/BioCastleBuildingPlan.asset");
            var feature = Make<PlanBuildingFeature>();
            Set(feature, "_plan", plan);
            Assert.IsTrue(feature.CanHost);
            var place = Make<RoomFunction>();
            for (int seed = 1; seed <= 5; seed++)
            {
                WorldSite site = Site(out RoomStructure room);
                Assert.IsTrue(feature.TryBuild(site, new HostedPlace(place, null), Stream(seed)), $"seed {seed}: the keep stands");
                Assert.GreaterOrEqual(room.Spaces.Count, 3, $"seed {seed}: rooms off a hall");
                Assert.AreEqual(room.Spaces.Count - 1, Spaces(room, place), $"seed {seed}: the place has one");
                room.AssignZones();
                foreach (StructureSpace space in room.Spaces) Assert.IsTrue(space.Roofed, $"seed {seed}: under its roof");
                Assert.IsTrue(room.StaysConnected(System.Array.Empty<Vector2Int>()), $"seed {seed}: the room stays whole");
            }
        }

        [Test]
        public void AHamletsHousesStandRoundAnOpenGreen()
        {
            var feature = Make<HamletFeature>();
            Set(feature, "_buildings", new[] { Kind("Cottage", 2, 3) });
            var place = Make<RoomFunction>();
            for (int seed = 1; seed <= 5; seed++)
            {
                WorldSite site = Site(out RoomStructure room);
                Assert.IsTrue(feature.TryBuild(site, new HostedPlace(place, null), Stream(seed)), $"seed {seed}");
                Assert.AreEqual(place, room.Spaces[0].Function, $"seed {seed}: the place first");
                Assert.GreaterOrEqual(Spaces(room, place), 1, $"seed {seed}: and houses round it");
                Assert.IsFalse(room.Has(site.Centre, RoomTileTags.Structure), $"seed {seed}: the green stays open");
                foreach (RectInt built in site.Built) Assert.IsFalse(built.Contains(site.Centre), $"seed {seed}: nothing on the green");
            }
        }

        [Test]
        public void RuinsAreBrokenLowAndHighWallsThatDivideNothing()
        {
            var feature = Make<RuinsFeature>();
            Assert.IsFalse(feature.CanHost);
            int walls = 0;
            for (int seed = 1; seed <= 5; seed++)
            {
                WorldSite site = Site(out RoomStructure room);
                feature.TryBuild(site, null, Stream(seed));
                room.AssignZones();
                Assert.AreEqual(1, room.ZoneCount, $"seed {seed}: ruins divide nothing");
                foreach (PartitionEdge edge in room.Partitions)
                {
                    walls++;
                    Assert.Greater(edge.Height, 0f, $"seed {seed}: never full height");
                    Assert.IsFalse(edge.DividesZones);
                }
                Assert.IsTrue(room.StaysConnected(System.Array.Empty<Vector2Int>()), $"seed {seed}: the room stays whole");
            }
            Assert.Greater(walls, 10, "much of the outlines still stands");
        }

        [Test]
        public void ACampIsAFireWithTentsFacingIt()
        {
            var feature = Make<ClusterFeature>();
            var fire = new GameObject("Fire");
            var tent = new GameObject("Tent");
            _made.Add(fire);
            _made.Add(tent);
            Set(feature, "_centre", fire);
            Set(feature, "_pieces", new[] { new ClusterPiece { Prefab = tent, Height = 1.8f } });

            WorldSite site = Site(out RoomStructure room);
            Assert.IsTrue(feature.TryBuild(site, null, Stream(2)));
            Assert.AreEqual(site.Centre + Vector2.one * 0.5f, room.Fixtures[0].Position, "the fire in the middle");
            Assert.That(room.Fixtures.Count, Is.InRange(3, 4), "two or three tents");
            for (int i = 1; i < room.Fixtures.Count; i++)
            {
                StructureFixture fixture = room.Fixtures[i];
                Vector2 toFire = room.Fixtures[0].Position - fixture.Position;
                Assert.Greater(Vector2.Dot(toFire, fixture.Facing), 0f, "a tent's open end toward the fire");
                Assert.IsTrue(room.Has(Vector2Int.FloorToInt(fixture.Position), RoomTileTags.Prop), "a tent takes its tile");
            }
            Assert.AreEqual(0.5f, room.PropHeightAt(site.Centre), 1e-4f, "the fire is seen over");
        }

        [Test]
        public void WalkThroughPiecesLieOnOpenFloorWithoutTakingIt()
        {
            var feature = Make<ClusterFeature>();
            var grass = new GameObject("Grass");
            _made.Add(grass);
            Set(feature, "_pieces", new[] { new ClusterPiece { Prefab = grass, WalkThrough = true } });
            Set(feature, "_layout", ClusterLayout.Rows);
            Set(feature, "_spacing", 1);
            Set(feature, "_count", new IntRange(8, 8));

            WorldSite site = Site(out RoomStructure room);
            Assert.IsTrue(feature.TryBuild(site, null, Stream(3)));
            Assert.AreEqual(8, room.Fixtures.Count, "as many as the count rolls");
            var tiles = new HashSet<Vector2Int>();
            foreach (StructureFixture fixture in room.Fixtures)
            {
                var tile = Vector2Int.FloorToInt(fixture.Position);
                Assert.IsTrue(tiles.Add(tile), "one a tile");
                Assert.IsFalse(room.Has(tile, RoomTileTags.Prop), $"{tile} is walked through, not taken");
                Assert.IsTrue(room.Has(tile, RoomTileTags.Access), $"{tile} is kept clear of furniture");
                Assert.AreEqual(0f, room.PropHeightAt(tile), 1e-4f, "never cover");
            }
            Assert.IsTrue(room.StaysConnected(System.Array.Empty<Vector2Int>()), "the room stays whole");
        }

        [Test]
        public void ClusterRowsStandASpacingApartFacingTheWayIn()
        {
            var feature = Make<ClusterFeature>();
            var headstone = new GameObject("Headstone");
            _made.Add(headstone);
            Set(feature, "_pieces", new[] { new ClusterPiece { Prefab = headstone, Height = 1f } });
            Set(feature, "_count", new IntRange(9, 9));
            Set(feature, "_layout", ClusterLayout.Rows);

            WorldSite site = Site(out RoomStructure room);
            Assert.IsTrue(feature.TryBuild(site, null, Stream(3)));
            Assert.AreEqual(9, room.Fixtures.Count, "a full grid of three by three");
            foreach (StructureFixture fixture in room.Fixtures)
            {
                Vector2Int tile = Vector2Int.FloorToInt(fixture.Position) - site.Centre;
                Assert.AreEqual(0, tile.x % 2, "every other tile across");
                Assert.AreEqual(0, tile.y % 2, "and along");
                Assert.AreEqual(Vector2Int.left, fixture.Facing, "toward the way in, in the west");
                Assert.AreEqual(1f, room.PropHeightAt(Vector2Int.FloorToInt(fixture.Position)), 1e-4f, "low cover");
            }
            Assert.IsTrue(room.StaysConnected(System.Array.Empty<Vector2Int>()), "lanes between the rows");
        }

        [Test]
        public void ClusterWallsStandAgainstTheSitesWallsFacingIntoIt()
        {
            var feature = Make<ClusterFeature>();
            var niche = new GameObject("Niche");
            _made.Add(niche);
            Set(feature, "_pieces", new[] { new ClusterPiece { Prefab = niche, Height = 2f } });
            Set(feature, "_count", new IntRange(20, 20));
            Set(feature, "_layout", ClusterLayout.Walls);

            // A 4 × 6 vault in the room's south-east corner behind a full-height wall with a doorway.
            RoomStructure room = RoomTestKit.Room(12, 6, new Vector2Int(0, 3));
            var walls = new List<PartitionEdge>();
            for (int y = 0; y < 6; y++)
                if (y != 3) walls.Add(new PartitionEdge(new Vector2Int(7, y), new Vector2Int(8, y), 0f, dividesZones: false));
            Assert.IsTrue(room.TryAddPartition(walls), "the vault's wall");
            room.AddOpening(new PartitionEdge(new Vector2Int(7, 3), new Vector2Int(8, 3), 2.4f, dividesZones: false), separatesZones: true);
            var vault = new RectInt(8, 0, 4, 6);
            WorldSite site = WorldSite.Area(room, SiteSlot.Vault, vault, new Vector2Int(7, 3), new List<RectInt>());

            Assert.IsTrue(feature.TryBuild(site, null, Stream(5)), "niches stand");
            Assert.Greater(room.Fixtures.Count, 4);
            foreach (StructureFixture fixture in room.Fixtures)
            {
                var tile = Vector2Int.FloorToInt(fixture.Position);
                Vector2Int wall = -fixture.Facing;
                Assert.IsTrue(vault.Contains(tile), $"inside the vault at {tile}");
                Assert.IsTrue(site.HasTallWall(tile, wall), $"against a wall at {tile}");
                Assert.IsFalse(tile == new Vector2Int(8, 3) && wall == Vector2Int.left, "never on the doorway");
                Assert.Greater(Vector2.Dot(fixture.Position - (tile + Vector2.one * 0.5f), wall), 0f, "set back toward it");
                Assert.AreEqual(2f, room.PropHeightAt(tile), 1e-4f);
            }
            Assert.IsTrue(room.StaysConnected(System.Array.Empty<Vector2Int>()), "the vault stays walkable");
        }

        // A passage `across` tiles wide and 14 long, its doorways at the two ends, as a Lane down its middle.
        private static WorldSite Passage(int across, out RoomStructure room)
        {
            int middle = across / 2;
            room = RoomTestKit.Room(14, across, new Vector2Int(0, middle), new Vector2Int(13, middle));
            var path = new List<Vector2Int>();
            for (int x = 0; x < 14; x++) path.Add(new Vector2Int(x, middle));
            return WorldSite.Area(room, SiteSlot.Lane, new RectInt(0, middle, 14, 1), path[0], new List<RectInt>(), path);
        }

        private CollapseFeature Collapse()
        {
            var feature = Make<CollapseFeature>();
            var rubble = new GameObject("Rubble");
            _made.Add(rubble);
            Set(feature, "_piece", rubble);
            return feature;
        }

        [Test]
        public void ACollapseBanksRubbleAcrossThePassageLeavingAGapAtASide()
        {
            CollapseFeature collapse = Collapse();
            for (int seed = 1; seed <= 8; seed++)
            {
                WorldSite site = Passage(3, out RoomStructure room);
                Assert.IsTrue(collapse.TryBuild(site, null, Stream(seed)), $"seed {seed}");
                Assert.AreEqual(2, room.Fixtures.Count, $"seed {seed}: two of the three tiles across");

                int x = Vector2Int.FloorToInt(room.Fixtures[0].Position).x;
                Assert.That(x, Is.InRange(3, 10), $"seed {seed}: away from both ends");
                var banked = new HashSet<int>();
                foreach (StructureFixture fixture in room.Fixtures)
                {
                    var tile = Vector2Int.FloorToInt(fixture.Position);
                    Assert.AreEqual(x, tile.x, $"seed {seed}: one bank straight across");
                    Assert.AreEqual(Vector2Int.right, fixture.Facing, $"seed {seed}: turned along the way");
                    float height = room.PropHeightAt(tile);
                    Assert.IsTrue(CoverHeights.IsLow(height), $"seed {seed}: low cover, {height} m");
                    Assert.Less(height, 1.5f, $"seed {seed}: under the player's mantle reach");
                    banked.Add(tile.y);
                }
                int gap = banked.Contains(0) ? 2 : 0;
                Assert.IsTrue(banked.Contains(1), $"seed {seed}: the way itself banked");
                Assert.IsFalse(banked.Contains(gap), $"seed {seed}: the gap at a side");
                Assert.IsTrue(room.Has(new Vector2Int(x, gap), RoomTileTags.Access), $"seed {seed}: the gap kept free");
                Assert.IsTrue(room.StaysConnected(System.Array.Empty<Vector2Int>()), $"seed {seed}: walked round through the gap");
            }
        }

        [Test]
        public void ACollapseLeavesWaysTooNarrowOrTooWideOpen()
        {
            CollapseFeature collapse = Collapse();
            foreach (int across in new[] { 2, 7 })
            {
                WorldSite site = Passage(across, out RoomStructure room);
                Assert.IsFalse(collapse.TryBuild(site, null, Stream(1)), $"{across} tiles across");
                Assert.AreEqual(0, room.Fixtures.Count);
            }
        }

        [Test]
        public void AClusterWithoutACentreStandsOnlyIfAPieceDoes()
        {
            var feature = Make<ClusterFeature>();
            Assert.IsFalse(feature.TryBuild(Site(out RoomStructure room), null, Stream(1)), "no centre, no pieces");
            Assert.AreEqual(0, room.Fixtures.Count);
        }

        [Test]
        public void SizesRollWithinTheirRangeAndShrinkATileAtATime()
        {
            var min = new Vector2Int(3, 4);
            var max = new Vector2Int(5, 6);
            for (int seed = 1; seed <= 20; seed++)
            {
                Vector2Int size = SiteSize.Roll(min, max, Stream(seed));
                Assert.That(size.x, Is.InRange(3, 5), $"seed {seed}: across");
                Assert.That(size.y, Is.InRange(4, 6), $"seed {seed}: deep");
            }

            CollectionAssert.AreEqual(new[] { new Vector2Int(5, 6), new Vector2Int(4, 5), new Vector2Int(3, 4) },
                                      new List<Vector2Int>(SiteSize.DownFrom(new Vector2Int(5, 6), min)));
            CollectionAssert.IsEmpty(new List<Vector2Int>(SiteSize.DownFrom(new Vector2Int(2, 6), min)), "already under the least");
        }

        [Test]
        public void ABuildingIsAtLeastTheSmallestRoomAndMayBeTurned()
        {
            (Vector2Int min, Vector2Int max) = SiteSize.ForBuilding(new Vector2Int(1, 3), new Vector2Int(1, 2));
            Assert.AreEqual(new Vector2Int(BuildingPlan.MinRoomTiles, 3), min);
            Assert.AreEqual(new Vector2Int(BuildingPlan.MinRoomTiles, 3), max, "the largest never under the least");

            bool turned = false;
            for (int seed = 1; seed <= 20; seed++)
            {
                Vector2Int size = SiteSize.RollBuilding(new Vector2Int(2, 5), new Vector2Int(2, 5), Stream(seed));
                Assert.IsTrue(size == new Vector2Int(2, 5) || size == new Vector2Int(5, 2), $"seed {seed}");
                turned |= size.x == 5;
            }
            Assert.IsTrue(turned, "turned some of the time");
        }
    }
}
