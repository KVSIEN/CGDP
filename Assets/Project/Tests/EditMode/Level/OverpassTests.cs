using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using CGD.Core;
using CGD.Level;
using CGD.Map;
using static CGD.Tests.RoomTestKit;

namespace CGD.Tests
{
    // Overpasses (elevation phase 5): a deck two levels over a lane, between walks a level below
    // it, with a flight up each end; the floor under it stays walkable, nothing is put there, and
    // it hides that floor from someone looking down across it; a ladder may climb onto it from the lane.
    public class OverpassTests
    {
        // A 10 by 8 room entered from the east, with raised walks (level 1) along the south wall
        // (rows 0–1) and the north wall (rows 6–7, short of the doorway's front), each with its stairs.
        private static RoomStructure Walks(int highest = 2)
        {
            RoomStructure room = Room(10, 8, new Vector2Int(9, 4));
            room.AllowLevels(RoomElevation.AnyLowest, highest);
            var south = new ElevatedArea(ElevationKind.Terrace, 1, Block(0, 0, 10, 2), new[] { new StairFlight(new Vector2Int(3, 2), Vector2Int.down) }, LedgeGuards.All(LedgeGuard.Railing));
            var north = new ElevatedArea(ElevationKind.Terrace, 1, Block(0, 6, 8, 2), new[] { new StairFlight(new Vector2Int(3, 5), Vector2Int.up) }, LedgeGuards.All(LedgeGuard.Railing));
            Assert.That(room.TryAddElevations(new[] { south, north }), Is.True, "the walks fit");
            return room;
        }

        private static List<Vector2Int> Block(int x, int y, int width, int height)
        {
            var tiles = new List<Vector2Int>();
            for (int dy = 0; dy < height; dy++)
                for (int dx = 0; dx < width; dx++)
                    tiles.Add(new Vector2Int(x + dx, y + dy));
            return tiles;
        }

        // From the south walk at (6, 1) to the north walk at (6, 6): deck over (6, 2)–(6, 5).
        private static Overpass AcrossTheLane() => new(2, new Vector2Int(6, 1), new Vector2Int(6, 6));

        private static void SetLadderChance(OverpassStructureRule rule, float chance) =>
            typeof(OverpassStructureRule).GetField("_ladderChance", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).SetValue(rule, chance);

        [Test]
        public void ALadderClimbsOntoTheBridgeFromTheLane()
        {
            RoomStructure room = Walks();
            Assert.That(room.TryAddOverpass(AcrossTheLane()), Is.True);

            Assert.That(room.TryAddLedgeLadder(new LedgeLadder(new Vector2Int(5, 3), new Vector2Int(6, 3), 2)), Is.True, "two levels up from the lane");
            Assert.That(room.TryAddLedgeLadder(new LedgeLadder(new Vector2Int(6, 1), new Vector2Int(6, 2), 2)), Is.False, "not from a flight");
        }

        [Test]
        public void TheRulesLaddersDontMoveItsDecks()
        {
            var rule = ScriptableObject.CreateInstance<OverpassStructureRule>();
            try
            {
                for (int seed = 1; seed <= 10; seed++)
                {
                    SetLadderChance(rule, 0f);
                    RoomStructure plain = Walks();
                    rule.Apply(plain, new Seed((ulong)seed).Stream());
                    SetLadderChance(rule, 1f);
                    RoomStructure again = Walks();
                    rule.Apply(again, new Seed((ulong)seed).Stream());
                    Assert.AreEqual(plain.Overpasses.Count, again.Overpasses.Count, $"seed {seed}");
                    for (int i = 0; i < plain.Overpasses.Count; i++)
                        Assert.That(again.Overpasses[i].Deck, Is.EqualTo(plain.Overpasses[i].Deck), $"seed {seed}");
                    foreach (LedgeLadder ladder in again.LedgeLadders)
                        Assert.That(again.OverpassAbove(ladder.Top), Is.Not.Null, $"seed {seed}: onto a deck");
                }
            }
            finally
            {
                Object.DestroyImmediate(rule);
            }
        }

        [Test]
        public void ADeckCrossesTheLaneAndTheFloorUnderItStaysWalkable()
        {
            RoomStructure room = Walks();
            Overpass overpass = AcrossTheLane();

            Assert.That(overpass.Deck, Is.EqualTo(new[] { new Vector2Int(6, 2), new Vector2Int(6, 3), new Vector2Int(6, 4), new Vector2Int(6, 5) }));
            Assert.That(room.TryAddOverpass(overpass), Is.True);

            Vector2Int under = new(6, 3);
            Assert.That(room.LevelOf(under), Is.Zero, "the floor stays where it was");
            Assert.That(room.CanStep(new Vector2Int(5, 3), under), Is.True, "and is walked under the deck");
            Assert.That(room.Has(under, RoomTileTags.Overpass), Is.True);
            Assert.That(room.IsFree(under), Is.False, "nothing is put under it");
            Assert.That(room.OverpassAbove(under), Is.SameAs(overpass));
            Assert.That(room.Has(new Vector2Int(6, 1), RoomTileTags.Structure), Is.True, "a flight's tile is solid");
            Assert.That(room.Has(new Vector2Int(6, 0), RoomTileTags.Landing), Is.True, "its landing is kept clear");
            Assert.That(room.Copy().Overpasses, Has.Count.EqualTo(1));
        }

        [Test]
        public void ADeckNeedsItsLevelTwoLevelsClearAndFreeFloor()
        {
            Assert.That(Walks(highest: 1).TryAddOverpass(AcrossTheLane()), Is.True, "a deck isn't held to the floor's range");

            RoomStructure room = Walks();
            Assert.That(room.TryAddOverpass(new Overpass(2, new Vector2Int(1, 1), new Vector2Int(1, 6))), Is.True);
            Assert.That(room.TryAddOverpass(new Overpass(2, new Vector2Int(1, 1), new Vector2Int(1, 6))), Is.False, "not over another deck");
            Assert.That(room.TryAddOverpass(new Overpass(1, new Vector2Int(6, 1), new Vector2Int(6, 6))), Is.False, "a level 1 deck over level 0 has no clearance");
            Assert.That(room.TryAddOverpass(new Overpass(2, new Vector2Int(3, 1), new Vector2Int(3, 6))), Is.False, "not over the walks' stairs");
        }

        [Test]
        public void ADeckIsSeenUnderFromBelowAndHidesTheFloorFromAbove()
        {
            RoomStructure room = Walks();
            Assert.That(room.TryAddOverpass(AcrossTheLane()), Is.True);
            var standing = new SightBlocking(room);

            Assert.That(standing.CanSee(new Vector2Int(2, 3), new Vector2Int(9, 3)), Is.True, "a standing eye passes under the deck");
            Assert.That(standing.CanSee(new Vector2Int(6, 7), new Vector2Int(6, 4)), Is.False, "looking down across the deck");
        }

        private static LevelRoom RoomOf(RoomStructure structure)
        {
            MapNode node = new MapGraph().AddNode(MapNodeType.Combat, Vector2.zero);
            var room = new LevelRoom(node, structure.Footprint, null, 4f);
            room.AttachStructure(structure);
            return room;
        }

        [Test]
        public void EnemiesMayStartOnADeckAsHighGround()
        {
            var likesHeight = new PostPreference(1f, 1f, 1f, 1f, 1f, RoomPostKinds.HighGround, highGround: 50f);
            int onDeck = 0;
            for (int seed = 1; seed <= 20; seed++)
            {
                RoomStructure structure = Walks();
                Assert.That(structure.TryAddOverpass(AcrossTheLane()), Is.True);
                RoomEnemyPlan plan = RoomEnemyPlanner.Plan(RoomOf(structure), System.Array.Empty<PlannedProp>(), 4,
                                                           new RandomStream(new Seed((ulong)seed)), null, likesHeight, likesHeight, 0);
                foreach (PlannedSpawn spawn in plan.Spawns)
                {
                    if (!spawn.OnDeck) continue;
                    onDeck++;
                    Assert.That(structure.OverpassAbove(spawn.Tile), Is.Not.Null, $"seed {seed}: over the deck");
                    Assert.That(spawn.Kinds, Is.EqualTo(RoomEnemyPlanner.DeckKinds));
                    Assert.That(spawn.Holds, Is.True, "it holds high ground");
                }
            }
            Assert.That(onDeck, Is.GreaterThan(0), "some start up on the deck");
        }

        [Test]
        public void APatrolCrossesTheDeck()
        {
            RoomStructure structure = Walks();
            Assert.That(structure.TryAddOverpass(AcrossTheLane()), Is.True);
            RoomEnemyPlan plan = RoomEnemyPlanner.Plan(RoomOf(structure), System.Array.Empty<PlannedProp>(), 0,
                                                       Seed.From(1).Stream(), null, null, null, 0);

            var stops = plan.PatrolOf(false);
            int onDeck = 0;
            foreach (StandSpot stop in stops)
                if (stop.OnDeck)
                {
                    onDeck++;
                    Assert.That(structure.OverpassAbove(stop.Tile), Is.Not.Null);
                }
            Assert.That(onDeck, Is.EqualTo(1));
            Assert.That(stops.Count, Is.GreaterThan(2));
        }

        [Test]
        public void ARoomWithNoDeckPlansItsEnemiesAsBefore()
        {
            RoomStructure structure = Walks();
            RoomEnemyPlan plan = RoomEnemyPlanner.Plan(RoomOf(structure), System.Array.Empty<PlannedProp>(), 4,
                                                       Seed.From(3).Stream(), null, null, null, 0);
            foreach (PlannedSpawn spawn in plan.Spawns) Assert.That(spawn.OnDeck, Is.False);
            foreach (StandSpot stop in plan.PatrolOf(false)) Assert.That(stop.OnDeck, Is.False);
        }

        [Test]
        public void TheRuleLaysADeckAcrossTheLaneBetweenTheWalks()
        {
            RoomStructure room = Walks();
            var rule = ScriptableObject.CreateInstance<OverpassStructureRule>();
            try
            {
                rule.Apply(room, Seed.From(1).Stream());

                Assert.That(room.Overpasses, Has.Count.EqualTo(1));
                Overpass overpass = room.Overpasses[0];
                Assert.That(overpass.Level, Is.EqualTo(2));
                Assert.That(Mathf.Abs(overpass.Along.y), Is.EqualTo(1), "straight across the lane");
                foreach (Vector2Int deck in overpass.Deck) Assert.That(room.LevelOf(deck), Is.Zero);
            }
            finally
            {
                Object.DestroyImmediate(rule);
            }
        }

        [Test]
        public void TheRuleLeavesAFlatRoomAloneWithoutDrawing()
        {
            RoomStructure room = Room(10, 8, new Vector2Int(9, 4));
            room.AllowLevels(RoomElevation.AnyLowest, RoomElevation.AnyHighest);
            var rule = ScriptableObject.CreateInstance<OverpassStructureRule>();
            try
            {
                RandomStream random = Seed.From(1).Stream(), untouched = Seed.From(1).Stream();
                rule.Apply(room, random);

                Assert.That(room.Overpasses, Is.Empty);
                Assert.That(random.Range(0, 1000), Is.EqualTo(untouched.Range(0, 1000)), "no draw");
            }
            finally
            {
                Object.DestroyImmediate(rule);
            }
        }
    }
}
