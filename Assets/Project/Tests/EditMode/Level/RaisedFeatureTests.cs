using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using CGD.Core;
using CGD.Level;

namespace CGD.Tests
{
    // Raised floor on a site (RaisedFeature) beyond a tower's one flight (CompoundFeatureTests):
    // a platform climbed from both ends, a tower core's solid block behind its top, a piece
    // standing on a dais; and the blocks a core is made of (RoomStructure.TryAddBlocks).
    public class RaisedFeatureTests
    {
        private readonly List<Object> _made = new();

        [TearDown]
        public void DestroyMade()
        {
            foreach (Object made in _made) Object.DestroyImmediate(made);
            _made.Clear();
        }

        private RaisedFeature Raised(Vector2Int size, int rise)
        {
            var raised = ScriptableObject.CreateInstance<RaisedFeature>();
            _made.Add(raised);
            Set(raised, "_size", size);
            Set(raised, "_rise", new IntRange(rise, rise));
            return raised;
        }

        private static void Set(object target, string name, object value) =>
            target.GetType().GetField(name, BindingFlags.NonPublic | BindingFlags.Instance).SetValue(target, value);

        private static RandomStream Stream(int seed) => new(new Seed((ulong)seed));

        // A flat 40 × 40 room, entered from the west; the site `radius` tiles round (28, 22), clear of the room's centre spot.
        private static WorldSite Site(int radius, out RoomStructure room)
        {
            var doors = new[] { new Vector2Int(0, 22) };
            room = new RoomStructurePlanner().Prepare(RoomFootprint.Rectangle(new RectInt(0, 0, 40, 40)), 8f, doors);
            room.AllowLevels(0, 6);
            room.SetArrival(doors[0]);
            return WorldSite.Round(room, SiteSlot.Plot, new Vector2Int(28, 22), radius, doors[0], new List<RectInt>());
        }

        private static RectInt BoundsOf(IReadOnlyList<Vector2Int> tiles)
        {
            Vector2Int min = tiles[0], max = tiles[0];
            foreach (Vector2Int tile in tiles)
            {
                min = Vector2Int.Min(min, tile);
                max = Vector2Int.Max(max, tile);
            }
            return new RectInt(min, max - min + Vector2Int.one);
        }

        [Test]
        public void APlatformIsClimbedFromBothEndsOfItsLength()
        {
            RaisedFeature platform = Raised(new Vector2Int(2, 5), 1);
            Set(platform, "_flights", RaisedFlights.BothEnds);
            WorldSite site = Site(5, out RoomStructure room);
            Assert.IsTrue(platform.TryBuild(site, null, Stream(1)));

            ElevatedArea top = room.Elevations[0];
            RectInt bounds = BoundsOf(top.Tiles);
            Assert.AreEqual(10, top.Tiles.Count);
            Assert.AreEqual(2, top.Stairs.Count, "a flight at each end");
            Assert.AreEqual(-top.Stairs[0].Up, top.Stairs[1].Up, "climbing from opposite ends");
            Vector2Int along = bounds.width > bounds.height ? Vector2Int.right : Vector2Int.up;
            Assert.AreEqual(0, Vector2.Dot(top.Stairs[0].Up, new Vector2(along.y, along.x)), "up its length");
            Assert.AreEqual(1, top.Stairs[0].Rise);
            Assert.AreEqual(0, room.LedgeLadders.Count, "a level up needs no ladder");
            Assert.AreEqual(3, site.Built.Count, "the top and both flights kept clear of other sites");
            Assert.IsTrue(room.StaysConnected(System.Array.Empty<Vector2Int>()));
        }

        [Test]
        public void ATowerCoreIsASolidBlockBehindItsTopAwayFromItsStairs()
        {
            RaisedFeature tower = Raised(new Vector2Int(2, 2), 3);
            Set(tower, "_core", 2);
            WorldSite site = Site(5, out RoomStructure room);
            Assert.IsTrue(tower.TryBuild(site, null, Stream(1)));

            ElevatedArea top = room.Elevations[0];
            RectInt bounds = BoundsOf(top.Tiles);
            Assert.AreEqual(Vector2Int.right, top.Stairs[0].Up, "climbing from the west, the way in");
            Assert.AreEqual(4, room.Pillars.Count, "two by two of block");
            foreach (StructurePillar pillar in room.Pillars)
            {
                Assert.IsTrue(pillar.Block && pillar.Height == 0f, "solid, the room's full height");
                Assert.IsTrue(pillar.Position.x > bounds.xMax && pillar.Position.x < bounds.xMax + 2, "on the east, behind the top");
                Assert.IsTrue(pillar.Position.y > bounds.yMin && pillar.Position.y < bounds.yMax, "as long as the top's side");
            }
            Assert.AreEqual(1, room.LedgeLadders.Count, "a ladder up a side the core leaves free");
            Assert.AreNotEqual(Vector2Int.left, room.LedgeLadders[0].Back, "not up the core's side");
            Assert.AreEqual(3, site.Built.Count, "the top, its flight and its core kept clear of other sites");
            Assert.IsTrue(room.StaysConnected(System.Array.Empty<Vector2Int>()));
        }

        [Test]
        public void APieceStandsOnTheMiddleOfADais()
        {
            RaisedFeature dais = Raised(new Vector2Int(3, 3), 2);
            Set(dais, "_ladder", false);
            var piece = new GameObject("Piece");
            _made.Add(piece);
            Set(dais, "_onTop", piece);
            Set(dais, "_onTopHeight", 6f);
            WorldSite site = Site(5, out RoomStructure room);
            Assert.IsTrue(dais.TryBuild(site, null, Stream(1)));

            Vector2Int middle = BoundsOf(room.Elevations[0].Tiles).min + Vector2Int.one;
            Assert.AreEqual(1, room.Fixtures.Count);
            Assert.AreEqual(middle + Vector2.one * 0.5f, room.Fixtures[0].Position, "on the top's middle");
            Assert.AreEqual(room.Elevations[0].Stairs[0].Up, -room.Fixtures[0].Facing, "facing the stairs");
            Assert.AreEqual(2, room.LevelOf(middle));
            Assert.AreEqual(6f, room.PropHeightAt(middle), "high cover up there");
            Assert.IsTrue(room.StaysConnected(System.Array.Empty<Vector2Int>()), "walked round");
        }

        [Test]
        public void BlocksStandTogetherOrNotAtAllAndComeDownAgain()
        {
            Site(5, out RoomStructure room);
            Vector2Int[] core = { new(30, 30), new(31, 30) };
            Assert.IsFalse(room.TryAddBlocks(new[] { core[0], new Vector2Int(0, 22) }, 3f, null), "one on a doorway: none stand");
            Assert.AreEqual(0, room.Pillars.Count);
            Assert.IsTrue(room.IsFree(core[0]));

            Assert.IsTrue(room.TryAddBlocks(core, 3f, null));
            Assert.AreEqual(2, room.Pillars.Count);
            Assert.IsFalse(room.IsFree(core[1]));

            room.RemoveBlocks(core);
            Assert.AreEqual(0, room.Pillars.Count);
            Assert.IsTrue(room.IsOpen(core[0]) && room.IsOpen(core[1]), "their floor free again");
        }
    }
}
