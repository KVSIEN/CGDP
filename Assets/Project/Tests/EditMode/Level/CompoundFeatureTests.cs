using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using CGD.Core;
using CGD.Level;

namespace CGD.Tests
{
    // Compounds (CompoundFeature: parts at anchors on one outline, the first the core) and the
    // parts they are made of: a wall round the edge with a gate toward the way in (WallFeature)
    // and a tower, its top raised and guarded, climbed by stairs and a ladder (RaisedFeature).
    public class CompoundFeatureTests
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

        // A flat 40 × 40 room, entered from the west; the site `radius` tiles round (28, 22), clear of the room's centre spot.
        private static WorldSite Site(int radius, out RoomStructure room)
        {
            var doors = new[] { new Vector2Int(0, 22) };
            room = new RoomStructurePlanner().Prepare(RoomFootprint.Rectangle(new RectInt(0, 0, 40, 40)), 8f, doors);
            room.AllowLevels(0, 6);
            room.SetArrival(doors[0]);
            return WorldSite.Round(room, SiteSlot.Plot, new Vector2Int(28, 22), radius, doors[0], new List<RectInt>());
        }

        private RaisedFeature Tower()
        {
            var tower = Make<RaisedFeature>();
            Set(tower, "_rise", new IntRange(3, 3));
            return tower;
        }

        private CompoundFeature Castle(int towers)
        {
            var keep = Make<PlanBuildingFeature>();
            Set(keep, "_plan", AssetDatabase.LoadAssetAtPath<BuildingPlan>("Assets/Project/Data/Level/Buildings/BioCastleBuildingPlan.asset"));
            Set(keep, "_minSize", new Vector2Int(5, 5));
            Set(keep, "_maxSize", new Vector2Int(5, 5));
            var castle = Make<CompoundFeature>();
            Set(castle, "_minSize", new Vector2Int(11, 11));
            Set(castle, "_maxSize", new Vector2Int(11, 11));
            Set(castle, "_parts", new[]
            {
                new CompoundPart { Feature = keep, Anchor = SiteAnchor.Centre },
                new CompoundPart { Feature = Make<WallFeature>(), Anchor = SiteAnchor.Centre },
                new CompoundPart { Feature = Tower(), Anchor = SiteAnchor.Corners, Most = towers },
            });
            return castle;
        }

        [Test]
        public void ACastleIsItsKeepInsideACurtainWallWithTowersAtItsCorners()
        {
            CompoundFeature castle = Castle(towers: 2);
            Assert.IsTrue(castle.CanHost, "its keep can host");
            var place = Make<RoomFunction>();
            for (int seed = 1; seed <= 5; seed++)
            {
                WorldSite site = Site(9, out RoomStructure room);
                Assert.IsTrue(castle.TryBuild(site, new HostedPlace(place, null), Stream(seed)), $"seed {seed}: the castle stands");
                Assert.AreEqual(1, Count(room.Spaces, space => space.Function == place), $"seed {seed}: the keep holds the place");
                Assert.Greater(Count(room.Partitions, edge => edge.Height == 3f && !edge.DividesZones), 20, $"seed {seed}: a curtain wall that divides nothing");
                Assert.AreEqual(2, room.Elevations.Count, $"seed {seed}: two towers");
                foreach (ElevatedArea tower in room.Elevations)
                    Assert.IsTrue(tower.Kind == ElevationKind.Island && tower.Level == 3 && tower.Stairs.Count == 1, $"seed {seed}: raised three levels, one flight");
                Assert.IsTrue(room.StaysConnected(System.Array.Empty<Vector2Int>()), $"seed {seed}: the room stays whole");
                CollectionAssert.Contains(site.Built, Outline(site.Built), $"seed {seed}: the outline is kept clear of other sites");
            }
        }

        [Test]
        public void ACompoundWhoseCoreCannotStandBuildsNothing()
        {
            var tower = Tower();
            Set(tower, "_rise", new IntRange(9, 9));
            var compound = Make<CompoundFeature>();
            Set(compound, "_parts", new[]
            {
                new CompoundPart { Feature = tower, Anchor = SiteAnchor.Corners },
                new CompoundPart { Feature = Make<WallFeature>(), Anchor = SiteAnchor.Centre },
            });
            Assert.IsFalse(compound.CanHost);
            Assert.IsFalse(compound.TryBuild(Site(4, out RoomStructure room), null, Stream(1)), "no floor allowed nine levels up");
            Assert.AreEqual(0, room.Partitions.Count, "so no wall either");
        }

        [Test]
        public void AWallRingsItsSiteWithAGateTowardTheWayIn()
        {
            var wall = Make<WallFeature>();
            WorldSite site = Site(4, out RoomStructure room);
            WorldSite yard = site.Part(new RectInt(25, 19, 6, 6), new Vector2Int(28, 22));
            Assert.IsTrue(wall.TryBuild(yard, null, Stream(1)));
            Assert.AreEqual(4 * 6 - 2, room.Partitions.Count, "all round but the gate");
            Assert.IsFalse(room.IsPartitioned(new Vector2Int(25, 21), new Vector2Int(24, 21)), "the gate, on the west, the way in");
            Assert.IsFalse(room.IsPartitioned(new Vector2Int(25, 22), new Vector2Int(24, 22)));
            room.AssignZones();
            Assert.AreEqual(1, room.ZoneCount, "the yard is not a place of its own");
        }

        [Test]
        public void ATowerIsRaisedGuardedAndClimbedByStairsAndALadder()
        {
            WorldSite site = Site(5, out RoomStructure room);
            Assert.IsTrue(Tower().TryBuild(site, null, Stream(1)));
            ElevatedArea top = room.Elevations[0];
            Assert.AreEqual(4, top.Tiles.Count, "two by two");
            Assert.AreEqual(LedgeGuard.HalfWall, top.GuardOn(top.Tiles[0], top.Tiles[0] + Vector2Int.left), "a parapet");
            Assert.AreEqual(3, top.Stairs[0].Rise, "one long flight");
            Assert.AreEqual(Vector2Int.right, top.Stairs[0].Up, "climbing from the west, the way in");
            Assert.AreEqual(1, room.LedgeLadders.Count, "and a ladder");
            Assert.AreEqual(Vector2Int.left, room.LedgeLadders[0].Back, "up the far side");
            Assert.AreEqual(2, site.Built.Count, "the top and its flight kept clear of other sites");
        }

        [Test]
        public void AnAbbeyIsItsChurchInsideARingOfColumns()
        {
            var church = Make<BuildingFeature>();
            Set(church, "_buildings", new[] { new PavilionKind { Function = Make<RoomFunction>(), Name = "Church", MinSize = new Vector2Int(4, 5), MaxSize = new Vector2Int(4, 5), Weight = 1f } });
            var abbey = Make<CompoundFeature>();
            Set(abbey, "_minSize", new Vector2Int(10, 10));
            Set(abbey, "_maxSize", new Vector2Int(10, 10));
            Set(abbey, "_parts", new[]
            {
                new CompoundPart { Feature = church, Anchor = SiteAnchor.Centre },
                new CompoundPart { Feature = Make<ColonnadeFeature>(), Anchor = SiteAnchor.Centre },
            });

            WorldSite site = Site(8, out RoomStructure room);
            Assert.IsTrue(abbey.TryBuild(site, null, Stream(1)));
            Assert.AreEqual(1, room.Spaces.Count, "the church");
            RectInt outline = Outline(site.Built);
            Assert.GreaterOrEqual(room.Pillars.Count, 12, "columns all round");
            foreach (StructurePillar column in room.Pillars)
            {
                var tile = new Vector2Int(Mathf.FloorToInt(column.Position.x), Mathf.FloorToInt(column.Position.y));
                bool onEdge = tile.x == outline.xMin || tile.x == outline.xMax - 1 || tile.y == outline.yMin || tile.y == outline.yMax - 1;
                Assert.IsTrue(onEdge && outline.Contains(tile), $"{tile}: round the outline's edge");
                Assert.AreEqual(3.5f, column.Height, "an arcade's height, high cover");
                foreach (Vector2Int side in new[] { Vector2Int.right, Vector2Int.up })
                    Assert.IsFalse(room.Has(tile + side, RoomTileTags.Structure) && outline.Contains(tile + side) && Count(room.Pillars, p => p.Position == column.Position + (Vector2)side) > 0,
                        $"{tile}: a tile open between columns");
            }
            Assert.IsTrue(room.StaysConnected(System.Array.Empty<Vector2Int>()), "walked through anywhere");
        }

        private static RectInt Outline(IReadOnlyList<RectInt> built)
        {
            RectInt largest = built[0];
            foreach (RectInt spot in built) if (spot.width * spot.height > largest.width * largest.height) largest = spot;
            return largest;
        }

        private static int Count<T>(IEnumerable<T> items, System.Func<T, bool> match)
        {
            int count = 0;
            foreach (T item in items) if (match(item)) count++;
            return count;
        }
    }
}
