using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using CGD.Core;
using CGD.Level;
using static CGD.Tests.RoomTestKit;

namespace CGD.Tests
{
    // BIO's depths: caves carved out of rock (CaveStructureRule), rounded at its corners and with
    // a walled chamber for the room's place, dungeons, castle halls and crypts that host the room's
    // place (BuildingStructureRule as an IPlaceHost), and one of them picked per room (ChoiceStructureRule).
    public class DepthsTests
    {
        private const string Structure = "Assets/Project/Data/Level/Structure/";
        private readonly List<Object> _made = new();

        [TearDown]
        public void DestroyMade()
        {
            foreach (Object made in _made) Object.DestroyImmediate(made);
            _made.Clear();
        }

        private static void Set(object target, string name, object value)
        {
            FieldInfo field = null;
            for (System.Type type = target.GetType(); field == null && type != null; type = type.BaseType)
                field = type.GetField(name, BindingFlags.NonPublic | BindingFlags.Instance);
            field.SetValue(target, value);
        }

        private T Make<T>() where T : ScriptableObject
        {
            var made = ScriptableObject.CreateInstance<T>();
            _made.Add(made);
            return made;
        }

        private static RandomStream Stream(int seed) => new(new Seed((ulong)seed));

        private static readonly Vector2Int[] Doors = { new(0, 12), new(23, 6) };

        private static bool HasRockOn(RoomStructure room, Vector2Int tile)
        {
            foreach (StructurePillar pillar in room.Pillars)
                if (Vector2Int.FloorToInt(pillar.Position) == tile) return true;
            return room.TryGetDiagonal(tile, out _);
        }

        private static bool IsRockOrWall(RoomStructure room, Vector2Int tile) =>
            !room.Contains(tile) || room.Has(tile, RoomTileTags.Structure);

        [Test]
        public void ACaveIsRockWithEveryOpenTileStillReachable()
        {
            var cave = Make<CaveStructureRule>();
            for (int seed = 1; seed <= 10; seed++)
            {
                RoomStructure room = Room(24, 24, Doors);
                cave.Apply(room, Stream(seed));

                Assert.Greater(room.Pillars.Count, 24 * 24 / 8, $"seed {seed}: a good share of the room is rock");
                Assert.Less(room.Pillars.Count, 24 * 24 * 3 / 4, $"seed {seed}: and much of it open");
                Assert.IsTrue(room.StaysConnected(System.Array.Empty<Vector2Int>()), $"seed {seed}: every open tile reachable");
                foreach (Vector2Int tile in room.Footprint.Tiles)
                    if (room.Has(tile, RoomTileTags.NearDoor | RoomTileTags.Walkway | RoomTileTags.Centre))
                        Assert.IsFalse(HasRockOn(room, tile), $"seed {seed}: the way in at {tile} stays open");
            }
        }

        [Test]
        public void TheSameSeedCarvesTheSameCave()
        {
            var cave = Make<CaveStructureRule>();
            RoomStructure a = Room(24, 24, Doors), b = Room(24, 24, Doors);
            cave.Apply(a, Stream(5));
            cave.Apply(b, Stream(5));
            Assert.AreEqual(a.Pillars.Count, b.Pillars.Count);
            for (int i = 0; i < a.Pillars.Count; i++) Assert.AreEqual(a.Pillars[i].Position, b.Pillars[i].Position);
        }

        [Test]
        public void RockTurnsItsCornersAt45Degrees()
        {
            var cave = Make<CaveStructureRule>();
            int corners = 0;
            for (int seed = 1; seed <= 10; seed++)
            {
                RoomStructure room = Room(24, 24, Doors);
                cave.Apply(room, Stream(seed));
                corners += room.Diagonals.Count;
                Assert.IsTrue(room.StaysConnected(System.Array.Empty<Vector2Int>()), $"seed {seed}: every open tile reachable");
                foreach (DiagonalWall wall in room.Diagonals)
                {
                    // The wall faces the open corner: both sides of one of its halves are floor.
                    bool facesFloor = false;
                    foreach (Vector2Int normal in new[] { new Vector2Int(1, 1), new Vector2Int(-1, -1), new Vector2Int(1, -1), new Vector2Int(-1, 1) })
                    {
                        if (wall.NormalToward(wall.Tile + new Vector2Int(normal.x, 0)) != normal) continue;
                        (Vector2Int a, Vector2Int b) = DiagonalWall.SidesOf(normal);
                        facesFloor |= !IsRockOrWall(room, wall.Tile + a) && !IsRockOrWall(room, wall.Tile + b);
                    }
                    Assert.IsTrue(facesFloor, $"seed {seed}: the corner at {wall.Tile} faces open floor");
                }
            }
            Assert.Greater(corners, 10, "rock turns corners in every cave");
        }

        [Test]
        public void RockStaysPutWhenWallsStandBesideIt()
        {
            var cave = Make<CaveStructureRule>();
            for (int seed = 1; seed <= 5; seed++)
            {
                RoomStructure room = Room(24, 24, Doors);
                cave.Apply(room, Stream(seed), new HostedPlace(Make<RoomFunction>(), null));
                var before = new List<Vector2>();
                foreach (StructurePillar pillar in room.Pillars) before.Add(pillar.Position);

                Assert.AreEqual(0, room.MovePillarsOffWalls(), $"seed {seed}: no rock taken away");
                for (int i = 0; i < before.Count; i++)
                    Assert.AreEqual(before[i], room.Pillars[i].Position, $"seed {seed}: rock {i} where it was");
                foreach (StructurePillar pillar in room.Pillars) Assert.IsTrue(pillar.Block, "rock is a block, not a column");
            }
        }

        [Test]
        public void ACaveGivesThePlaceAWalledChamberWithOneDoorway()
        {
            var cave = Make<CaveStructureRule>();
            var place = Make<RoomFunction>();
            int chambers = 0;
            for (int seed = 1; seed <= 20; seed++)
            {
                RoomStructure room = Room(24, 24, Doors);
                room.SetArrival(Doors[0]);
                cave.Apply(room, Stream(seed), new HostedPlace(place, null));
                Assert.IsTrue(room.StaysConnected(System.Array.Empty<Vector2Int>()), $"seed {seed}: every open tile reachable");
                if (room.Spaces.Count == 0) continue;

                chambers++;
                room.AssignZones();
                StructureSpace space = room.Spaces[0];
                Assert.AreEqual(place, space.Function, $"seed {seed}: the chamber is the place's");
                int zone = room.ZoneOf(space.Tile);
                Assert.AreNotEqual(room.ZoneOf(Doors[0]), zone, $"seed {seed}: the chamber is a zone of its own");

                int tiles = 0;
                foreach (Vector2Int tile in room.Footprint.Tiles)
                {
                    if (room.ZoneOf(tile) != zone || room.Has(tile, RoomTileTags.Structure)) continue;
                    tiles++;
                    Assert.IsTrue(room.Has(tile, RoomTileTags.Enclosed), $"seed {seed}: {tile} set apart");
                }
                Assert.That(tiles, Is.InRange(6, 20), $"seed {seed}: the chamber's size");
                Assert.AreEqual(1, room.Openings.Count, $"seed {seed}: one doorway in its mouth");
            }
            Assert.GreaterOrEqual(chambers, 15, "most caves find a chamber for their place");
        }

        [Test]
        public void WithoutAPlaceACaveWallsNothingOff()
        {
            var cave = Make<CaveStructureRule>();
            RoomStructure room = Room(24, 24, Doors);
            cave.Apply(room, Stream(3));
            Assert.AreEqual(0, room.Partitions.Count);
            Assert.AreEqual(0, room.Spaces.Count);
        }

        private PavilionStructureRule Shopfronts(RoomFunction shop)
        {
            var rule = Make<PavilionStructureRule>();
            Set(rule, "_kinds", new[] { new PavilionKind { Function = shop, Name = "Shop", MinSize = new Vector2Int(2, 2), MaxSize = new Vector2Int(3, 3) } });
            Set(rule, "_count", new IntRange(1, 1));
            Set(rule, "_tilesEach", 40);
            return rule;
        }

        [Test]
        public void AChoiceBuildsOneRuleAndHandsItThePlace()
        {
            var place = Make<RoomFunction>();
            var choice = Make<ChoiceStructureRule>();
            Set(choice, "_choices", new[]
            {
                new StructureRuleChoice { Rule = Shopfronts(Make<RoomFunction>()), Weight = 1f },
                new StructureRuleChoice { Rule = Make<CaveStructureRule>(), Weight = 0f },
            });
            for (int seed = 1; seed <= 10; seed++)
            {
                RoomStructure room = Room(24, 24, Doors);
                choice.Apply(room, Stream(seed), new HostedPlace(place, null));
                Assert.AreEqual(0, room.Pillars.Count, $"seed {seed}: a rule weighted 0 is never built");
                Assert.IsTrue(room.Spaces.Count > 0 && room.Spaces[0].Function == place, $"seed {seed}: the picked rule hosts the place");
            }
        }

        [Test]
        public void ACastleGivesThePlaceItsGreatHall()
        {
            var rule = AssetDatabase.LoadAssetAtPath<BuildingStructureRule>(Structure + "BioCastleBuildingStructureRule.asset");
            Assert.IsNotNull(rule);
            var place = Make<RoomFunction>();
            for (int seed = 1; seed <= 10; seed++)
            {
                RoomStructure room = Room(24, 24, Doors);
                rule.Apply(room, Stream(seed), new HostedPlace(place, null));
                int hosted = 0;
                foreach (StructureSpace space in room.Spaces)
                {
                    if (space.Function == place) hosted++;
                    Assert.AreNotEqual("Great Hall", space.Name, $"seed {seed}: the great hall is the place's");
                }
                Assert.AreEqual(1, hosted, $"seed {seed}: one room is the place's");
                Assert.IsTrue(room.StaysConnected(System.Array.Empty<Vector2Int>()), $"seed {seed}");
            }
        }

        [Test]
        public void WithoutAPlaceABuildingIsAsItsPlanSays()
        {
            var rule = AssetDatabase.LoadAssetAtPath<BuildingStructureRule>(Structure + "BioDungeonBuildingStructureRule.asset");
            Assert.IsNotNull(rule);
            RoomStructure plain = Room(24, 24, Doors), hosted = Room(24, 24, Doors);
            rule.Apply(plain, Stream(3));
            rule.Apply(hosted, Stream(3), new HostedPlace(Make<RoomFunction>(), null));
            Assert.Greater(plain.Spaces.Count, 0);
            Assert.AreEqual(plain.Spaces.Count, hosted.Spaces.Count, "hosting swaps a room's place, nothing else");
            Assert.AreEqual(plain.Partitions.Count, hosted.Partitions.Count);
        }

        [Test]
        public void ACryptLaysSarcophagiInItsBurialVaultsAndGivesThePlaceItsSanctum()
        {
            var rule = AssetDatabase.LoadAssetAtPath<BuildingStructureRule>(Structure + "BioCryptBuildingStructureRule.asset");
            Assert.IsNotNull(rule);
            var place = Make<RoomFunction>();
            int vaulted = 0;
            for (int seed = 1; seed <= 10; seed++)
            {
                RoomStructure room = Room(24, 24, Doors);
                rule.Apply(room, Stream(seed), new HostedPlace(place, null));
                room.AssignZones();
                StructureSpace? hosted = null, hall = null;
                foreach (StructureSpace space in room.Spaces)
                {
                    Assert.AreNotEqual("Sanctum", space.Name, $"seed {seed}: the sanctum is the place's");
                    if (space.Function == place) hosted = space;
                    if (space.Name == "Hall") hall = space;
                }
                Assert.IsTrue(hosted.HasValue, $"seed {seed}: one room is the place's");
                Assert.IsTrue(hall.HasValue, $"seed {seed}");

                int placeZone = room.ZoneOf(hosted.Value.Tile), hallZone = room.ZoneOf(hall.Value.Tile);
                foreach (StructureFixture fixture in room.Fixtures)
                {
                    int zone = room.ZoneOf(Vector2Int.FloorToInt(fixture.Position));
                    Assert.AreNotEqual(placeZone, zone, $"seed {seed}: nothing laid in the place's room");
                    Assert.AreNotEqual(hallZone, zone, $"seed {seed}: nothing laid in the hall");
                }
                if (room.Fixtures.Count > 0) vaulted++;
                Assert.IsTrue(room.StaysConnected(System.Array.Empty<Vector2Int>()), $"seed {seed}");
            }
            Assert.AreEqual(10, vaulted, "every crypt has sarcophagi in its vaults");
        }

        [Test]
        public void ABuildingWithNoFeaturesLeavesItsBareRoomsBare()
        {
            var shipped = AssetDatabase.LoadAssetAtPath<BuildingStructureRule>(Structure + "BioCryptBuildingStructureRule.asset");
            var bare = Make<BuildingStructureRule>();
            Set(bare, "_plan", AssetDatabase.LoadAssetAtPath<BuildingPlan>("Assets/Project/Data/Level/Buildings/BioCryptBuildingPlan.asset"));
            for (int seed = 1; seed <= 5; seed++)
            {
                RoomStructure plain = Room(24, 24, Doors), filled = Room(24, 24, Doors);
                bare.Apply(plain, Stream(seed));
                shipped.Apply(filled, Stream(seed));
                Assert.AreEqual(0, plain.Fixtures.Count, $"seed {seed}");
                Assert.AreEqual(plain.Partitions.Count, filled.Partitions.Count, $"seed {seed}: the vaults' contents draw from a stream of their own");
                Assert.AreEqual(plain.Spaces.Count, filled.Spaces.Count, $"seed {seed}");
            }
        }

        [Test]
        public void BiosDepthsAreUnderground()
        {
            var form = AssetDatabase.LoadAssetAtPath<WorldForm>("Assets/Project/Data/Level/Worlds/BioDepthsWorldForm.asset");
            Assert.IsNotNull(form);
            Assert.IsTrue(form.HasOutdoors);
            Assert.IsInstanceOf<ChoiceStructureRule>(form.Outside);
            Assert.IsFalse(form.OutsideOpenToSky, "caves and halls have no sky");
            Assert.IsTrue(form.Roofed, "so they are roofed");
        }

        [Test]
        public void TheDepthsAreLitByTorchesGlowingCapsAndShaftsFromAbove()
        {
            var form = AssetDatabase.LoadAssetAtPath<WorldForm>("Assets/Project/Data/Level/Worlds/BioDepthsWorldForm.asset");
            Assert.IsNotNull(form.OutdoorGround, "caves and halls are floored with glowing growth");
            Assert.IsTrue(form.Atmosphere.LitByProps, "their props are the light");

            var lit = new HashSet<string>();
            foreach (RoomPropPlacement placement in form.Dressing.Props)
                foreach (GameObject prefab in placement.Prefabs)
                    if (prefab != null && prefab.GetComponent<PracticalLight>() != null) lit.Add(prefab.name);
            foreach (string name in new[] { "BurningBarrel", "Candles", "TorchStand", "GlowCaps", "LightShaft" })
                Assert.IsTrue(lit.Contains(name), $"{name} lights the depths");
        }

        [Test]
        public void EveryWorldNamesItsOutside()
        {
            foreach (string guid in AssetDatabase.FindAssets("t:WorldForm", new[] { "Assets/Project/Data/Level/Worlds" }))
            {
                var form = AssetDatabase.LoadAssetAtPath<WorldForm>(AssetDatabase.GUIDToAssetPath(guid));
                if (form.Outside == null) continue;
                Assert.AreNotEqual(form.DisplayName + " outside", form.NameOf(true), $"{form.name} names its outdoor rooms");
                Assert.AreEqual(form.DisplayName, form.NameOf(false), form.name);
            }
        }
    }
}
