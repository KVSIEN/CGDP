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

        // Every step of the land (its rolling ground; a tower's raised floor and stairs are built
        // floor, with their own rules) a slope walked both ways, or a cliff (more than a level: a
        // ledge), and every tile reachable, so each cliff has a way round. Returns how many cliff edges.
        private static int AssertWalkable(RoomStructure room, string context)
        {
            int cliffs = 0;
            foreach (Vector2Int tile in room.Footprint.Tiles)
                foreach (Vector2Int side in GridNeighbours.Four)
                {
                    if (!room.Contains(tile + side) || room.IsPartitioned(tile, tile + side)) continue;
                    if (room.HasGround && (!room.IsGround(tile) || !room.IsGround(tile + side))) continue;
                    if (Mathf.Abs(room.LevelOf(tile) - room.LevelOf(tile + side)) > 1)
                    {
                        Assert.IsTrue(room.IsLedge(tile, tile + side), $"{context}: the cliff from {tile} to {tile + side} is a ledge");
                        cliffs++;
                        continue;
                    }
                    Assert.IsTrue(room.CanStep(tile, tile + side), $"{context}: walked from {tile} to {tile + side}");
                }
            Assert.IsTrue(room.StaysConnected(System.Array.Empty<Vector2Int>()), $"{context}: every tile reachable");
            foreach (Vector2Int entrance in room.Entrances)
                Assert.AreEqual(0, room.LevelOf(entrance), $"{context}: the doorway at {entrance}");
            return cliffs;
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

        // A feature that notes the sites it is offered and builds nothing.
        private sealed class Offered : WorldFeature
        {
            public readonly List<WorldSite> Sites = new();

            public override bool TryBuild(WorldSite site, HostedPlace? place, RandomStream random)
            {
                Sites.Add(site);
                return false;
            }
        }

        [Test]
        public void AGreatPlateauIsASquareOfFlatGroundHandedOutAsGrounds()
        {
            var grounds = Make<Offered>();
            var set = Make<FeatureSet>();
            typeof(FeatureSet).GetField("_slots", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)
                .SetValue(set, new[] { new SlotFeatures { Slot = SiteSlot.Grounds, Features = new[] { new FeatureChoice { Feature = grounds, Weight = 1f } } } });
            var rule = Make<HighlandStructureRule>();
            foreach ((string field, object value) in new (string, object)[] { ("_features", set), ("_greatPlateauChance", 1f) })
                typeof(HighlandStructureRule).GetField(field, System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).SetValue(rule, value);

            Vector2Int[] doors = { new(0, 18), new(47, 12) };
            for (int seed = 1; seed <= 10; seed++)
            {
                RoomStructure room = new RoomStructurePlanner().Prepare(RoomFootprint.Rectangle(new RectInt(0, 0, 48, 36)), 14f, doors);
                room.AllowLevels(0, 10);
                room.SetArrival(doors[0]);
                room.AssignZones();
                int before = grounds.Sites.Count;
                rule.Apply(room, Stream(seed));
                AssertWalkable(room, $"seed {seed}");
                Assert.LessOrEqual(grounds.Sites.Count - before, 1, $"seed {seed}: one great plateau at most");
                for (int i = before; i < grounds.Sites.Count; i++)
                {
                    WorldSite site = grounds.Sites[i];
                    Assert.AreEqual(SiteSlot.Grounds, site.Slot);
                    Assert.AreEqual(new Vector2Int(11, 11), site.Bounds.size, $"seed {seed}: eleven tiles square");
                    Assert.IsTrue(site.IsFlatAndClear(site.Bounds), $"seed {seed}: all of it flat, free and off the doorways and the centre");
                }
            }
            Assert.GreaterOrEqual(grounds.Sites.Count, 5, "most large highlands have room for one");
        }

        [Test]
        public void ThePathsAreHandedOutAsLanesAndTheLandIsAsWithoutThem()
        {
            var lanes = Make<Offered>();
            var withLanes = Make<FeatureSet>();
            typeof(FeatureSet).GetField("_slots", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)
                .SetValue(withLanes, new[] { new SlotFeatures { Slot = SiteSlot.Lane, Features = new[] { new FeatureChoice { Feature = lanes, Weight = 1f } } } });
            var with = Make<HighlandStructureRule>();
            var without = Make<HighlandStructureRule>();
            typeof(HighlandStructureRule).GetField("_features", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).SetValue(with, withLanes);

            for (int seed = 1; seed <= 10; seed++)
            {
                RoomStructure lined = Land(), bare = Land();
                int before = lanes.Sites.Count;
                with.Apply(lined, Stream(seed));
                without.Apply(bare, Stream(seed));
                Assert.Greater(lanes.Sites.Count, before, $"seed {seed}: the paths are handed out");
                for (int i = before; i < lanes.Sites.Count; i++)
                {
                    WorldSite site = lanes.Sites[i];
                    Assert.AreEqual(SiteSlot.Lane, site.Slot);
                    Assert.GreaterOrEqual(site.Path.Count, 3, $"seed {seed}: long enough to line");
                    for (int t = 0; t < site.Path.Count; t++)
                    {
                        Vector2Int tile = site.Path[t];
                        Assert.IsTrue(lined.Has(tile, RoomTileTags.Walkway) && lined.IsFree(tile), $"seed {seed}: {tile} is open path, not in a building");
                        if (t > 0) Assert.LessOrEqual(Mathf.Max(Mathf.Abs(tile.x - site.Path[t - 1].x), Mathf.Abs(tile.y - site.Path[t - 1].y)), 1, $"seed {seed}: tile by tile");
                    }
                }
                foreach (Vector2Int tile in lined.Footprint.Tiles)
                    Assert.AreEqual(bare.LevelOf(tile), lined.LevelOf(tile), $"seed {seed}: the land at {tile} as without them");
                Assert.AreEqual(bare.Partitions.Count, lined.Partitions.Count, $"seed {seed}: the buildings as without them");
            }
        }

        [Test]
        public void TheGulliesAPathDipsThroughAreHandedOutAsCrossingsABridgeSpans()
        {
            var offered = Make<Offered>();
            var crossings = Make<FeatureSet>();
            typeof(FeatureSet).GetField("_slots", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)
                .SetValue(crossings, new[] { new SlotFeatures { Slot = SiteSlot.Crossing, Features = new[] { new FeatureChoice { Feature = offered, Weight = 1f } } } });
            var rule = Make<HighlandStructureRule>();
            typeof(HighlandStructureRule).GetField("_features", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).SetValue(rule, crossings);
            var bridge = Make<BridgeFeature>();

            int bridged = 0;
            for (int seed = 1; seed <= 40; seed++)
            {
                var footprint = RoomFootprint.Rectangle(new RectInt(0, 0, 48, 36));
                RoomStructure room = new RoomStructurePlanner().Prepare(footprint, 14f, new[] { new Vector2Int(0, 18), new Vector2Int(47, 12) });
                room.AllowLevels(0, 10);
                room.SetArrival(new Vector2Int(0, 18));
                room.AssignZones();
                int before = offered.Sites.Count;
                rule.Apply(room, Stream(seed));
                for (int i = before; i < offered.Sites.Count; i++)
                {
                    WorldSite site = offered.Sites[i];
                    IReadOnlyList<Vector2Int> run = site.Path;
                    Assert.AreEqual(SiteSlot.Crossing, site.Slot);
                    Assert.GreaterOrEqual(run.Count, 5, $"seed {seed}: a tile behind each bank, the banks and the gully");
                    Vector2Int along = run[1] - run[0];
                    int bank = room.LevelOf(run[1]);
                    bool onPath = false;
                    for (int t = 0; t < run.Count; t++)
                    {
                        if (t > 0) Assert.AreEqual(along, run[t] - run[t - 1], $"seed {seed}: straight");
                        bool isBank = t <= 1 || t >= run.Count - 2;
                        if (isBank) Assert.AreEqual(bank, room.LevelOf(run[t]), $"seed {seed}: {run[t]} on the banks' level");
                        else Assert.LessOrEqual(room.LevelOf(run[t]), bank - 1, $"seed {seed}: {run[t]} down in the gully");
                        if (!isBank && room.Has(run[t], RoomTileTags.Walkway)) onPath = true;
                    }
                    Assert.IsTrue(onPath, $"seed {seed}: the path goes down into the gully");
                    if (bridge.TryBuild(site, null, Stream(seed))) bridged++;
                }
            }
            Assert.Greater(offered.Sites.Count, 0, "wide highlands have paths through gullies");
            Assert.Greater(bridged, 0, "a bridge spans some of them");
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
            Assert.IsFalse(Land().TrySetGround(tile => tile.x >= 10 ? 2 : 0), "a cliff with no way up strands the ground above it");
            Assert.IsFalse(Land().TrySetGround(tile => 1), "the doorways stay on level 0");
            Assert.IsFalse(Land(highest: 2).TrySetGround(tile => Mathf.Min(tile.x / 6, 3)), "above what the room takes");
            RoomStructure kept = Land();
            Assert.IsFalse(kept.TrySetGround(tile => 1));
            Assert.IsFalse(kept.HasElevation, "nothing laid when refused");
        }

        [Test]
        public void ACliffIsTakenWhenThereIsAWayRoundIt()
        {
            // A shelf two levels up from x 10 on, but for a ramp tile a level up at its corner.
            RoomStructure shelf = Land(10, new Vector2Int(0, 12));
            Assert.IsTrue(shelf.TrySetGround(tile => tile.x < 10 ? 0 : tile.x == 10 && tile.y == 0 ? 1 : 2), "the ramp at the shelf's corner is a way up");
            Assert.IsTrue(shelf.IsLedge(new Vector2Int(9, 5), new Vector2Int(10, 5)), "the shelf's edge is a cliff");
            Assert.IsFalse(shelf.CanStep(new Vector2Int(9, 5), new Vector2Int(10, 5)));
            Assert.IsTrue(shelf.CanStep(new Vector2Int(9, 0), new Vector2Int(10, 0)), "up the ramp");
        }

        [Test]
        public void ACragStandsOnCliffsWithARampUp()
        {
            var rule = Make<HighlandStructureRule>();
            int crags = 0;
            for (int seed = 1; seed <= 10; seed++)
            {
                RoomStructure room = Land();
                rule.Apply(room, Stream(seed), new HostedPlace(Make<RoomFunction>(), null));
                if (AssertWalkable(room, $"seed {seed}") > 0) crags++;
            }
            Assert.GreaterOrEqual(crags, 7, "most highlands raise their place on a crag");
        }

        [Test]
        public void TheSurfaceKeepsEachSideOfACliffToItself()
        {
            RoomStructure room = Land(10, new Vector2Int(0, 12));
            Assert.IsTrue(room.TrySetGround(tile => tile.x < 10 ? 0 : tile.x == 10 && tile.y == 0 ? 1 : 2));
            var edge = new Vector2(10f, 5.5f);
            Assert.AreEqual(0f, GroundSurface.LevelAt(room, edge, new Vector2Int(9, 5)), 1e-4f, "the foot runs flat to the cliff");
            Assert.AreEqual(2f, GroundSurface.LevelAt(room, edge, new Vector2Int(10, 5)), 1e-4f, "the top runs flat to its edge");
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

        [Test]
        public void TheGroundIsEarthOnPathsRockOnCliffsAndTopsAndGrassElsewhere()
        {
            RoomStructure room = Land();
            room.TrySetGround(Hill);
            var path = new Vector2Int(5, 5);
            room.Tag(path, RoomTileTags.Walkway);
            Vector2 middle = path + Vector2.one * 0.5f;

            Color onPath = GroundBlend.At(room, middle, Vector3.up, 0f, 10);
            Assert.Greater(onPath.b, 0.9f, "earth on a path");
            Color low = GroundBlend.At(room, new Vector2(20.5f, 20.5f), Vector3.up, 0f, 10);
            Assert.Less(low.r + low.g + low.b, 0.2f, "grass on low, flat ground");
            Color top = GroundBlend.At(room, new Vector2(20.5f, 20.5f), Vector3.up, 10f, 10);
            Assert.Greater(top.g, 0.8f, "rock on the highest ground");
            Color steep = GroundBlend.At(room, new Vector2(20.5f, 20.5f), new Vector3(0.8f, 0.6f, 0f), 0f, 10);
            Assert.Greater(steep.g, 0.8f, "rock on a steep face");
            Assert.AreEqual(1f, GroundBlend.Face.g, "a cliff's face is bare rock");
        }

        private GroundCoverProfile Grass()
        {
            var grass = Make<GroundCoverProfile>();
            typeof(GroundCoverProfile).GetField("_tuftsPerTile", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).SetValue(grass, 6f);
            return grass;
        }

        [Test]
        public void GrassGrowsOverTheLandButNotOnPathsOrInBuildings()
        {
            var rule = Make<HighlandStructureRule>();
            for (int seed = 1; seed <= 4; seed++)
            {
                RoomStructure room = Land();
                rule.Apply(room, Stream(seed), new HostedPlace(Make<RoomFunction>(), null));
                room.AssignZones();
                List<GroundCoverPlanner.Tuft> tufts = GroundCoverPlanner.Plan(room, 3f, point => GroundSurface.HeightAt(room, point), Grass(), Stream(seed));
                Assert.Greater(tufts.Count, room.Footprint.Count, $"seed {seed}: grass over much of the land");
                foreach (GroundCoverPlanner.Tuft tuft in tufts)
                {
                    var tile = new Vector2Int(Mathf.FloorToInt(tuft.Position.x / 3f), Mathf.FloorToInt(tuft.Position.z / 3f));
                    Assert.IsFalse(room.Has(tile, RoomTileTags.Walkway | RoomTileTags.Structure), $"seed {seed}: not on a path or rock at {tile}");
                    Assert.IsFalse(room.IsRoofed(tile), $"seed {seed}: not inside a building at {tile}");
                    Vector2 point = new Vector2(tuft.Position.x, tuft.Position.z) / 3f;
                    Assert.AreEqual(GroundSurface.HeightAt(room, point), tuft.Position.y, 1e-4f, $"seed {seed}: on the ground");
                }
            }
        }

        [Test]
        public void OpenFloorCoverGrowsOnFlatFloorAndWallReachKeepsItByTheWalls()
        {
            RoomStructure room = Land();
            GroundCoverProfile cover = Grass();
            SetField(cover, "_ground", GroundCoverGround.OpenFloor);
            List<GroundCoverPlanner.Tuft> anywhere = GroundCoverPlanner.Plan(room, 3f, point => 0f, cover, Stream(4));
            Assert.Greater(anywhere.Count, room.Footprint.Count, "it grows over flat floor");

            SetField(cover, "_wallReach", 2);
            List<GroundCoverPlanner.Tuft> byWalls = GroundCoverPlanner.Plan(room, 3f, point => 0f, cover, Stream(4));
            Assert.Greater(byWalls.Count, 0);
            Assert.Less(byWalls.Count, anywhere.Count, "fewer, only near the walls");
            foreach (GroundCoverPlanner.Tuft tuft in byWalls)
            {
                var tile = new Vector2Int(Mathf.FloorToInt(tuft.Position.x / 3f), Mathf.FloorToInt(tuft.Position.z / 3f));
                Assert.IsTrue(NearWallOrStructure(room, tile, 2), $"{tile} is within two tiles of a wall");
            }
        }

        private static bool NearWallOrStructure(RoomStructure room, Vector2Int tile, int reach)
        {
            for (int x = -reach; x <= reach; x++)
                for (int y = -reach; y <= reach; y++)
                {
                    Vector2Int near = tile + new Vector2Int(x, y);
                    if (!room.Contains(near) || room.Has(near, RoomTileTags.Structure)) return true;
                }
            return false;
        }

        private static void SetField(object target, string field, object value) =>
            target.GetType().GetField(field, System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).SetValue(target, value);

        [Test]
        public void GrassIsTheSameForTheSameSeedAndNoneOnFlatFloor()
        {
            var rule = Make<HighlandStructureRule>();
            RoomStructure room = Land();
            rule.Apply(room, Stream(2), new HostedPlace(Make<RoomFunction>(), null));
            room.AssignZones();
            List<GroundCoverPlanner.Tuft> a = GroundCoverPlanner.Plan(room, 3f, point => GroundSurface.HeightAt(room, point), Grass(), Stream(9));
            List<GroundCoverPlanner.Tuft> b = GroundCoverPlanner.Plan(room, 3f, point => GroundSurface.HeightAt(room, point), Grass(), Stream(9));
            Assert.AreEqual(a.Count, b.Count);
            for (int i = 0; i < a.Count; i++) Assert.AreEqual(a[i].Position, b[i].Position);

            Assert.AreEqual(0, GroundCoverPlanner.Plan(Land(), 3f, point => 0f, Grass(), Stream(9)).Count, "a room without rolling ground grows none");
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
        public void RainCarvesTheGroundWithoutMakingAny()
        {
            const int Size = 24;
            RandomStream Run(out float[] heights)
            {
                heights = new float[Size * Size];
                for (int row = 0; row < Size; row++)
                    for (int column = 0; column < Size; column++)
                        heights[row * Size + column] = row * 0.5f + Mathf.Sin(column * 0.7f) * 0.3f;
                return Stream(4);
            }
            float Total(float[] heights) { float sum = 0f; foreach (float h in heights) sum += h; return sum; }

            RandomStream rain = Run(out float[] carved);
            float before = Total(carved);
            float[] start = (float[])carved.Clone();
            HydraulicErosion.Apply(carved, Size, Size, HydraulicErosion.Settings.Default, rain);
            Assert.LessOrEqual(Total(carved), before + 1e-2f, "ground is moved or carried off, never made");

            float moved = 0f;
            for (int i = 0; i < carved.Length; i++) moved += Mathf.Abs(carved[i] - start[i]);
            Assert.Greater(moved, 1f, "the rain moved ground");

            Run(out float[] again);
            HydraulicErosion.Apply(again, Size, Size, HydraulicErosion.Settings.Default, Stream(4));
            CollectionAssert.AreEqual(carved, again, "the same rain carves the same land");
        }

        [Test]
        public void TheReliefNeverTakesATileOffItsLevel()
        {
            var rule = Make<HighlandStructureRule>();
            bool any = false;
            for (int seed = 1; seed <= 6; seed++)
            {
                RoomStructure room = Land();
                rule.Apply(room, Stream(seed), new HostedPlace(Make<RoomFunction>(), null));
                Assert.IsNotNull(room.Relief, $"seed {seed}: the land has relief");
                Assert.LessOrEqual(room.Relief.Largest, 0.45f + 1e-4f, $"seed {seed}: under half a level");
                any |= room.Relief.Largest > 0.1f;
                foreach (Vector2Int tile in room.Footprint.Tiles)
                {
                    float height = GroundSurface.HeightAt(room, tile + Vector2.one * 0.5f);
                    Assert.AreEqual(room.LevelOf(tile) * RoomElevation.StepHeight, height, 0.4501f, $"seed {seed}: {tile} reads as its own level");
                }
            }
            Assert.IsTrue(any, "the relief shows somewhere");
        }

        [Test]
        public void TheReliefLeavesTheDoorwaysAndThePlaceEven()
        {
            var rule = Make<HighlandStructureRule>();
            var place = Make<RoomFunction>();
            for (int seed = 1; seed <= 6; seed++)
            {
                RoomStructure room = Land();
                rule.Apply(room, Stream(seed), new HostedPlace(place, null));
                foreach (Vector2Int door in Doors)
                    Assert.AreEqual(0f, room.Relief.OffsetAt(door + Vector2.one * 0.5f), 1e-4f, $"seed {seed}: the doorway at {door}");
                room.AssignZones();
                foreach (Vector2Int tile in room.Footprint.Tiles)
                    if (room.IsRoofed(tile))
                        Assert.AreEqual(0f, room.Relief.OffsetAt(tile + Vector2.one * 0.5f), 1e-4f, $"seed {seed}: inside a building at {tile}");
            }
        }

        [Test]
        public void TheShippedHighlandBuildsWalkableLandWithItsPlace()
        {
            var rule = AssetDatabase.LoadAssetAtPath<HighlandStructureRule>("Assets/Project/Data/Level/Structure/BioHighlandsStructureRule.asset");
            Assert.IsNotNull(rule);
            var place = Make<RoomFunction>();
            int hosted = 0, built = 0;
            for (int seed = 1; seed <= 10; seed++)
            {
                RoomStructure room = Land();
                rule.Apply(room, Stream(seed), new HostedPlace(place, null));
                room.AssignZones();
                AssertWalkable(room, $"seed {seed}");
                foreach (StructureSpace space in room.Spaces)
                    if (space.Function == place) hosted++;
                built += room.Partitions.Count > 0 || room.Fixtures.Count > 0 ? 1 : 0;
            }
            // The flow gives one site a building (the stronghold, holding the place); the others are
            // a field, a ruin and a grove (HighlandFlowTests).
            Assert.GreaterOrEqual(hosted, 8, "the stronghold holds the place in nearly every highland");
            Assert.AreEqual(10, built, "every highland has something standing on its sites");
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
