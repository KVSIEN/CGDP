using System.Collections.Generic;
using System.Reflection;
using CGD.Algorithms;
using CGD.Core;
using CGD.Level;
using CGD.Loot;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace CGD.Tests
{
    // BIO's highland flow (HighlandStructureRule › Flow) and what it builds: a fenced field
    // (FieldFeature), a cache tucked behind each beat (WorldSite.TryStandCache), a keep raised on
    // a terrace with a deck before its door (PlanBuildingFeature › Terrace), and the shipped
    // highland walking from its field to its stronghold.
    public class HighlandFlowTests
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

        private GameObject Piece(string name)
        {
            var piece = new GameObject(name);
            _made.Add(piece);
            return piece;
        }

        private static void Set(object target, string name, object value)
        {
            FieldInfo field = null;
            for (System.Type type = target.GetType(); field == null && type != null; type = type.BaseType)
                field = type.GetField(name, BindingFlags.NonPublic | BindingFlags.Instance);
            field.SetValue(target, value);
        }

        private static RandomStream Stream(int seed) => new(new Seed((ulong)seed));

        // A flat 24 × 24 room 14 m tall, entered from the west; the site a square `half` tiles each
        // way from (17, 17), as a field's square plateau is, clear of the room's centre spot, which
        // every site keeps off.
        private static WorldSite Site(out RoomStructure room, int half = 4)
        {
            var doors = new[] { new Vector2Int(0, 4) };
            room = new RoomStructurePlanner().Prepare(RoomFootprint.Rectangle(new RectInt(0, 0, 24, 24)), 14f, doors);
            room.AllowLevels(0, 10);
            room.SetArrival(doors[0]);
            var square = new RectInt(17 - half, 17 - half, half * 2 + 1, half * 2 + 1);
            return WorldSite.Area(room, SiteSlot.Field, square, doors[0], new List<RectInt>());
        }

        private FieldFeature Field(GameObject fence, GameObject crop)
        {
            var field = Make<FieldFeature>();
            Set(field, "_fence", fence);
            Set(field, "_crops", new[] { new ClusterPiece { Prefab = crop, Height = 1f, Weight = 1f, WalkThrough = true } });
            return field;
        }

        [Test]
        public void AFieldIsSownInsideAFenceWithAGateEachWayAndAClearingBeforeTheFarOne()
        {
            GameObject fence = Piece("Fence"), crop = Piece("Crop");
            for (int seed = 1; seed <= 6; seed++)
            {
                WorldSite site = Site(out RoomStructure room);
                Assert.IsTrue(Field(fence, crop).TryBuild(site, null, Stream(seed)), $"seed {seed}");

                var fenced = new HashSet<Vector2Int>();
                foreach (PartitionEdge edge in room.Partitions)
                {
                    Assert.AreSame(fence, edge.Look, $"seed {seed}: every stretch drawn as the fence");
                    Assert.IsFalse(edge.DividesZones, $"seed {seed}: a fence divides nothing");
                    fenced.Add(edge.Tile);
                    fenced.Add(edge.Other);
                }
                Assert.Greater(fenced.Count, 12, $"seed {seed}: fenced round");

                int sown = 0;
                foreach (StructureFixture fixture in room.Fixtures)
                {
                    Assert.AreSame(crop, fixture.Prefab, $"seed {seed}: one crop");
                    var tile = Vector2Int.FloorToInt(fixture.Position);
                    Assert.IsFalse(room.Has(tile, RoomTileTags.Walkway), $"seed {seed}: the walkway inside the fence is open at {tile}");
                    sown++;
                }
                Assert.Greater(sown, 6, $"seed {seed}: the field is sown");
                Assert.IsTrue(room.StaysConnected(System.Array.Empty<Vector2Int>()), $"seed {seed}: the gates keep the room whole");
            }
        }

        [Test]
        public void ACacheStandsTuckedAgainstWhatTheSiteBuiltOnItsFarSide()
        {
            GameObject fence = Piece("Fence"), crop = Piece("Crop"), cache = Piece("Cache");
            for (int seed = 1; seed <= 6; seed++)
            {
                WorldSite site = Site(out RoomStructure room);
                Assert.IsTrue(Field(fence, crop).TryBuild(site, null, Stream(seed)), $"seed {seed}");
                Assert.IsTrue(site.TryStandCache(cache, 1.2f), $"seed {seed}: a cache stands");

                StructureFixture stood = room.Fixtures[room.Fixtures.Count - 1];
                Assert.AreSame(cache, stood.Prefab);
                var tile = Vector2Int.FloorToInt(stood.Position);
                Assert.Greater((tile - site.WayIn).sqrMagnitude, (site.Centre - site.WayIn).sqrMagnitude,
                               $"seed {seed}: past the middle of the field, seen from the way in");
                Assert.IsFalse(room.Has(tile, RoomTileTags.Walkway), $"seed {seed}: off the way through");

                bool tucked = false;
                foreach (Vector2Int side in GridNeighbours.Four)
                    tucked |= room.IsPartitioned(tile, tile + side) || room.HasFixtureIn(tile + side);
                Assert.IsTrue(tucked, $"seed {seed}: against the fence or the crop");
                Assert.IsTrue(room.StaysConnected(System.Array.Empty<Vector2Int>()), $"seed {seed}: the room stays whole");
            }
        }

        [Test]
        public void AKeepOnATerraceIsEnteredUpAFlightOntoTheDeckBeforeItsDoor()
        {
            var plan = AssetDatabase.LoadAssetAtPath<BuildingPlan>("Assets/Project/Data/Level/Buildings/BioCastleBuildingPlan.asset");
            Assert.IsNotNull(plan);
            var keep = Make<PlanBuildingFeature>();
            Set(keep, "_plan", plan);
            Set(keep, "_minSize", new Vector2Int(5, 5));
            Set(keep, "_maxSize", new Vector2Int(5, 5));
            Set(keep, "_terraceRise", new IntRange(2, 2));
            Set(keep, "_deckDepth", 2);

            WorldSite site = Site(out RoomStructure room, half: 6);
            Assert.IsTrue(keep.TryBuild(site, null, Stream(1)));
            Assert.IsTrue(room.HasElevation, "the terrace is raised");
            Assert.IsNotEmpty(room.Spaces, "the keep stands on it");
            foreach (StructureSpace space in room.Spaces)
                Assert.AreEqual(2, room.LevelOf(space.Tile), $"{space.Name} is up on the terrace");

            int stairs = 0;
            foreach (Vector2Int tile in room.Footprint.Tiles)
                if (room.Has(tile, RoomTileTags.Stairs)) stairs++;
            Assert.Greater(stairs, 0, "a flight climbs onto the deck");
            Assert.IsTrue(room.StaysConnected(System.Array.Empty<Vector2Int>()), "the keep is reached up its flight");
        }

        // The shipped highland (36 × 24, levels 0 to 10, entered from the west) with its place.
        private RoomStructure Shipped(int seed, RoomFunction place)
        {
            var rule = AssetDatabase.LoadAssetAtPath<HighlandStructureRule>("Assets/Project/Data/Level/Structure/BioHighlandsStructureRule.asset");
            Assert.IsNotNull(rule);
            var doors = new[] { new Vector2Int(0, 12), new Vector2Int(35, 8) };
            RoomStructure room = new RoomStructurePlanner().Prepare(RoomFootprint.Rectangle(new RectInt(0, 0, 36, 24)), 14f, doors);
            room.AllowLevels(0, 10);
            room.SetArrival(doors[0]);
            room.AssignZones();
            rule.Apply(room, Stream(seed), new HostedPlace(place, null));
            room.AssignZones();
            return room;
        }

        [Test]
        public void TheShippedHighlandOpensOnAFenceAndHostsItsPlaceFartherIn()
        {
            var place = Make<RoomFunction>();
            int fieldsFirst = 0, fields = 0, cached = 0;
            for (int seed = 1; seed <= 10; seed++)
            {
                RoomStructure room = Shipped(seed, place);
                Vector2 wayIn = room.Arrival.Value;

                float nearestFence = float.MaxValue;
                foreach (PartitionEdge edge in room.Partitions)
                    if (edge.Look != null) nearestFence = Mathf.Min(nearestFence, (edge.Tile - wayIn).sqrMagnitude);
                if (nearestFence < float.MaxValue) fields++;

                foreach (StructureSpace space in room.Spaces)
                    if (space.Function == place && nearestFence < (space.Tile - wayIn).sqrMagnitude) fieldsFirst++;

                foreach (StructureFixture fixture in room.Fixtures)
                    if (fixture.Prefab != null && fixture.Prefab.GetComponentInChildren<LootContainer>(true) != null)
                    {
                        cached++;
                        break;
                    }
            }
            // Measured outside Unity: 9, 9 and 10 of these 10 rooms.
            Assert.GreaterOrEqual(fields, 8, "nearly every highland opens on a fenced field");
            Assert.GreaterOrEqual(fieldsFirst, 8, "the field comes before the stronghold that holds the place");
            Assert.AreEqual(10, cached, "every highland has a cache to find");
        }
    }
}
