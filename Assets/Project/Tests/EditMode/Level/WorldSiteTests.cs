using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using CGD.Core;
using CGD.Level;
using static CGD.Tests.RoomTestKit;

namespace CGD.Tests
{
    // Sites from every world's builder (WorldSite, SiteSlot) and what a world builds on them
    // (FeatureSet): a town's empty lots, alleys and streets, a shrine's gate path, the open ground
    // any world leaves (OpenGround, OpenGroundStructureRule), each built on from a stream of its own.
    public class WorldSiteTests
    {
        private readonly List<Object> _made = new();

        [TearDown]
        public void DestroyMade()
        {
            foreach (Object made in _made) Object.DestroyImmediate(made);
            _made.Clear();
        }

        // A feature that notes every site it is offered and builds nothing (or claims it did).
        private sealed class Recorder : WorldFeature
        {
            public readonly List<WorldSite> Offered = new();
            public bool Claims;

            public override bool TryBuild(WorldSite site, HostedPlace? place, RandomStream random)
            {
                Offered.Add(site);
                return Claims;
            }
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

        private FeatureSet Set(params SlotFeatures[] slots)
        {
            var set = Make<FeatureSet>();
            Set(set, "_slots", slots);
            return set;
        }

        private static SlotFeatures Slot(SiteSlot slot, WorldFeature feature, float openWeight = 0f, int most = 0) =>
            new() { Slot = slot, Features = new[] { new FeatureChoice { Feature = feature, Weight = 1f } }, OpenWeight = openWeight, MostPerRoom = most };

        // Streets of one-room houses on 6–8 tile lots.
        private TownStructureRule Town(float emptyLotChance, int alleyTiles, FeatureSet features)
        {
            var spec = new BuildingSpaceSpec();
            Set(spec, "_name", "Room");
            Set(spec, "_function", Make<RoomFunction>());
            Set(spec, "_count", new IntRange(1, 1));
            Set(spec, "_width", new IntRange(2, 3));
            Set(spec, "_fills", true);
            var plan = Make<BuildingPlan>();
            Set(plan, "_spaces", new[] { spec });
            var lot = new TownLot();
            Set(lot, "_plan", plan);
            Set(lot, "_weight", 1f);

            var rule = Make<TownStructureRule>();
            Set(rule, "_lots", new[] { lot });
            Set(rule, "_lotSize", new IntRange(6, 8));
            Set(rule, "_emptyLotChance", emptyLotChance);
            Set(rule, "_alleyTiles", alleyTiles);
            Set(rule, "_alleyChance", 0.5f);
            Set(rule, "_features", features);
            return rule;
        }

        [Test]
        public void ASetPicksItsSlotsFeaturesByWeightOrLeavesTheSiteOpen()
        {
            var ruins = Make<RuinsFeature>();
            FeatureSet always = Set(Slot(SiteSlot.Gap, ruins));
            FeatureSet rarely = Set(Slot(SiteSlot.Gap, ruins, openWeight: 99f));
            Assert.IsTrue(always.Builds(SiteSlot.Gap));
            Assert.IsFalse(always.Builds(SiteSlot.Alley), "a slot not listed builds nothing");

            int picked = 0;
            for (int seed = 1; seed <= 50; seed++)
            {
                Assert.AreSame(ruins, always.Pick(SiteSlot.Gap, Stream(seed)), $"seed {seed}");
                Assert.IsNull(always.Pick(SiteSlot.Lane, Stream(seed)), $"seed {seed}: nothing for an unlisted slot");
                if (rarely.Pick(SiteSlot.Gap, Stream(seed)) != null) picked++;
            }
            Assert.Less(picked, 5, "a heavy open weight leaves most sites as they are");
        }

        [Test]
        public void AmongHostsOnlyTheFeaturesThatCanHostArePicked()
        {
            var ruins = Make<RuinsFeature>();
            var cottage = Make<BuildingFeature>();
            var plot = new SlotFeatures
            {
                Slot = SiteSlot.Plot, OpenWeight = 5f,
                Features = new[] { new FeatureChoice { Feature = ruins, Weight = 5f }, new FeatureChoice { Feature = cottage, Weight = 1f } },
            };
            FeatureSet set = Set(plot);
            for (int seed = 1; seed <= 20; seed++)
                Assert.AreSame(cottage, set.Pick(SiteSlot.Plot, Stream(seed), hostsOnly: true), $"seed {seed}");
        }

        [Test]
        public void ARoomBuildsNoMoreOfASlotThanItTakes()
        {
            var gaps = Make<Recorder>();
            gaps.Claims = true;
            var lanes = Make<Recorder>();
            lanes.Claims = true;
            FeatureSet set = Set(Slot(SiteSlot.Gap, gaps, most: 2), Slot(SiteSlot.Lane, lanes));

            RoomStructure room = Room(20, 20, new Vector2Int(0, 10));
            var built = new List<RectInt>();
            var sites = new List<WorldSite>();
            for (int i = 0; i < 4; i++)
            {
                sites.Add(WorldSite.Area(room, SiteSlot.Gap, new RectInt(i * 4, 2, 3, 3), Vector2.zero, built));
                sites.Add(WorldSite.Area(room, SiteSlot.Lane, new RectInt(i * 4, 8, 3, 1), Vector2.zero, built));
            }

            Assert.AreEqual(6, set.BuildOn(sites, Stream(1)));
            Assert.AreEqual(2, gaps.Offered.Count, "two gaps, then no more");
            Assert.AreEqual(4, lanes.Offered.Count, "every lane");
        }

        [Test]
        public void AnAreaSitesSpotsStayInsideIt()
        {
            RoomStructure room = Room(20, 20, new Vector2Int(0, 10));
            var area = new RectInt(3, 4, 3, 7);
            WorldSite site = WorldSite.Area(room, SiteSlot.Gap, area, Vector2.zero, new List<RectInt>());
            Assert.AreEqual(new Vector2Int(4, 7), site.Centre);
            Assert.AreEqual(SiteSlot.Gap, site.Slot);

            List<RectInt> spots = site.SpotsFor(new Vector2Int(2, 3));
            Assert.IsNotEmpty(spots);
            foreach (RectInt spot in spots)
                Assert.IsTrue(area.Contains(spot.min) && area.Contains(spot.max - Vector2Int.one), $"{spot} inside {area}");
            Assert.IsEmpty(site.SpotsFor(new Vector2Int(4, 4)), "too wide either way round");
        }

        [Test]
        public void TheTownHandsOutItsEmptyLotsAlleysAndStreets()
        {
            var recorder = Make<Recorder>();
            FeatureSet set = Set(Slot(SiteSlot.Gap, recorder), Slot(SiteSlot.Alley, recorder), Slot(SiteSlot.Lane, recorder));
            TownStructureRule town = Town(emptyLotChance: 0.4f, alleyTiles: 1, set);

            var seen = new HashSet<SiteSlot>();
            for (int seed = 1; seed <= 10; seed++)
            {
                recorder.Offered.Clear();
                RoomStructure room = Room(40, 40, new Vector2Int(0, 20));
                town.Apply(room, Stream(seed));
                foreach (WorldSite site in recorder.Offered)
                {
                    seen.Add(site.Slot);
                    if (site.Slot == SiteSlot.Gap)
                    {
                        foreach (Vector2Int tile in site.Bounds.allPositionsWithin)
                            Assert.IsFalse(room.Has(tile, RoomTileTags.Structure), $"seed {seed}: an empty lot has nothing built on it");
                        continue;
                    }

                    int across = Mathf.Min(site.Bounds.width, site.Bounds.height);
                    Assert.AreEqual(site.Slot == SiteSlot.Alley ? 1 : 2, across, $"seed {seed}: an alley's width or a street's");
                    Assert.AreEqual(Mathf.Max(site.Bounds.width, site.Bounds.height), site.Path.Count, $"seed {seed}: the path runs its length");
                    for (int i = 0; i < site.Path.Count; i++)
                    {
                        Assert.IsTrue(site.Bounds.Contains(site.Path[i]), $"seed {seed}: the path is in the way");
                        if (i > 0) Assert.AreEqual(1, (site.Path[i] - site.Path[i - 1]).sqrMagnitude, $"seed {seed}: the path goes a tile at a time");
                    }
                }
            }
            CollectionAssert.IsSupersetOf(seen, new[] { SiteSlot.Gap, SiteSlot.Alley, SiteSlot.Lane });
        }

        [Test]
        public void TheGroundPastTheLastLotsIsHandedOutAsEmptyLotsAcrossAStreet()
        {
            // 24 × 24 with a 2-tile margin, 6-tile lots and 2-tile streets: lots at 2 and 10 each
            // way, a street at 16–17, then 4 tiles too narrow for a lot before the margin.
            var recorder = Make<Recorder>();
            TownStructureRule town = Town(emptyLotChance: 0f, alleyTiles: 0, Set(Slot(SiteSlot.Gap, recorder), Slot(SiteSlot.Lane, recorder)));
            Set(town, "_lotSize", new IntRange(6, 6));

            RoomStructure room = Room(24, 24, new Vector2Int(0, 1));
            town.Apply(room, Stream(1));
            room.AssignZones();

            var strips = recorder.Offered.FindAll(site => site.Slot == SiteSlot.Gap);
            Assert.IsNotEmpty(strips, "the leftover is open ground for the features");
            foreach (WorldSite strip in strips)
            {
                Assert.IsTrue(strip.Bounds.xMin == 18 && strip.Bounds.width == 4 || strip.Bounds.yMin == 18 && strip.Bounds.height == 4,
                              $"{strip.Bounds} lies past the last lots, short of the margin");
                foreach (Vector2Int tile in strip.Bounds.allPositionsWithin)
                    Assert.IsFalse(room.Has(tile, RoomTileTags.Structure) || room.IsRoofed(tile), $"nothing built at {tile}");
            }
            Assert.IsTrue(recorder.Offered.Exists(site => site.Slot == SiteSlot.Lane && (site.Bounds.xMin == 16 || site.Bounds.yMin == 16)),
                          "the street in front of the strip is a way like any other");
        }

        [Test]
        public void TheTownHandsOutEachBuildingsFrontWithItsDoorAlongIt()
        {
            var recorder = Make<Recorder>();
            TownStructureRule town = Town(emptyLotChance: 0f, alleyTiles: 0, Set(Slot(SiteSlot.Frontage, recorder)));

            for (int seed = 1; seed <= 10; seed++)
            {
                recorder.Offered.Clear();
                RoomStructure room = Room(40, 40, new Vector2Int(0, 20));
                town.Apply(room, Stream(seed));
                Assert.IsNotEmpty(recorder.Offered, $"seed {seed}: the buildings' fronts are handed out");
                foreach (WorldSite site in recorder.Offered)
                {
                    Assert.AreEqual(SiteSlot.Frontage, site.Slot);
                    Vector2Int along = site.Path[1] - site.Path[0];
                    var across = new Vector2Int(along.y, along.x);
                    // The front wall runs along one side of the line, all of it but the front door.
                    int walled = Walled(room, site.Path, across), otherSide = Walled(room, site.Path, -across);
                    int wall = Mathf.Max(walled, otherSide);
                    Assert.AreEqual(site.Path.Count - 1, wall, $"seed {seed}: a wall all along the front at {site.Path[0]}, but its door");
                }
            }
        }

        [Test]
        public void TheFrontagesLayerHandsOutEachPavilionsFrontWithItsDoorAlongIt()
        {
            var recorder = Make<Recorder>();
            var pavilions = Make<PavilionStructureRule>();
            Set(pavilions, "_kinds", new[] { new PavilionKind { Function = Make<RoomFunction>(), Name = "Shop", MinSize = new Vector2Int(3, 3), MaxSize = new Vector2Int(4, 4) } });
            Set(pavilions, "_count", new IntRange(2, 3));
            Set(pavilions, "_tilesEach", 40);
            Set(pavilions, "_wallHeight", 3f);
            var frontages = Make<FrontagesStructureRule>();
            Set(frontages, "_features", Set(Slot(SiteSlot.Frontage, recorder)));

            for (int seed = 1; seed <= 10; seed++)
            {
                recorder.Offered.Clear();
                RoomStructure room = Room(24, 24, new Vector2Int(0, 12));
                pavilions.Apply(room, Stream(seed));
                frontages.Apply(room, Stream(seed));
                int annexes = 0;
                foreach (StructureSpace space in room.Spaces)
                    if (space.Annex) annexes++;
                Assert.Greater(annexes, 0, $"seed {seed}: pavilions stand");
                Assert.AreEqual(annexes, recorder.Offered.Count, $"seed {seed}: each pavilion's front is handed out");
                foreach (WorldSite site in recorder.Offered)
                {
                    Assert.AreEqual(SiteSlot.Frontage, site.Slot);
                    Vector2Int along = site.Path[1] - site.Path[0];
                    var across = new Vector2Int(along.y, along.x);
                    int wall = Mathf.Max(Walled(room, site.Path, across), Walled(room, site.Path, -across));
                    Assert.AreEqual(site.Path.Count - 1, wall, $"seed {seed}: a wall all along the front at {site.Path[0]}, but its door");
                }
            }
        }

        private static int Walled(RoomStructure room, IReadOnlyList<Vector2Int> line, Vector2Int side)
        {
            int walled = 0;
            foreach (Vector2Int tile in line)
                if (room.IsPartitioned(tile, tile + side)) walled++;
            return walled;
        }

        [Test]
        public void FeaturesLeaveTheTownsBuildingsAsTheyWere()
        {
            FeatureSet set = Set(Slot(SiteSlot.Gap, Make<RuinsFeature>()));
            for (int seed = 1; seed <= 8; seed++)
            {
                RoomStructure bare = Room(40, 40, new Vector2Int(0, 20));
                Town(0.4f, 1, null).Apply(bare, Stream(seed));
                RoomStructure ruined = Room(40, 40, new Vector2Int(0, 20));
                Town(0.4f, 1, set).Apply(ruined, Stream(seed));

                Assert.AreEqual(bare.Spaces.Count, ruined.Spaces.Count, $"seed {seed}");
                for (int i = 0; i < bare.Spaces.Count; i++)
                {
                    Assert.AreEqual(bare.Spaces[i].Tile, ruined.Spaces[i].Tile, $"seed {seed}: room {i} where it was");
                    Assert.AreEqual(bare.Spaces[i].Name, ruined.Spaces[i].Name, $"seed {seed}: room {i} as it was");
                }
                Assert.GreaterOrEqual(ruined.Partitions.Count, bare.Partitions.Count, $"seed {seed}: ruins on the empty lots besides");
            }
        }

        [Test]
        public void TheShrineHandsOutItsGatePathAsALane()
        {
            var recorder = Make<Recorder>();
            var rule = Make<TerracedGroundsStructureRule>();
            Set(rule, "_features", Set(Slot(SiteSlot.Lane, recorder)));

            var doors = new[] { new Vector2Int(0, 12) };
            RoomStructure grounds = Room(24, 24, doors);
            rule.Apply(grounds, Stream(3), new HostedPlace(Make<RoomFunction>(), null));

            Assert.AreEqual(1, recorder.Offered.Count, "one gate path");
            WorldSite path = recorder.Offered[0];
            Assert.AreEqual(SiteSlot.Lane, path.Slot);
            Assert.AreEqual(doors[0], path.Path[0], "from the way in");
            Assert.Greater(path.Path.Count, 5, "up to the hall");
            foreach (Vector2Int tile in path.Path) Assert.IsTrue(grounds.Has(tile, RoomTileTags.Walkway), "along the kept-clear path");
        }

        [Test]
        public void OpenGroundIsWideFreeAndApart()
        {
            RoomStructure room = Room(24, 18, new Vector2Int(0, 9));
            var sites = new List<WorldSite>(OpenGround.Sites(room, SiteSlot.Chamber, 1, 3));
            Assert.Greater(sites.Count, 2);

            var squares = new List<RectInt>();
            foreach (WorldSite site in sites)
            {
                Assert.AreEqual(SiteSlot.Chamber, site.Slot);
                foreach (Vector2Int tile in site.Bounds.allPositionsWithin)
                {
                    Assert.IsTrue(room.IsFree(tile), "free floor");
                    Assert.IsFalse(room.Has(tile, WorldSite.KeepOut | RoomTileTags.Walkway), "off the routes and the doorway's front");
                }
                foreach (RectInt other in squares)
                    Assert.IsFalse(new RectInt(other.x - 1, other.y - 1, other.width + 2, other.height + 2).Overlaps(site.Bounds), "a tile apart");
                squares.Add(site.Bounds);
            }
            for (int i = 1; i < sites.Count; i++)
                Assert.LessOrEqual(sites[i].Bounds.width, sites[i - 1].Bounds.width, "widest first");

            var again = new List<WorldSite>(OpenGround.Sites(room, SiteSlot.Chamber, 1, 3));
            Assert.AreEqual(sites.Count, again.Count);
            for (int i = 0; i < sites.Count; i++) Assert.AreEqual(sites[i].Bounds, again[i].Bounds, "the same room, the same ground");
        }

        [Test]
        public void OpenGroundStripsAreLongNarrowAndNearestTheMiddleFirst()
        {
            // A room cut down the middle by a wall, the doorway in the west half: a lane each side.
            RoomStructure room = WalledRoom(30, 10, 15, 3f, new Vector2Int(0, 5));
            var strips = new List<WorldSite>(OpenGround.Strips(room, SiteSlot.Lane, 2, 5, 8));
            Assert.Greater(strips.Count, 2);

            var taken = new List<RectInt>();
            foreach (WorldSite strip in strips)
            {
                bool alongX = strip.Bounds.width > strip.Bounds.height;
                Assert.AreEqual(2, alongX ? strip.Bounds.height : strip.Bounds.width, "two tiles across");
                Assert.AreEqual(alongX ? strip.Bounds.width : strip.Bounds.height, strip.Path.Count, "a path down its length");
                int level = room.LevelOf(strip.Bounds.min);
                foreach (Vector2Int tile in strip.Bounds.allPositionsWithin)
                    Assert.IsTrue(room.IsFree(tile) && !room.Has(tile, WorldSite.KeepOut | RoomTileTags.Walkway) && room.LevelOf(tile) == level, "open floor of one level");
                for (int i = 1; i < strip.Path.Count; i++)
                    Assert.AreEqual(1, (strip.Path[i] - strip.Path[i - 1]).sqrMagnitude, "the path runs tile by tile");
                foreach (RectInt other in taken)
                    Assert.IsFalse(new RectInt(other.x - 1, other.y - 1, other.width + 2, other.height + 2).Overlaps(strip.Bounds), "a tile apart");
                taken.Add(strip.Bounds);
            }
            Assert.AreEqual(8, Mathf.Max(strips[0].Bounds.width, strips[0].Bounds.height), "the longest first");
            float first = (strips[0].Bounds.center - room.Footprint.Bounds.center).sqrMagnitude;
            for (int i = 1; i < strips.Count && Mathf.Max(strips[i].Bounds.width, strips[i].Bounds.height) == 8; i++)
                Assert.LessOrEqual(first, (strips[i].Bounds.center - room.Footprint.Bounds.center).sqrMagnitude, "nearest the middle among equals");
        }

        [Test]
        public void AnOpenGroundLayerStopsLookingOnceItsSlotIsFull()
        {
            var recorder = Make<Recorder>();
            recorder.Claims = true;
            FeatureSet set = Set(Slot(SiteSlot.Gap, recorder, most: 2));
            RoomStructure room = Room(30, 24, new Vector2Int(0, 12));
            Assert.Greater(new List<WorldSite>(OpenGround.Sites(room, SiteSlot.Gap, 1, 2)).Count, 4, "more open ground than it takes");

            Assert.AreEqual(2, set.BuildOn(SiteSlot.Gap, OpenGround.Sites(room, SiteSlot.Gap, 1, 2), Stream(1)));
            Assert.AreEqual(2, recorder.Offered.Count, "offered no site past its most");
        }

        [Test]
        public void EveryFeatureASiteTriesIsNotedOnTheRoom()
        {
            var stands = Make<Recorder>();
            stands.Claims = true;
            var fails = Make<Recorder>();
            RoomStructure room = Room(30, 24, new Vector2Int(0, 12));
            var sites = new List<WorldSite>(OpenGround.Sites(room, SiteSlot.Gap, 1, 2));

            Assert.IsTrue(sites[0].TryBuild(stands, null, Stream(1)));
            Assert.IsFalse(sites[1].TryBuild(fails, null, Stream(1)));
            Assert.AreEqual(2, room.Features.Count);
            Assert.AreSame(stands, room.Features[0].Feature);
            Assert.IsTrue(room.Features[0].Stood);
            Assert.AreEqual(SiteSlot.Gap, room.Features[0].Slot);
            Assert.IsFalse(room.Features[1].Stood, "a feature that didn't fit is noted too");

            FeatureSet set = Set(Slot(SiteSlot.Gap, stands, most: 1));
            set.BuildOn(SiteSlot.Gap, OpenGround.Sites(room, SiteSlot.Gap, 1, 2), Stream(2));
            Assert.AreEqual(3, room.Features.Count, "the set's pick noted as well");
            Assert.AreEqual(1, room.Copy().Features.Count - 2, "a copy keeps the record");
        }

        [Test]
        public void TheOpenGroundRuleBuildsFromItsOwnStream()
        {
            var rule = Make<OpenGroundStructureRule>();
            RoomStructure bare = Room(24, 18, new Vector2Int(0, 9));
            rule.Apply(bare, Stream(5));
            Assert.AreEqual(0, bare.Partitions.Count, "no set, nothing built");

            Set(rule, "_features", Set(Slot(SiteSlot.Gap, Make<RuinsFeature>())));
            RoomStructure room = Room(24, 18, new Vector2Int(0, 9));
            RandomStream random = Stream(5);
            rule.Apply(room, random);
            Assert.Greater(room.Partitions.Count, 0, "ruins on the open ground");
            Assert.AreEqual(Stream(5).NextULong(), random.NextULong(), "the room's own stream untouched");
            Assert.IsTrue(room.StaysConnected(System.Array.Empty<Vector2Int>()), "the room stays whole");
        }

        [Test]
        public void TheWaysInAreEachDoorwaysWalkwayToTheCentre()
        {
            var recorder = Make<Recorder>();
            var rule = Make<WaysInStructureRule>();
            Set(rule, "_features", Set(Slot(SiteSlot.WayIn, recorder)));
            Vector2Int[] doors = { new(0, 6), new(19, 3) };
            RoomStructure room = Room(20, 12, doors);
            RandomStream random = Stream(4);

            rule.Apply(room, random);
            Assert.AreEqual(2, recorder.Offered.Count, "one way in a doorway");
            foreach (WorldSite site in recorder.Offered)
            {
                Assert.AreEqual(SiteSlot.WayIn, site.Slot);
                Assert.Contains(site.Path[0], doors, "from the doorway");
                Assert.IsTrue(room.Has(site.Path[site.Path.Count - 1], RoomTileTags.Centre), "to the centre");
                for (int i = 0; i < site.Path.Count; i++)
                {
                    Assert.IsTrue(room.Has(site.Path[i], RoomTileTags.Walkway), $"along the walkway at {site.Path[i]}");
                    Assert.IsTrue(site.Bounds.Contains(site.Path[i]));
                    if (i > 0) Assert.AreEqual(1, Mathf.Abs(site.Path[i].x - site.Path[i - 1].x) + Mathf.Abs(site.Path[i].y - site.Path[i - 1].y), "tile by tile");
                }
            }
            Assert.AreEqual(Stream(4).NextULong(), random.NextULong(), "the room's own stream untouched");
        }
    }
}
