using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using CGD.Core;
using CGD.Level;

namespace CGD.Tests
{
    // A feature fallen (RuinedFeature): built as its intact version would be, from the same draws,
    // on a copy of the room (WorldSite.TryOnCopy and its piece log, SitePieces), then stood again
    // as broken walls that divide nothing, stumps and some of its props, with no roof or place.
    public class RuinedFeatureTests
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

        private RuinedFeature Ruined(WorldFeature feature)
        {
            var ruined = Make<RuinedFeature>();
            Set(ruined, "_feature", feature);
            return ruined;
        }

        private BuildingFeature Cottage()
        {
            var cottage = Make<BuildingFeature>();
            Set(cottage, "_buildings", new[] { new PavilionKind { Function = Make<RoomFunction>(), Name = "Cottage",
                                                                  MinSize = new Vector2Int(4, 4), MaxSize = new Vector2Int(5, 5) } });
            return cottage;
        }

        [Test]
        public void AFallenBuildingStandsOnlyWhereItsWallsStoodAndDividesNothing()
        {
            BuildingFeature cottage = Cottage();
            RuinedFeature ruined = Ruined(cottage);
            Assert.IsFalse(ruined.CanHost);
            int intactWalls = 0, ruinedWalls = 0;
            for (int seed = 1; seed <= 8; seed++)
            {
                RandomStream intactStream = Stream(seed), ruinedStream = Stream(seed);
                WorldSite intactSite = Site(out RoomStructure intact);
                WorldSite ruinedSite = Site(out RoomStructure ruin);
                Assert.IsTrue(cottage.TryBuild(intactSite, null, intactStream), $"seed {seed}: the cottage stands");
                Assert.IsTrue(ruined.TryBuild(ruinedSite, null, ruinedStream), $"seed {seed}: something of it still stands");
                Assert.AreEqual(intactStream.Value, ruinedStream.Value, $"seed {seed}: the same draws as the intact cottage");
                CollectionAssert.AreEqual(intactSite.Built, ruinedSite.Built, $"seed {seed}: on the same spot");

                Assert.AreEqual(0, ruin.Spaces.Count, $"seed {seed}: no roof, no place of its own");
                CollectionAssert.IsEmpty(ruin.Openings, $"seed {seed}: the doorway is a gap");
                foreach (PartitionEdge edge in ruin.Partitions)
                {
                    Assert.IsTrue(intact.IsPartitioned(edge.Tile, edge.Other), $"seed {seed}: only where a wall stood");
                    Assert.Greater(edge.Height, 0f, $"seed {seed}: never full height");
                    Assert.IsFalse(edge.DividesZones, $"seed {seed}");
                }
                ruin.AssignZones();
                Assert.AreEqual(1, ruin.ZoneCount, $"seed {seed}: the ruin divides nothing");
                Assert.IsTrue(ruin.StaysConnected(System.Array.Empty<Vector2Int>()), $"seed {seed}: the room stays whole");
                intactWalls += intact.Partitions.Count;
                ruinedWalls += ruin.Partitions.Count;
            }
            Assert.That(ruinedWalls, Is.InRange(intactWalls / 4, intactWalls * 3 / 4), "about half of the walls still stand");
        }

        [Test]
        public void AFallenKeepKeepsBrokenInnerWalls()
        {
            var keep = Make<PlanBuildingFeature>();
            Set(keep, "_plan", AssetDatabase.LoadAssetAtPath<BuildingPlan>("Assets/Project/Data/Level/Buildings/BioCastleBuildingPlan.asset"));
            RuinedFeature ruined = Ruined(keep);
            bool inner = false;
            for (int seed = 1; seed <= 5; seed++)
            {
                WorldSite site = Site(out RoomStructure room);
                Assert.IsTrue(ruined.TryBuild(site, null, Stream(seed)), $"seed {seed}");
                RectInt outline = site.Built[0];
                foreach (PartitionEdge edge in room.Partitions)
                    inner |= outline.Contains(edge.Tile) && outline.Contains(edge.Other);
                room.AssignZones();
                Assert.AreEqual(1, room.ZoneCount, $"seed {seed}: its rooms are one ruin");
            }
            Assert.IsTrue(inner, "the walls between its rooms fell too, not only its outline");
        }

        [Test]
        public void AFallenCampKeepsSomeOfItsProps()
        {
            var camp = Make<ClusterFeature>();
            var fire = new GameObject("Fire");
            var tent = new GameObject("Tent");
            _made.Add(fire);
            _made.Add(tent);
            Set(camp, "_centre", fire);
            Set(camp, "_pieces", new[] { new ClusterPiece { Prefab = tent, Height = 1.8f } });
            RuinedFeature ruined = Ruined(camp);

            int intactProps = 0, kept = 0;
            for (int seed = 1; seed <= 10; seed++)
            {
                camp.TryBuild(Site(out RoomStructure intact), null, Stream(seed));
                ruined.TryBuild(Site(out RoomStructure ruin), null, Stream(seed));
                var stood = new List<Vector2>();
                foreach (StructureFixture fixture in intact.Fixtures) stood.Add(fixture.Position);
                foreach (StructureFixture fixture in ruin.Fixtures)
                {
                    CollectionAssert.Contains(stood, fixture.Position, $"seed {seed}: where it stood");
                    Vector2Int tile = Vector2Int.FloorToInt(fixture.Position);
                    Assert.AreEqual(intact.PropHeightAt(tile), ruin.PropHeightAt(tile), 1e-4f, $"seed {seed}: as tall");
                }
                intactProps += intact.Fixtures.Count;
                kept += ruin.Fixtures.Count;
            }
            Assert.That(kept, Is.InRange(1, intactProps - 1), "some, not all");
        }

        [Test]
        public void NothingFallsWhereNothingWouldStand()
        {
            Assert.IsFalse(Make<RuinedFeature>().TryBuild(Site(out RoomStructure empty), null, Stream(1)), "no feature");
            RuinedFeature itself = Make<RuinedFeature>();
            Set(itself, "_feature", itself);
            Assert.IsFalse(itself.TryBuild(Site(out _), null, Stream(1)), "not its own ruin");
            Assert.IsFalse(Ruined(Make<ClusterFeature>()).TryBuild(Site(out RoomStructure room), null, Stream(1)), "a feature that builds nothing");
            Assert.AreEqual(0, room.Partitions.Count + room.Fixtures.Count + room.Pillars.Count + empty.Pillars.Count);
        }

        [Test]
        public void ARuinedTowerStandsCutDownLowerWithItsStairsToMatch()
        {
            var tower = Make<RaisedFeature>();
            Set(tower, "_rise", new IntRange(3, 3));
            RuinedFeature ruined = Ruined(tower);
            var decay = new RuinDecay();
            Set(decay, "_standing", 1f);
            Set(ruined, "_decay", decay);
            for (int seed = 1; seed <= 5; seed++)
            {
                var doors = new[] { new Vector2Int(0, 22) };
                RoomStructure room = new RoomStructurePlanner().Prepare(RoomFootprint.Rectangle(new RectInt(0, 0, 40, 40)), 8f, doors);
                room.AllowLevels(0, 6);
                room.SetArrival(doors[0]);
                WorldSite site = WorldSite.Round(room, SiteSlot.Plot, new Vector2Int(28, 22), 5, doors[0], new List<RectInt>());
                Assert.IsTrue(ruined.TryBuild(site, null, Stream(seed)), $"seed {seed}");
                Assert.AreEqual(1, room.Elevations.Count, $"seed {seed}: the top still stands");
                ElevatedArea top = room.Elevations[0];
                Assert.IsTrue(top.Level >= 1 && top.Level < 3, $"seed {seed}: cut down lower than its three levels");
                Assert.AreEqual(top.Level, top.Stairs[0].Rise, $"seed {seed}: its flight cut to match");
                Assert.AreEqual(0, room.LedgeLadders.Count, $"seed {seed}: the ladder fell with it");
                Assert.IsTrue(room.StaysConnected(System.Array.Empty<Vector2Int>()), $"seed {seed}");
            }

            Set(decay, "_standing", 0f);
            Set(decay, "_stumpChance", 0f);
            WorldSite bare = Site(out RoomStructure flat);
            flat.AllowLevels(0, 3);
            Assert.IsFalse(ruined.TryBuild(bare, null, Stream(1)), "nothing left standing, not even a stump");
            Assert.AreEqual(0, flat.Elevations.Count);
        }
    }
}
