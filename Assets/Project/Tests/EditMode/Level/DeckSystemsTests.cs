using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using CGD.Core;
using CGD.Director;
using CGD.Enemies;
using CGD.Level;
using CGD.Map;

namespace CGD.Tests
{
    // What reads the level by position on a level of stacked decks: home zones keep to their
    // deck's storey, the director's route picks floor on the deck of the room it picks, and the
    // culling portals see from a stairwell into the rooms at both its ends.
    public class DeckSystemsTests
    {
        private const string SettingsPath = "Assets/Project/Data/Level/DefaultLevelBuildSettings.asset";

        private static LevelLayout TwoDecks(out MapGraph graph, out MapNode a, out MapNode b)
        {
            var asset = AssetDatabase.LoadAssetAtPath<LevelBuildSettings>(SettingsPath);
            Assert.IsNotNull(asset, $"Missing {SettingsPath}");
            // Every link between decks a stairwell: what these tests read the level through.
            LevelBuildSettings settings = RoomTestKit.WithThroughHallChance(asset, 0f);
            graph = new MapGraph();
            MapNode start = graph.AddNode(MapNodeType.Start, new Vector2(0f, 0f));
            a = graph.AddNode(MapNodeType.Combat, new Vector2(100f, 0f));
            b = graph.AddNode(MapNodeType.Combat, new Vector2(200f, 0f));
            MapNode exit = graph.AddNode(MapNodeType.Exit, new Vector2(300f, 0f));
            graph.Connect(start.Id, a.Id);
            graph.Connect(a.Id, b.Id);
            graph.Connect(b.Id, exit.Id);
            b.Deck = exit.Deck = 1;
            LevelLayout layout = new LevelLayoutBuilder(settings).Build(graph, new Vector2(100f, 100f), new Seed(1UL));
            Object.DestroyImmediate(settings);
            Assert.AreEqual(1, layout.Stairwells.Count, string.Join("; ", layout.Warnings));
            return layout;
        }

        [Test]
        public void AHomeZoneOnADeckLeavesOutTheStoreyAboveIt()
        {
            var space = new GameObject("Space");
            try
            {
                var area = new Rect(0f, 0f, 10f, 10f);
                var onDeck = new HomeZone(new[] { area }, space.transform, new[] { new Vector2(-2f, 6f) });
                var anyHeight = new HomeZone(new[] { area }, space.transform);

                Assert.IsTrue(onDeck.Contains(new Vector3(5f, 0f, 5f)));
                Assert.IsFalse(onDeck.Contains(new Vector3(5f, 8f, 5f)), "the room over it isn't home");
                Assert.IsTrue(anyHeight.Contains(new Vector3(5f, 8f, 5f)), "without storeys a zone is flat, as it always was");
                Assert.AreEqual(6f, onDeck.Clamp(new Vector3(5f, 8f, 5f), 0f).y, 1e-4f, "clamped back down into its storey");
            }
            finally
            {
                Object.DestroyImmediate(space);
            }
        }

        [Test]
        public void TheRouteAheadPicksFloorOnTheDeckOfItsRoom()
        {
            LevelLayout layout = TwoDecks(out MapGraph graph, out MapNode a, out _);
            var level = new GameObject("Level");
            try
            {
                var route = new LevelRoute(layout, graph, level.transform);
                Vector3 inA = layout.RoomCenterLocal(layout.Rooms[a.Id]) + Vector3.up;
                for (int seed = 1; seed <= 6; seed++)
                {
                    Assert.IsTrue(route.TryPick(inA, RouteSide.Ahead, 1, new RandomStream(new Seed((ulong)seed)), out Vector3 point), $"seed {seed}");
                    Assert.GreaterOrEqual(point.y, layout.DeckHeight - 1f, $"seed {seed}: the next room is on deck 1");
                }
            }
            finally
            {
                Object.DestroyImmediate(level);
            }
        }

        [Test]
        public void FromAStairwellBothItsRoomsMayBeSeen()
        {
            LevelLayout layout = TwoDecks(out _, out MapNode a, out MapNode b);
            LevelStairwell stairwell = layout.Stairwells[0];
            var portals = new RoomPortals(layout);
            var visible = new HashSet<int>();
            Vector2 centre = stairwell.Shaft.center * layout.TileSize;

            foreach (float height in new[] { 1f, layout.DeckHeight + 1f })
            {
                Assert.IsTrue(portals.TryVisible(new Vector3(centre.x, height, centre.y), _ => false, 2, visible), $"at {height} m");
                Assert.IsTrue(visible.Contains(a.Id) && visible.Contains(b.Id), $"at {height} m: both rooms of the stairwell");
            }
        }
    }
}
