using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using CGD.Core;
using CGD.Level;

namespace CGD.Tests
{
    // Every world's outdoor rooms show the ship once (WorldForm › Ship Moment, GDD › The Ship
    // Beneath): its hero piece stands against the room's outer wall in every seed, and the hull
    // sites it is stood on never reach inside the room or onto a doorway's front.
    public class ShipMomentTests
    {
        private const string Data = "Assets/Project/Data/Level/";
        private const int Seeds = 8;

        private static readonly (string form, string outside, Vector2Int size, float height)[] Worlds =
        {
            ("Worlds/BioHighlandsWorldForm.asset", "Structure/BioHighlandsStructureRule.asset", new Vector2Int(36, 24), 14f),
            ("Worlds/BioDepthsWorldForm.asset",    "Structure/BioDepthsStructureRule.asset",    new Vector2Int(30, 24), 6f),
            ("Worlds/TechCityWorldForm.asset",     "Structure/TechCityPlazaStructureRule.asset",  new Vector2Int(30, 24), 10f),
            ("Worlds/TechShrineWorldForm.asset",   "Structure/TechShrineOutsideStructureRule.asset", new Vector2Int(26, 26), 8f),
            ("Worlds/VoidCityWorldForm.asset",     "Structure/VoidCityStreetsStructureRule.asset", new Vector2Int(36, 36), 12f),
            ("Worlds/VoidTownWorldForm.asset",     "Structure/VoidTownStreetsStructureRule.asset", new Vector2Int(36, 36), 8f),
        };

        private static T Load<T>(string path) where T : Object
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(Data + path);
            Assert.IsNotNull(asset, path);
            return asset;
        }

        private static RoomStructure Room(Vector2Int size, float height)
        {
            Vector2Int[] doors = { new(0, size.y / 2), new(size.x - 1, size.y / 3) };
            RoomStructure room = new RoomStructurePlanner().Prepare(RoomFootprint.Rectangle(new RectInt(Vector2Int.zero, size)), height, doors);
            room.AllowLevels(RoomElevation.AnyLowest, RoomElevation.AnyHighest);
            room.SetArrival(doors[0]);
            room.AssignZones();
            return room;
        }

        [Test]
        public void EveryShippedWorldShowsTheShipInEachOfItsOutdoorRooms()
        {
            var missing = new List<string>();
            foreach (var world in Worlds)
            {
                var form = Load<WorldForm>(world.form);
                Assert.IsNotNull(form.ShipMoment, $"{world.form} has no ship moment");
                var outside = Load<RoomStructureRule>(world.outside);
                for (int seed = 1; seed <= Seeds; seed++)
                {
                    RoomStructure room = Room(world.size, world.height);
                    var random = new RandomStream(new Seed((ulong)seed));
                    outside.Apply(room, random);
                    int before = room.Fixtures.Count;
                    if (!form.ShipMoment.TryPlace(room, random.Fork("ship moment")) || room.Fixtures.Count <= before)
                        missing.Add($"{form.name} seed {seed}");
                }
            }
            Assert.IsEmpty(missing, "no ship moment: " + string.Join(", ", missing));
        }

        [Test]
        public void HullSitesLieAlongTheOuterWallOffTheDoorways()
        {
            RoomStructure room = Room(new Vector2Int(10, 8), 4f);
            List<WorldSite> sites = HullSites.Of(room, 4, new List<RectInt>());
            Assert.IsNotEmpty(sites);
            foreach (WorldSite site in sites)
            {
                Assert.AreEqual(SiteSlot.Hull, site.Slot);
                Assert.LessOrEqual(site.Path.Count, 4);
                foreach (Vector2Int tile in site.Path)
                {
                    bool onEdge = tile.x == 0 || tile.y == 0 || tile.x == 9 || tile.y == 7;
                    Assert.IsTrue(onEdge, $"{tile} is not against the outer wall");
                    Assert.IsFalse(room.Has(tile, WorldSite.KeepOut), $"{tile} is in front of a doorway or the centre");
                }
            }
        }

        [Test]
        public void TheSameRoomAndSeedShowTheShipInTheSamePlace()
        {
            var form = Load<WorldForm>(Worlds[4].form);
            var outside = Load<RoomStructureRule>(Worlds[4].outside);
            var spots = new List<Vector2>[2];
            for (int i = 0; i < 2; i++)
            {
                RoomStructure room = Room(Worlds[4].size, Worlds[4].height);
                var random = new RandomStream(new Seed(7));
                outside.Apply(room, random);
                form.ShipMoment.TryPlace(room, random.Fork("ship moment"));
                spots[i] = new List<Vector2>();
                foreach (StructureFixture fixture in room.Fixtures) spots[i].Add(fixture.Position);
            }
            CollectionAssert.AreEqual(spots[0], spots[1]);
        }
    }
}
