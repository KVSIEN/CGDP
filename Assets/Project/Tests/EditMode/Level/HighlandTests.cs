using System.Collections.Generic;
using CGD.Algorithms;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using CGD.Core;
using CGD.Level;

namespace CGD.Tests
{
    // BIO's highlands (HighlandStructureRule): rolling ground every step of which can be walked,
    // mountains toward the walls, sites on plateaus with the room's place in a building on one,
    // and the pieces under it: the skeleton, the heights, rolling ground in the structure, the
    // smooth surface and thermal erosion.
    public class HighlandTests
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

        private static RandomStream Stream(int seed) => new(new Seed((ulong)seed));

        private static readonly Vector2Int[] Doors = { new(0, 12), new(35, 8) };

        // A 36 × 24 highland 14 m tall that takes levels 0 to 10, its way in on the west wall.
        private static RoomStructure Land(int highest = 10, params Vector2Int[] doors)
        {
            if (doors.Length == 0) doors = Doors;
            var footprint = RoomFootprint.Rectangle(new RectInt(0, 0, 36, 24));
            RoomStructure room = new RoomStructurePlanner().Prepare(footprint, 14f, doors);
            room.AllowLevels(0, highest);
            room.SetArrival(doors[0]);
            room.AssignZones();
            return room;
        }

        private static void AssertWalkable(RoomStructure room, string context)
        {
            foreach (Vector2Int tile in room.Footprint.Tiles)
                foreach (Vector2Int side in GridNeighbours.Four)
                {
                    if (!room.Contains(tile + side)) continue;
                    Assert.LessOrEqual(Mathf.Abs(room.LevelOf(tile) - room.LevelOf(tile + side)), 1, $"{context}: {tile} beside {tile + side}");
                    if (!room.IsPartitioned(tile, tile + side))
                        Assert.IsTrue(room.CanStep(tile, tile + side), $"{context}: walked from {tile} to {tile + side}");
                }
            Assert.IsTrue(room.StaysConnected(System.Array.Empty<Vector2Int>()), $"{context}: every tile reachable");
            foreach (Vector2Int entrance in room.Entrances)
                Assert.AreEqual(0, room.LevelOf(entrance), $"{context}: the doorway at {entrance}");
        }

        [Test]
        public void TheLandRollsAndEveryStepOfItCanBeWalked()
        {
            var rule = Make<HighlandStructureRule>();
            for (int seed = 1; seed <= 10; seed++)
            {
                RoomStructure room = Land();
                rule.Apply(room, Stream(seed), new HostedPlace(Make<RoomFunction>(), null));
                Assert.IsTrue(room.HasGround, $"seed {seed}: laid as rolling ground");
                AssertWalkable(room, $"seed {seed}");
            }
        }

        [Test]
        public void MountainsRiseTowardTheWalls()
        {
            var rule = Make<HighlandStructureRule>();
            float edge = 0f, middle = 0f;
            int edges = 0, middles = 0;
            for (int seed = 1; seed <= 10; seed++)
            {
                RoomStructure room = Land();
                rule.Apply(room, Stream(seed));
                foreach (Vector2Int tile in room.Footprint.Tiles)
                {
                    bool atEdge = tile.x <= 1 || tile.y <= 1 || tile.x >= 34 || tile.y >= 22;
                    bool inMiddle = tile.x >= 12 && tile.x < 24 && tile.y >= 8 && tile.y < 16;
                    if (atEdge && !room.Has(tile, RoomTileTags.NearDoor)) { edge += room.LevelOf(tile); edges++; }
                    if (inMiddle) { middle += room.LevelOf(tile); middles++; }
                }
            }
            Assert.Greater(edge / edges, middle / middles + 1f, "the ring of mountains stands well over the middle");
        }

        [Test]
        public void ThePlaceIsARoofedBuildingOnAFlatPlateau()
        {
            var rule = Make<HighlandStructureRule>();
            var place = Make<RoomFunction>();
            int hosted = 0;
            for (int seed = 1; seed <= 10; seed++)
            {
                RoomStructure room = Land();
                rule.Apply(room, Stream(seed), new HostedPlace(place, null));
                room.AssignZones();
                foreach (StructureSpace space in room.Spaces)
                {
                    if (space.Function != place) continue;
                    hosted++;
                    Assert.IsTrue(space.Roofed, $"seed {seed}: a building");
                }
            }
            Assert.GreaterOrEqual(hosted, 8, "nearly every highland finds its place a plateau");
        }

        [Test]
        public void TheSameSeedShapesTheSameLand()
        {
            var rule = Make<HighlandStructureRule>();
            RoomStructure a = Land(), b = Land();
            rule.Apply(a, Stream(3));
            rule.Apply(b, Stream(3));
            foreach (Vector2Int tile in a.Footprint.Tiles) Assert.AreEqual(a.LevelOf(tile), b.LevelOf(tile), $"{tile}");
        }

        [Test]
        public void ARoomThatTakesNoLevelStaysFlat()
        {
            RoomStructure room = Land(highest: 0);
            Make<HighlandStructureRule>().Apply(room, Stream(1));
            Assert.IsFalse(room.HasElevation);
        }

        // --- Rolling ground in the structure ---------------------------------------------

        // A rise one level up from x = 10 to x = 29, the doorways at both ends on level 0.
        private static int Hill(Vector2Int tile) => tile.x >= 10 && tile.x < 30 ? 1 : 0;

        [Test]
        public void GroundALevelApartIsWalkedBothWaysWithoutStairs()
        {
            RoomStructure room = Land();
            Assert.IsTrue(room.TrySetGround(Hill));
            Assert.IsTrue(room.CanStep(new Vector2Int(9, 5), new Vector2Int(10, 5)));
            Assert.IsTrue(room.CanStep(new Vector2Int(10, 5), new Vector2Int(9, 5)));
            Assert.IsFalse(room.IsLedge(new Vector2Int(9, 5), new Vector2Int(10, 5)));
        }

        [Test]
        public void GroundIsRefusedWhereItWouldStrandAnyone()
        {
            Assert.IsFalse(Land().TrySetGround(tile => tile.x >= 10 ? 2 : 0), "two levels apart is a cliff");
            Assert.IsFalse(Land().TrySetGround(tile => 1), "the doorways stay on level 0");
            Assert.IsFalse(Land(highest: 2).TrySetGround(tile => Mathf.Min(tile.x / 6, 3)), "above what the room takes");
            RoomStructure kept = Land();
            Assert.IsFalse(kept.TrySetGround(tile => 1));
            Assert.IsFalse(kept.HasElevation, "nothing laid when refused");
        }

        [Test]
        public void TheSurfaceRunsThroughEachTilesCentreAndSlopesBetween()
        {
            RoomStructure room = Land();
            room.TrySetGround(Hill);
            Assert.AreEqual(0f, GroundSurface.LevelAt(room, new Vector2(9.5f, 5.5f)), 1e-4f);
            Assert.AreEqual(1f, GroundSurface.LevelAt(room, new Vector2(10.5f, 5.5f)), 1e-4f);
            Assert.AreEqual(0.5f, GroundSurface.LevelAt(room, new Vector2(10f, 5.5f)), 1e-4f, "halfway up the slope at the tiles' shared edge");
            Assert.AreEqual(0f, GroundSurface.LevelAt(room, new Vector2(0.1f, 12.5f)), 1e-4f, "against the wall, the tile's own level");
        }

        // --- The pieces -------------------------------------------------------------------

        [Test]
        public void SitesKeepTheirDistanceAndThePathsJoinEverything()
        {
            var bounds = new RectInt(0, 0, 36, 24);
            for (int seed = 1; seed <= 10; seed++)
            {
                HighlandSkeleton skeleton = HighlandSkeleton.Lay(bounds, Doors, tile => bounds.Contains(tile), 5, 7f, 4, 1, Stream(seed));
                Assert.Greater(skeleton.SiteCount, 1, $"seed {seed}");
                for (int a = 0; a < skeleton.Nodes.Count; a++)
                    for (int b = a + 1; b < skeleton.Nodes.Count; b++)
                        if (a >= skeleton.EntranceCount || b >= skeleton.EntranceCount)
                            Assert.GreaterOrEqual(Vector2Int.Distance(skeleton.Nodes[a], skeleton.Nodes[b]), 6.9f, $"seed {seed}");

                var groups = new DisjointSet(skeleton.Nodes.Count);
                foreach ((int a, int b) in skeleton.Paths) groups.Union(a, b);
                for (int i = 1; i < skeleton.Nodes.Count; i++) Assert.IsTrue(groups.Find(i) == groups.Find(0), $"seed {seed}: node {i} joined");
                Assert.AreEqual(skeleton.Nodes.Count, skeleton.Paths.Count, $"seed {seed}: a tree and one loop");
            }
        }

        [Test]
        public void ErosionMovesGroundDownhillWithoutMakingOrLosingAny()
        {
            var heights = new float[25];
            heights[12] = 10f;
            ThermalErosion.Apply(heights, 5, 5, 1f, 10);
            float total = 0f, highest = 0f;
            foreach (float h in heights) { total += h; highest = Mathf.Max(highest, h); }
            Assert.AreEqual(10f, total, 1e-3f);
            Assert.Less(highest, 10f, "the peak came down");
            Assert.Greater(heights[7], 0f, "onto its neighbours");
        }

        [Test]
        public void TheShippedHighlandBuildsWalkableLandWithItsPlaceAndBuildings()
        {
            var rule = AssetDatabase.LoadAssetAtPath<HighlandStructureRule>("Assets/Project/Data/Level/Structure/BioHighlandsStructureRule.asset");
            Assert.IsNotNull(rule);
            var place = Make<RoomFunction>();
            int buildings = 0;
            for (int seed = 1; seed <= 10; seed++)
            {
                RoomStructure room = Land();
                rule.Apply(room, Stream(seed), new HostedPlace(place, null));
                room.AssignZones();
                AssertWalkable(room, $"seed {seed}");
                foreach (StructureSpace space in room.Spaces)
                    if (space.Function != place) buildings++;
            }
            Assert.Greater(buildings, 5, "other sites get cottages, barns and the like");
        }

        [Test]
        public void BiosHighlandsAreRollingLand()
        {
            var form = AssetDatabase.LoadAssetAtPath<WorldForm>("Assets/Project/Data/Level/Worlds/BioHighlandsWorldForm.asset");
            Assert.IsNotNull(form);
            Assert.IsInstanceOf<HighlandStructureRule>(form.Outside);
            Assert.IsTrue(form.OutsideOpenToSky);
        }
    }
}
