using NUnit.Framework;
using UnityEngine;
using CGD.Core;
using CGD.Level;
using static CGD.Tests.RoomTestKit;

namespace CGD.Tests
{
    // Windows and crawlspaces cut through inner walls (WallGap, WallGapPlanner): what sees
    // through them, what walks through them, and where they are cut.
    public class WallGapTests
    {
        private const int Width = 12, Height = 9, WallX = 6;
        private static readonly Vector2Int WestDoor = new(0, 4);
        private static readonly Vector2Int EastDoor = new(Width - 1, 4);
        // Either side of the wall, in a row the wall runs through.
        private static readonly Vector2Int West = new(WallX - 1, 5), East = new(WallX, 5);

        // A full-height wall down the middle in every row but the bottom one, entered from the west.
        private static RoomStructure Walled(float wallHeight = 0f)
        {
            RoomStructure room = WalledRoom(Width, Height, WallX, wallHeight, WestDoor, EastDoor);
            RoomFlowPlanner.Mark(room, WestDoor);
            return room;
        }

        private static WallGapSettings Settings(float windows, float crawlspaces, int width = 1) =>
            new(windows, new IntRange(width, width), 3, crawlspaces, 4);

        [Test]
        public void AWindowIsSeenThroughStandingAndHiddenUnderCrouched()
        {
            RoomStructure room = Walled();
            Assert.That(room.TryCutGap(West, East, WallGap.Window), Is.True);

            Assert.That(new SightBlocking(room).CanSee(West + Vector2Int.left, East + Vector2Int.right), Is.True);
            Assert.That(new SightBlocking(room, SightBlocking.CrouchingEyeHeight).CanSee(West + Vector2Int.left, East + Vector2Int.right), Is.False);
            Assert.That(new SightBlocking(room).BlocksEdge(West, East), Is.False);
            Assert.That(new SightBlocking(room, SightBlocking.CrouchingEyeHeight).BlocksEdge(West, East), Is.True);
        }

        [Test]
        public void ACrawlspaceIsSeenThroughCrouchedAndNotStanding()
        {
            RoomStructure room = Walled();
            Assert.That(room.TryCutGap(West, East, WallGap.Crawlspace), Is.True);

            Assert.That(new SightBlocking(room, SightBlocking.CrouchingEyeHeight).CanSee(West, East), Is.True);
            Assert.That(new SightBlocking(room).CanSee(West, East), Is.False);
        }

        [Test]
        public void AnOpeningLeavesTheWallAWallToWalk()
        {
            RoomStructure room = Walled();
            Assert.That(room.TryCutGap(West, East, WallGap.Crawlspace), Is.True);

            Assert.That(room.IsPartitioned(West, East), Is.True);
            Assert.That(room.CanStep(West, East), Is.False);
            Assert.That(room.GapOn(West, East), Is.EqualTo(WallGap.Crawlspace));
            Assert.That(room.GapOn(East, West), Is.EqualTo(WallGap.Crawlspace));
            Assert.That(room.Copy().GapOn(West, East), Is.EqualTo(WallGap.Crawlspace));
        }

        [Test]
        public void OnlyATallWallTakesAnOpening()
        {
            Assert.That(Walled(CoverHeights.LowMax).TryCutGap(West, East, WallGap.Window), Is.False, "a low wall");
            Assert.That(Walled(2.2f).TryCutGap(West, East, WallGap.Window), Is.False, "no lintel over a window");
            Assert.That(Walled(2.2f).TryCutGap(West, East, WallGap.Crawlspace), Is.True, "room for a crawlspace's lintel");

            RoomStructure room = Walled();
            Assert.That(room.TryCutGap(new Vector2Int(2, 2), new Vector2Int(3, 2), WallGap.Window), Is.False, "no wall there");
            Assert.That(room.TryCutGap(West, East, WallGap.Window), Is.True);
            Assert.That(room.TryCutGap(West, East, WallGap.Crawlspace), Is.False, "already open");
        }

        [Test]
        public void AWindowShieldsACrouchingBodyAndACrawlspaceDoesNot()
        {
            RoomStructure room = Walled();
            var below = new Vector2Int(WallX - 1, 7);
            Assert.That(room.TryCutGap(West, East, WallGap.Window), Is.True);
            Assert.That(room.TryCutGap(below, below + Vector2Int.right, WallGap.Crawlspace), Is.True);

            Assert.That(RoomCover.Shelters(room, West, East), Is.True);
            Assert.That(RoomCover.Shelters(room, below, below + Vector2Int.right), Is.False);
        }

        [Test]
        public void WindowsAreCutAwayFromTheWallsEndsAndKeptClear()
        {
            for (int seed = 0; seed < Seeds; seed++)
            {
                RoomStructure room = Walled();
                WallGapPlanner.Apply(room, Settings(windows: 1f, crawlspaces: 0f, width: 2), new RandomStream(new Seed((ulong)seed)));

                int windows = 0;
                for (int y = 0; y < Height; y++)
                {
                    var west = new Vector2Int(WallX - 1, y);
                    if (room.GapOn(west, west + Vector2Int.right) != WallGap.Window) continue;
                    windows++;
                    Assert.That(y, Is.InRange(2, Height - 2), $"seed {seed}: a window at the wall's end, row {y}");
                    Assert.That(room.Has(west, RoomTileTags.Access) && room.Has(west + Vector2Int.right, RoomTileTags.Access), Is.True, $"seed {seed}");
                }
                Assert.That(windows, Is.EqualTo(2), $"seed {seed}");
            }
        }

        [Test]
        public void AWindowLooksWhereTheWalkRoundIsLongest()
        {
            // The wall is open only at the bottom: the top rows' two sides are the farthest apart on foot.
            RoomStructure room = Walled();
            WallGapPlanner.Apply(room, Settings(windows: 1f, crawlspaces: 0f), new RandomStream(new Seed(7)));

            var top = new Vector2Int(WallX - 1, Height - 2);
            Assert.That(room.GapOn(top, top + Vector2Int.right), Is.EqualTo(WallGap.Window));
        }

        [Test]
        public void ACrawlspaceGoesWhereItSavesTheLongestWalk()
        {
            RoomStructure room = Walled();
            WallGapPlanner.Apply(room, Settings(windows: 0f, crawlspaces: 1f), new RandomStream(new Seed(3)));

            var top = new Vector2Int(WallX - 1, Height - 1);
            Assert.That(room.GapOn(top, top + Vector2Int.right), Is.EqualTo(WallGap.Crawlspace));
        }

        [Test]
        public void NoCrawlspaceWhereTheWalkRoundIsShort()
        {
            // A short wall stub: walking round it is quicker than any crawl would be worth.
            RoomStructure room = Room(Width, Height, WestDoor, EastDoor);
            Assert.That(room.TryAddPartition(new[] { new PartitionEdge(new Vector2Int(WallX - 1, 6), new Vector2Int(WallX, 6), 0f, dividesZones: false) }), Is.True);
            WallGapPlanner.Apply(room, Settings(windows: 0f, crawlspaces: 1f), new RandomStream(new Seed(3)));

            Assert.That(room.GapOn(new Vector2Int(WallX - 1, 6), new Vector2Int(WallX, 6)), Is.EqualTo(WallGap.None));
        }

        [Test]
        public void TheSneakRouteCrawlsThroughACrawlspace()
        {
            // Grass everywhere, so every way is hidden and the shortest is the route.
            RoomStructure room = Walled();
            var grass = new System.Collections.Generic.HashSet<Vector2Int>(room.Footprint.Tiles);
            var crawl = new Vector2Int(WallX - 1, 4);
            int before = RoomStealthRoute.Find(room, grass).Path.Count;
            Assert.That(room.TryCutGap(crawl, crawl + Vector2Int.right, WallGap.Crawlspace), Is.True);

            RoomStealthRoute route = RoomStealthRoute.Find(room, grass);
            Assert.That(route.Path.Count, Is.LessThan(before));
            Assert.That(new System.Collections.Generic.List<Vector2Int>(route.Path).Contains(crawl), Is.True);
        }
    }
}
