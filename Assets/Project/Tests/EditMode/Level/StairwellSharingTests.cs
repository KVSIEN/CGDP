using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using CGD.Core;
using CGD.Level;
using CGD.Map;

namespace CGD.Tests
{
    // Links between the same two decks share one stairwell where it is near (DeckLinkBuilder): their
    // corridors join the stairwell's own, so one stair tower serves several rooms; but never across a
    // gate, which a shared stairwell would be a way round (GateRegions).
    public class StairwellSharingTests
    {
        private const string SettingsPath = "Assets/Project/Data/Level/DefaultLevelBuildSettings.asset";
        private static readonly Vector2 Spacing = new(100f, 100f);

        // --- Which rooms may share (pure) ---

        [Test]
        public void RoomsBehindAGateAreARegionOfTheirOwn()
        {
            (MapGraph graph, MapNode x, MapNode y, MapNode z) = Hub();
            MapConnection toZ = graph.GetConnection(x.Id, z.Id);

            Assert.IsTrue(new GateRegions(graph).Same(y.Id, z.Id), "open links: one region");
            toZ.Type = ConnectionType.Locked;
            var gated = new GateRegions(graph);
            Assert.IsFalse(GateRegions.IsOpen(toZ));
            Assert.IsTrue(gated.Same(y.Id, z.Id), "still reached the open way round, through Y");
            graph.Disconnect(y.Id, z.Id);
            Assert.IsFalse(new GateRegions(graph).Same(y.Id, z.Id), "only through the lock now");
        }

        [Test]
        public void AOneWayLinkIsNoOpenLink()
        {
            (MapGraph graph, MapNode x, _, MapNode z) = Hub();
            MapConnection toZ = graph.GetConnection(x.Id, z.Id);
            toZ.OneWay = true;
            Assert.IsFalse(GateRegions.IsOpen(toZ));
        }

        // --- Built (needs the build settings) ---

        [Test]
        public void TwoLinksBetweenTheSameDecksShareOneStairwell()
        {
            int shared = 0;
            for (int seed = 1; seed <= 6; seed++)
            {
                (MapGraph graph, MapNode x, MapNode y, MapNode z) = Hub();
                LevelLayout layout = Build(graph, seed, share: true);
                string at = $"seed {seed}: " + string.Join("; ", layout.Warnings);
                MapConnection toY = graph.GetConnection(x.Id, y.Id), toZ = graph.GetConnection(x.Id, z.Id);
                Assert.IsNotNull(layout.StairwellOf(toY), at);
                Assert.IsNotNull(layout.StairwellOf(toZ), at);
                if (layout.Stairwells.Count != 1) continue;
                shared++;

                LevelStairwell stairwell = layout.Stairwells[0];
                Assert.AreEqual(2, stairwell.Connections.Count, at);
                Assert.IsTrue(stairwell.Serves(toY) && stairwell.Serves(toZ), at);
                foreach (MapConnection connection in new[] { toY, toZ })
                {
                    Assert.AreEqual(2, layout.Doorways.FindAll(d => d.Connection == connection).Count, $"{at}: each link keeps a doorway in each room");
                    foreach (LevelCorridor corridor in layout.CorridorsOf(connection))
                        AssertOffTheShaft(corridor, stairwell, at);
                }
                MapConnection joined = stairwell.Connection == toY ? toZ : toY;
                foreach (LevelCorridor corridor in layout.CorridorsOf(joined))
                    Assert.IsTrue(MeetsAnother(layout, corridor), $"{at}: the deck {corridor.Deck} corridor of the sharing link joins the stairwell's own");
            }
            Assert.Greater(shared, 0, "a hub with two links up shares its stairwell on some seed");
        }

        [Test]
        public void AGatedLinkNeverSharesAStairwell()
        {
            for (int seed = 1; seed <= 6; seed++)
            {
                (MapGraph graph, MapNode x, MapNode y, MapNode z) = Hub();
                graph.GetConnection(x.Id, z.Id).Type = ConnectionType.Locked;
                // Y and Z stay joined on their deck (so they stand side by side), but only through a lock too.
                graph.GetConnection(y.Id, z.Id).Type = ConnectionType.Locked;
                LevelLayout layout = Build(graph, seed, share: true);

                foreach (LevelStairwell stairwell in layout.Stairwells)
                    Assert.AreEqual(1, stairwell.Connections.Count, $"seed {seed}: the lock has stairs of its own");
            }
        }

        [Test]
        public void WithSharingOffEveryLinkHasItsOwnStairwell()
        {
            (MapGraph graph, _, _, _) = Hub();
            LevelLayout layout = Build(graph, 1, share: false);
            Assert.AreEqual(2, layout.Stairwells.Count, string.Join("; ", layout.Warnings));
        }

        // Start and X on deck 0; Y and Z, joined to each other, on the deck above, each linked down to X.
        private static (MapGraph graph, MapNode x, MapNode y, MapNode z) Hub()
        {
            var graph = new MapGraph();
            MapNode start = graph.AddNode(MapNodeType.Start, new Vector2(0f, 0f));
            MapNode x = graph.AddNode(MapNodeType.Combat, new Vector2(100f, 0f));
            MapNode y = graph.AddNode(MapNodeType.Combat, new Vector2(200f, 0f));
            MapNode z = graph.AddNode(MapNodeType.Combat, new Vector2(200f, 100f));
            graph.Connect(start.Id, x.Id);
            graph.Connect(x.Id, y.Id);
            graph.Connect(x.Id, z.Id);
            graph.Connect(y.Id, z.Id);
            y.Deck = z.Deck = 1;
            return (graph, x, y, z);
        }

        private static LevelLayout Build(MapGraph graph, int seed, bool share)
        {
            var asset = AssetDatabase.LoadAssetAtPath<LevelBuildSettings>(SettingsPath);
            Assert.IsNotNull(asset, $"Missing {SettingsPath}");
            LevelBuildSettings settings = RoomTestKit.With(asset, serialized =>
            {
                serialized.FindProperty("_throughHallChance").floatValue = 0f;
                serialized.FindProperty("_stairCoreChance").floatValue = 0f;
                serialized.FindProperty("_shareStairwells").boolValue = share;
                serialized.FindProperty("_sharedStairwellReach").intValue = 30;
            });
            try
            {
                return new LevelLayoutBuilder(settings).Build(graph, Spacing, new Seed((ulong)seed));
            }
            finally
            {
                Object.DestroyImmediate(settings);
            }
        }

        // No tile of the corridor but the stairwell's entries opens onto the shaft.
        private static void AssertOffTheShaft(LevelCorridor corridor, LevelStairwell stairwell, string at)
        {
            foreach (Vector2Int tile in corridor.Tiles)
            {
                if (tile == stairwell.LowerEntry || tile == stairwell.UpperEntry) continue;
                Assert.IsFalse(stairwell.Shaft.Contains(tile), $"{at}: {tile} is in the shaft");
                foreach (Vector2Int step in new[] { Vector2Int.up, Vector2Int.down, Vector2Int.left, Vector2Int.right })
                    Assert.IsFalse(stairwell.Shaft.Contains(tile + step), $"{at}: {tile} of the deck {corridor.Deck} corridor opens onto the shaft");
            }
        }

        // Whether the corridor ends on a tile another corridor of its deck runs over.
        private static bool MeetsAnother(LevelLayout layout, LevelCorridor corridor)
        {
            var others = new HashSet<Vector2Int>();
            foreach (LevelCorridor other in layout.Corridors)
                if (other != corridor && other.Deck == corridor.Deck) others.UnionWith(other.Tiles);
            return others.Contains(corridor.Tiles[0]) || others.Contains(corridor.Tiles[corridor.Tiles.Count - 1]);
        }
    }
}
