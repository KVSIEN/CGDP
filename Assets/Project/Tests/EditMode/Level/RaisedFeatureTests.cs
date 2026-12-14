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
    // standing on a dais, a tower on a hill's plateau (RoomStructure.TryAddElevationOn); and the
    // blocks a core is made of (RoomStructure.TryAddBlocks).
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

        // The site's room with a hill: a plateau two levels up within 4 tiles of (28, 22), its
        // slope a level down at 5 tiles, level 0 beyond.
        private static WorldSite HillSite(int radius, out RoomStructure room)
        {
            WorldSite site = Site(radius, out room);
            Assert.IsTrue(room.TrySetGround(tile =>
            {
                int reach = Mathf.Max(Mathf.Abs(tile.x - 28), Mathf.Abs(tile.y - 22));
                return reach <= 4 ? 2 : reach == 5 ? 1 : 0;
            }), "the hill");
            return site;
        }

        [Test]
        public void ATowerStandsOnAHillsPlateauItsRiseOverIt()
        {
            RaisedFeature tower = Raised(new Vector2Int(2, 2), 3);
            WorldSite site = HillSite(4, out RoomStructure room);
            Assert.IsTrue(tower.TryBuild(site, null, Stream(1)));

            ElevatedArea top = room.Elevations[0];
            Assert.AreEqual(5, top.Level, "three levels over the plateau's two");
            foreach (Vector2Int tile in top.Tiles) Assert.IsFalse(room.IsGround(tile), "built floor, not ground");
            StairFlight flight = top.Stairs[0];
            Assert.AreEqual(2, room.LevelOf(flight.Foot), "climbed from the plateau");
            Assert.IsFalse(room.IsGround(flight.Tile), "its flight built too");
            Assert.IsTrue(room.IsGround(flight.Foot), "the plateau round it still ground");
            Assert.AreEqual(1, room.LedgeLadders.Count, "and a ladder from the plateau");
            Assert.IsTrue(room.StaysConnected(System.Array.Empty<Vector2Int>()));
        }

        [Test]
        public void RaisedFloorOffLevelZeroIsForFeaturesOnlyAndARefusedOneLeavesTheHill()
        {
            HillSite(4, out RoomStructure room);
            var tiles = new List<Vector2Int> { new(27, 22), new(28, 22) };
            var flight = new[] { new StairFlight(new Vector2Int(26, 22), Vector2Int.right) };
            Assert.IsFalse(room.TryAddElevation(new ElevatedArea(ElevationKind.Island, 3, tiles, flight, LedgeGuards.None)),
                "the rules' own areas still stand on level 0 only");

            // No way up: refused, and the plateau is as it was.
            Assert.IsFalse(room.TryAddElevationOn(new ElevatedArea(ElevationKind.Island, 5, tiles, System.Array.Empty<StairFlight>(), LedgeGuards.All(LedgeGuard.HalfWall))));
            foreach (Vector2Int tile in tiles)
            {
                Assert.AreEqual(2, room.LevelOf(tile), "back on the plateau's level");
                Assert.IsTrue(room.IsGround(tile), "ground again");
            }
            Assert.AreEqual(0, room.Elevations.Count);

            Assert.IsTrue(room.TryAddElevationOn(new ElevatedArea(ElevationKind.Island, 3, tiles, flight, LedgeGuards.None)), "a level up from the plateau");
            Assert.AreEqual(3, room.LevelOf(tiles[0]));
        }

        [Test]
        public void ATowerCoresLiftStandsInTheCornerBetweenItsTopAndItsCore()
        {
            RaisedFeature tower = Raised(new Vector2Int(2, 1), 3);
            Set(tower, "_core", 2);
            Set(tower, "_lift", true);
            // A lane two tiles across, as the TECH plaza's strips.
            var doors = new[] { new Vector2Int(0, 22) };
            RoomStructure room = new RoomStructurePlanner().Prepare(RoomFootprint.Rectangle(new RectInt(0, 0, 40, 40)), 10f, doors);
            room.AllowLevels(0, 6);
            room.SetArrival(doors[0]);
            var lane = new List<Vector2Int>();
            for (int x = 20; x < 29; x++) lane.Add(new Vector2Int(x, 31));
            WorldSite site = WorldSite.Area(room, SiteSlot.Lane, new RectInt(20, 30, 9, 2), doors[0], new List<RectInt>(), lane);
            Assert.IsTrue(tower.TryBuild(site, null, Stream(1)));

            Assert.AreEqual(1, room.Lifts.Count, "a lift");
            LiftShaft lift = room.Lifts[0];
            ElevatedArea top = room.Elevations[0];
            CollectionAssert.Contains(top.Tiles, lift.TopFloor, "boarded from the top at the top");
            Assert.AreEqual(0, lift.Bottom);
            Assert.AreEqual(3, lift.Top);
            Assert.AreEqual(0, room.LevelOf(lift.BottomFloor), "and from the floor at the bottom");
            Assert.IsTrue(room.Has(lift.Tile + lift.Wall, RoomTileTags.Structure), "its panels against the core");
            Assert.IsTrue(site.Bounds.Contains(lift.Tile), "inside the lane");
            Assert.IsTrue(room.Has(lift.Tile, RoomTileTags.Structure) && room.Has(lift.BottomFloor, RoomTileTags.Landing) && room.Has(lift.TopFloor, RoomTileTags.Landing));
            Assert.IsTrue(room.StaysConnected(System.Array.Empty<Vector2Int>()), "the stairs still the way up");
        }

        [Test]
        public void ALiftNeedsSomethingSolidBehindItAndAStoreyToClimb()
        {
            Site(5, out RoomStructure room);
            var tiles = new List<Vector2Int> { new(27, 22), new(28, 22) };
            var flight = new[] { new StairFlight(new Vector2Int(24, 22), Vector2Int.right, rise: 3) };
            Assert.IsTrue(room.TryAddElevationOn(new ElevatedArea(ElevationKind.Island, 3, tiles, flight, LedgeGuards.All(LedgeGuard.HalfWall))));

            var shaft = new Vector2Int(28, 23);
            Assert.IsFalse(room.TryAddLift(new LiftShaft(shaft, 0, 3, Vector2Int.up, Vector2Int.down, Vector2Int.right)), "nothing solid on its panels' side");
            Assert.IsTrue(room.TryAddBlocks(new[] { new Vector2Int(29, 23) }, 3f, null));
            Assert.IsFalse(room.TryAddLift(new LiftShaft(shaft, 0, 1, Vector2Int.up, Vector2Int.down, Vector2Int.right)), "not a storey up");
            Assert.IsTrue(room.TryAddLift(new LiftShaft(shaft, 0, 3, Vector2Int.up, Vector2Int.down, Vector2Int.right)));
            Assert.AreEqual(1, room.Lifts.Count);
            Assert.IsFalse(room.IsFree(shaft), "the shaft taken");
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
