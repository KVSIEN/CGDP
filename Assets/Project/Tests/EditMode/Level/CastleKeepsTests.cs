using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using CGD.Level;
using CGD.Map;

namespace CGD.Tests
{
    // A room standing over an outdoor room of a world that builds keeps (BIO's highlands) stands on a
    // keep cut out of that room's floor (CastleKeeps), walled by its stone alone (LevelWallPlan).
    public class CastleKeepsTests
    {
        private const string SettingsPath = "Assets/Project/Data/Level/DefaultLevelBuildSettings.asset";
        private readonly List<Object> _made = new();
        private static readonly Dictionary<MapConnection, DirectLink> NoLinks = new();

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

        private WorldForm World(bool keeps)
        {
            var form = ScriptableObject.CreateInstance<WorldForm>();
            var outside = ScriptableObject.CreateInstance<CaveStructureRule>();
            _made.Add(form);
            _made.Add(outside);
            Set(form, "_outside", outside);
            Set(form, "_keepsUnderRooms", keeps);
            return form;
        }

        // An outdoor room of `form` on deck 0 over `ground`, and an interior on deck 1 over `upper`.
        private static (LevelLayout layout, LevelRoom lower, LevelRoom upper) Stacked(WorldForm form, RectInt ground, RectInt upper, int chamfer = 0)
        {
            var graph = new MapGraph();
            var layout = new LevelLayout(3f, 8f);
            LevelRoom lowRoom = Add(layout, graph, 0, ground, form, chamfer);
            LevelRoom highRoom = Add(layout, graph, 1, upper);
            return (layout, lowRoom, highRoom);
        }

        // A room on `deck` over `area`: outdoors in `form` when one is given.
        private static LevelRoom Add(LevelLayout layout, MapGraph graph, int deck, RectInt area, WorldForm form = null, int chamfer = 0)
        {
            MapNode node = graph.AddNode(MapNodeType.Combat, Vector2.zero);
            node.Deck = deck;
            var room = new LevelRoom(node, RoomFootprint.Rectangle(area), null, 4f, chamfer: chamfer, form: form, outdoors: form != null);
            layout.AddRoom(room);
            return room;
        }

        [Test]
        public void ARoomOverTheHighlandsStandsOnAKeepCutFromThem()
        {
            var under = new RectInt(6, 6, 6, 5);
            (LevelLayout layout, LevelRoom lower, LevelRoom upper) = Stacked(World(keeps: true), new RectInt(0, 0, 20, 18), under);
            int before = lower.Footprint.Count;

            CastleKeeps.Plan(layout, NoLinks, curveSmoothing: 0);

            Assert.AreEqual(1, layout.Keeps.Count, string.Join("; ", layout.Warnings));
            LevelKeep keep = layout.Keeps[0];
            Assert.AreSame(lower, keep.Lower);
            Assert.AreSame(upper, keep.Upper);
            Assert.AreEqual(under.width * under.height, keep.Tiles.Count, "every tile under the room");
            Assert.AreEqual(before - keep.Tiles.Count, lower.Footprint.Count);
            foreach (Vector2Int tile in under.allPositionsWithin)
            {
                Assert.IsFalse(lower.Footprint.Contains(tile) || layout.IsWalkable(0, tile), $"{tile} is cut from the ground");
                Assert.AreSame(keep, layout.KeepAt(0, tile));
                Assert.AreSame(upper, layout.RoomAt(1, tile), $"{tile}: the room above keeps its floor");
            }
            Assert.IsNull(layout.KeepAt(1, under.min), "the keep stands on the lower deck");
        }

        [Test]
        public void AWorldThatBuildsNoKeepsLeavesTheRoomOverItsGround()
        {
            (LevelLayout layout, LevelRoom lower, _) = Stacked(World(keeps: false), new RectInt(0, 0, 20, 18), new RectInt(6, 6, 6, 5));
            int before = lower.Footprint.Count;

            CastleKeeps.Plan(layout, NoLinks, curveSmoothing: 0);

            Assert.AreEqual(0, layout.Keeps.Count);
            Assert.AreEqual(before, lower.Footprint.Count);
        }

        [Test]
        public void AKeepIsAHoleInTheGroundNeverAtItsEdge()
        {
            // The room above reaches out past the ground's west wall.
            (LevelLayout layout, LevelRoom lower, _) = Stacked(World(keeps: true), new RectInt(0, 0, 20, 18), new RectInt(-3, 6, 8, 5));

            CastleKeeps.Plan(layout, NoLinks, curveSmoothing: 0);

            Assert.AreEqual(1, layout.Keeps.Count);
            foreach (Vector2Int tile in layout.Keeps[0].Tiles)
                Assert.IsTrue(tile.x >= 1, $"{tile}: the ground's edge stays floor");
            Assert.IsTrue(lower.Footprint.Contains(new Vector2Int(0, 8)));
            Assert.AreEqual(4 * 5, layout.Keeps[0].Tiles.Count);
        }

        [Test]
        public void AKeepThatWouldTakeMostOfTheGroundIsNotCut()
        {
            // The room above covers the whole of the ground.
            (LevelLayout layout, LevelRoom lower, _) = Stacked(World(keeps: true), new RectInt(0, 0, 20, 18), new RectInt(-2, -2, 24, 22));
            int before = lower.Footprint.Count;

            CastleKeeps.Plan(layout, NoLinks, curveSmoothing: 0);

            Assert.AreEqual(0, layout.Keeps.Count);
            Assert.AreEqual(before, lower.Footprint.Count);
            Assert.IsNotEmpty(layout.Warnings, "the room left hanging is said");
        }

        [Test]
        public void TheGroundNearAnotherRoomOfItsDeckIsKept()
        {
            var graph = new MapGraph();
            var layout = new LevelLayout(3f, 8f);
            LevelRoom lower = Add(layout, graph, 0, new RectInt(0, 0, 20, 18), World(keeps: true));
            Add(layout, graph, 0, new RectInt(20, 0, 6, 18));
            // The room above reaches to the ground's edge beside the neighbour.
            Add(layout, graph, 1, new RectInt(10, 6, 10, 5));

            CastleKeeps.Plan(layout, NoLinks, curveSmoothing: 0);

            Assert.AreEqual(1, layout.Keeps.Count);
            foreach (Vector2Int tile in layout.Keeps[0].Tiles) Assert.Less(tile.x, 18, $"{tile} is two tiles clear of the neighbour");
            Assert.IsTrue(lower.Footprint.Contains(new Vector2Int(19, 8)), "the ground beside the neighbour stays");
        }

        // Walled on its tile edges or along an outline cut at the corners.
        [Test]
        public void NoWallStandsAgainstAKeep([Values(0, 1)] int chamfer)
        {
            var settings = AssetDatabase.LoadAssetAtPath<LevelBuildSettings>(SettingsPath);
            Assert.IsNotNull(settings, $"Missing {SettingsPath}");
            var under = new RectInt(6, 6, 6, 5);
            (LevelLayout layout, LevelRoom lower, _) = Stacked(World(keeps: true), new RectInt(0, 0, 20, 18), under, chamfer);
            CastleKeeps.Plan(layout, NoLinks, curveSmoothing: 0);
            Assert.AreEqual(1, layout.Keeps.Count);
            if (chamfer > 0) lower.AttachOutline(RoomOutline.Plan(lower.Footprint, (_, _) => false, chamfer));

            LevelWallPlan plan = LevelWallPlan.Create(layout.ViewOf(0), settings);

            Assert.IsNotEmpty(plan.Segments, "the ground's outer walls stand");
            foreach (LevelWallPlan.Segment segment in plan.Segments)
            {
                Vector2 middle = (segment.From + segment.To) * 0.5f;
                bool onKeep = middle.x >= under.xMin && middle.x <= under.xMax && middle.y >= under.yMin && middle.y <= under.yMax;
                Assert.IsFalse(onKeep, $"a wall from {segment.From} to {segment.To} stands against the keep");
            }
        }
    }
}
