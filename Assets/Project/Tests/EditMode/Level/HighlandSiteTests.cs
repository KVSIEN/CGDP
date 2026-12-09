using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using CGD.Core;
using CGD.Level;

namespace CGD.Tests
{
    // The kinds of site a highland's sites are built as (HighlandSiteKind): a building, a keep of
    // several rooms, a hamlet round a green, ruins and a camp, each on flat ground, and the place
    // hosted by the kinds that can.
    public class HighlandSiteTests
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
        private static HighlandSite Site(out RoomStructure room)
        {
            var doors = new[] { new Vector2Int(0, 4) };
            room = new RoomStructurePlanner().Prepare(RoomFootprint.Rectangle(new RectInt(0, 0, 24, 24)), 6f, doors);
            room.SetArrival(doors[0]);
            return new HighlandSite(room, new Vector2Int(17, 17), 4, doors[0], new List<RectInt>());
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
        public void ABuildingSiteHostsThePlaceOrStandsOneOfItsBuildings()
        {
            var kind = Make<BuildingSiteKind>();
            Set(kind, "_buildings", new[] { Kind("Cottage", 3, 4) });
            var place = Make<RoomFunction>();

            HighlandSite site = Site(out RoomStructure hosted);
            Assert.IsTrue(kind.TryBuild(site, new HostedPlace(place, null), Stream(1)));
            Assert.AreEqual(place, hosted.Spaces[0].Function);

            site = Site(out RoomStructure plain);
            Assert.IsTrue(kind.TryBuild(site, null, Stream(1)));
            Assert.AreEqual("Cottage", plain.Spaces[0].Name);
        }

        [Test]
        public void AKeepIsABuildingOfSeveralRoomsWithThePlaceAtTheBack()
        {
            var plan = AssetDatabase.LoadAssetAtPath<BuildingPlan>("Assets/Project/Data/Level/Buildings/BioCastleBuildingPlan.asset");
            var kind = Make<KeepSiteKind>();
            Set(kind, "_plan", plan);
            Assert.IsTrue(kind.CanHost);
            var place = Make<RoomFunction>();
            for (int seed = 1; seed <= 5; seed++)
            {
                HighlandSite site = Site(out RoomStructure room);
                Assert.IsTrue(kind.TryBuild(site, new HostedPlace(place, null), Stream(seed)), $"seed {seed}: the keep stands");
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
            var kind = Make<HamletSiteKind>();
            Set(kind, "_buildings", new[] { Kind("Cottage", 2, 3) });
            var place = Make<RoomFunction>();
            for (int seed = 1; seed <= 5; seed++)
            {
                HighlandSite site = Site(out RoomStructure room);
                Assert.IsTrue(kind.TryBuild(site, new HostedPlace(place, null), Stream(seed)), $"seed {seed}");
                Assert.AreEqual(place, room.Spaces[0].Function, $"seed {seed}: the place first");
                Assert.GreaterOrEqual(Spaces(room, place), 1, $"seed {seed}: and houses round it");
                Assert.IsFalse(room.Has(site.Centre, RoomTileTags.Structure), $"seed {seed}: the green stays open");
                foreach (RectInt built in site.Built) Assert.IsFalse(built.Contains(site.Centre), $"seed {seed}: nothing on the green");
            }
        }

        [Test]
        public void RuinsAreBrokenLowAndHighWallsThatDivideNothing()
        {
            var kind = Make<RuinsSiteKind>();
            Assert.IsFalse(kind.CanHost);
            int walls = 0;
            for (int seed = 1; seed <= 5; seed++)
            {
                HighlandSite site = Site(out RoomStructure room);
                kind.TryBuild(site, null, Stream(seed));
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
            var kind = Make<CampSiteKind>();
            var fire = new GameObject("Fire");
            var tent = new GameObject("Tent");
            _made.Add(fire);
            _made.Add(tent);
            Set(kind, "_fire", fire);
            Set(kind, "_tent", tent);

            HighlandSite site = Site(out RoomStructure room);
            Assert.IsTrue(kind.TryBuild(site, null, Stream(2)));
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
    }
}
