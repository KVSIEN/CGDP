using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using CGD.Core;
using CGD.Level;
using static CGD.Tests.RoomTestKit;

namespace CGD.Tests
{
    // Things standing along a way (RouteFeature): over the path, against the walls beside it, or
    // on the floor beside it, a spacing apart where it runs straight, the path itself always left
    // open and the room whole.
    public class RouteFeatureTests
    {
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

        private static RandomStream Stream(int seed) => new(new Seed((ulong)seed));

        private RouteFeature Route(params RoutePiece[] pieces)
        {
            var route = ScriptableObject.CreateInstance<RouteFeature>();
            _made.Add(route);
            Set(route, "_pieces", pieces);
            return route;
        }

        private GameObject Prefab(string name)
        {
            var prefab = new GameObject(name);
            _made.Add(prefab);
            return prefab;
        }

        // The row `y` of the room, west to east, as a Lane.
        private static WorldSite Lane(RoomStructure room, int y, int length)
        {
            var path = new List<Vector2Int>();
            for (int x = 0; x < length; x++) path.Add(new Vector2Int(x, y));
            return WorldSite.Area(room, SiteSlot.Lane, new RectInt(0, y, length, 1), path[0], new List<RectInt>(), path);
        }

        // A 12 × 3 room, its middle row an alley between two full-height walls (a low one on its
        // last stretch north, and with `door` a door in the south one), open at both ends.
        private static RoomStructure Alley(bool door = true)
        {
            RoomStructure room = Room(12, 3, new Vector2Int(0, 1), new Vector2Int(11, 1));
            var walls = new List<PartitionEdge>();
            for (int x = 2; x <= 9; x++)
            {
                walls.Add(new PartitionEdge(new Vector2Int(x, 1), new Vector2Int(x, 2), x >= 8 ? CoverHeights.LowMax : 0f, dividesZones: false));
                walls.Add(new PartitionEdge(new Vector2Int(x, 1), new Vector2Int(x, 0), 0f, dividesZones: false, hasDoor: door && x == 5));
            }
            Assert.IsTrue(room.TryAddPartition(walls));
            return room;
        }

        [Test]
        public void PiecesOverThePathStandASpacingApartWithTheirSidesKeptOpen()
        {
            RoomStructure room = Room(14, 5, new Vector2Int(0, 2));
            GameObject gate = Prefab("Gate");
            RouteFeature route = Route(new RoutePiece { Prefab = gate, Stance = RouteStance.Over, Spacing = 3, Most = 3, BothSides = true });

            Assert.IsTrue(route.TryBuild(Lane(room, 2, 14), null, Stream(1)));
            Assert.AreEqual(3, room.Fixtures.Count, "three at most");
            float last = 0f;
            foreach (StructureFixture fixture in room.Fixtures)
            {
                Assert.AreEqual(2.5f, fixture.Position.y, 1e-4f, "on the path");
                Assert.GreaterOrEqual(fixture.Position.x - last, 3f, "a spacing on from the last");
                Assert.AreEqual(Vector2Int.right, fixture.Facing, "turned along it");
                var tile = Vector2Int.FloorToInt(fixture.Position);
                Assert.IsTrue(room.IsFree(tile), "taking no floor");
                Assert.IsTrue(room.Has(tile + Vector2Int.up, RoomTileTags.Access) && room.Has(tile + Vector2Int.down, RoomTileTags.Access), "its sides kept open");
                last = fixture.Position.x;
            }
        }

        [Test]
        public void APieceFromTheEndStandsASpacingShortOfWhereThePathArrives()
        {
            RoomStructure room = Room(14, 5, new Vector2Int(0, 2));
            GameObject guardian = Prefab("Guardian");
            RouteFeature route = Route(new RoutePiece { Prefab = guardian, Stance = RouteStance.Beside, Spacing = 1, Most = 1, BothSides = true, Height = 1.2f, FromEnd = true });

            Assert.IsTrue(route.TryBuild(Lane(room, 2, 14), null, Stream(3)));
            Assert.AreEqual(2, room.Fixtures.Count, "a pair");
            foreach (StructureFixture fixture in room.Fixtures)
            {
                var tile = Vector2Int.FloorToInt(fixture.Position);
                Assert.AreEqual(12, tile.x, "a tile short of the path's last");
                Assert.AreNotEqual(2, tile.y, "beside the path, not on it");
            }
        }

        [Test]
        public void PiecesAgainstTheWallStandOnTallWallsOnlyAndNeverOnADoor()
        {
            RoomStructure room = Alley();
            GameObject pipes = Prefab("Pipes");
            RouteFeature route = Route(new RoutePiece { Prefab = pipes, Stance = RouteStance.AgainstWall, Spacing = 1, Most = 20, BothSides = true });

            Assert.IsTrue(route.TryBuild(Lane(room, 1, 12), null, Stream(2)));
            bool north = false, south = false;
            foreach (StructureFixture fixture in room.Fixtures)
            {
                var tile = Vector2Int.FloorToInt(fixture.Position);
                Assert.AreEqual(1, tile.y, "on the alley");
                Vector2Int wall = -fixture.Facing;
                Assert.IsTrue(room.IsPartitioned(tile, tile + wall), $"against a wall at {tile}");
                Assert.Greater(Vector2.Dot(fixture.Position - (tile + Vector2.one * 0.5f), wall), 0f, "set back toward it, facing the alley");
                Assert.IsFalse(wall == Vector2Int.up && tile.x >= 8, $"not on the low wall at {tile}");
                Assert.IsFalse(wall == Vector2Int.down && tile.x == 5, "not on the door");
                north |= wall == Vector2Int.up;
                south |= wall == Vector2Int.down;
                Assert.IsTrue(room.IsFree(tile), "the alley stays open");
            }
            Assert.IsTrue(north && south, "both walls");
        }

        [Test]
        public void TwoRoutesAlongTheSameWayNeverStandInOneTile()
        {
            // An alley's pipes and a frontage's signs lay along the same tiles from two sites.
            RoomStructure room = Alley(door: false);
            Route(new RoutePiece { Prefab = Prefab("Pipes"), Stance = RouteStance.AgainstWall, Spacing = 2, Most = 20 })
                .TryBuild(Lane(room, 1, 12), null, Stream(4));
            int pipes = room.Fixtures.Count;
            Route(new RoutePiece { Prefab = Prefab("Sign"), Stance = RouteStance.AgainstWall, Spacing = 1, Most = 20 })
                .TryBuild(Lane(room, 1, 12), null, Stream(5));
            Route(new RoutePiece { Prefab = Prefab("Gantry"), Stance = RouteStance.Over, Spacing = 1, Most = 20 })
                .TryBuild(Lane(room, 1, 12), null, Stream(6));

            Assert.Greater(pipes, 0);
            Assert.Greater(room.Fixtures.Count, pipes, "the later routes stand in the tiles left");
            var tiles = new HashSet<Vector2Int>();
            foreach (StructureFixture fixture in room.Fixtures)
                Assert.IsTrue(tiles.Add(Vector2Int.FloorToInt(fixture.Position)), $"two pieces in {Vector2Int.FloorToInt(fixture.Position)}");
        }

        [Test]
        public void OneSidedPiecesTakeTurnsBetweenTheSides()
        {
            RoomStructure room = Alley(door: false);
            RouteFeature route = Route(new RoutePiece { Prefab = Prefab("Sign"), Stance = RouteStance.AgainstWall, Spacing = 2, Most = 3 });
            route.TryBuild(Lane(room, 1, 12), null, Stream(3));

            Assert.AreEqual(3, room.Fixtures.Count);
            Assert.AreNotEqual(room.Fixtures[0].Facing, room.Fixtures[1].Facing, "one wall, then the other");
            Assert.AreNotEqual(room.Fixtures[1].Facing, room.Fixtures[2].Facing);
        }

        [Test]
        public void PiecesBesideThePathAreCoverInPairsAndNeverOnTheWay()
        {
            RoomStructure room = Room(14, 7, new Vector2Int(0, 3));
            GameObject lantern = Prefab("Lantern");
            RouteFeature route = Route(new RoutePiece { Prefab = lantern, Stance = RouteStance.Beside, Spacing = 2, Most = 4, BothSides = true, Height = 1.1f });
            WorldSite lane = Lane(room, 3, 14);

            Assert.IsTrue(route.TryBuild(lane, null, Stream(4)));
            Assert.AreEqual(8, room.Fixtures.Count, "four pairs");
            foreach (StructureFixture fixture in room.Fixtures)
            {
                var tile = Vector2Int.FloorToInt(fixture.Position);
                Assert.AreEqual(1, Mathf.Abs(tile.y - 3), "right beside the path");
                Assert.IsTrue(room.Has(tile, RoomTileTags.Prop), "taken as a prop");
                Assert.AreEqual(1.1f, room.PropHeightAt(tile), 1e-4f, "low cover");
                Assert.AreEqual(new Vector2Int(0, 3 - tile.y), fixture.Facing, "facing the path");
            }
            foreach (Vector2Int tile in lane.Path) Assert.IsTrue(room.IsFree(tile), "the path stays open");
            Assert.IsTrue(room.StaysConnected(System.Array.Empty<Vector2Int>()), "the room stays whole");
        }

        [Test]
        public void NothingStandsOnARouteOrAPathTooShortToLine()
        {
            RoomStructure room = Room(14, 7, new Vector2Int(0, 3));
            for (int x = 0; x < 14; x++) room.Tag(new Vector2Int(x, 4), RoomTileTags.Walkway);
            RouteFeature route = Route(new RoutePiece { Prefab = Prefab("Bin"), Stance = RouteStance.Beside, Spacing = 1, Most = 20, Height = 1f });

            route.TryBuild(Lane(room, 3, 14), null, Stream(5));
            foreach (StructureFixture fixture in room.Fixtures)
                Assert.AreEqual(2, Mathf.FloorToInt(fixture.Position.y), "only on the side with no route");

            RoomStructure small = Room(6, 6, new Vector2Int(0, 3));
            Assert.IsFalse(route.TryBuild(Lane(small, 3, 2), null, Stream(5)), "two tiles have no middle to line");
        }
    }
}
