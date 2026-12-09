using System.Collections.Generic;
using CGD.Algorithms;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using CGD.Core;
using CGD.Level;

namespace CGD.Tests
{
    // Floor a storey up or down: a raised or sunken area several levels from the floor beside it,
    // reached by a long straight flight a step a level (StairFlight.Rise), its ledge too high to
    // mantle or drop off, and by a ladder up its side as a second way.
    public class StoreyFloorTests
    {
        private const int Seeds = 12;

        // A 12 by 10 room under an 8 m ceiling (floor up to level 6), entered from the east.
        private static RoomStructure TallHall()
        {
            var footprint = RoomFootprint.Rectangle(new RectInt(0, 0, 12, 10));
            RoomStructure room = new RoomStructurePlanner().Prepare(footprint, 8f, new[] { new Vector2Int(11, 5) });
            room.AssignZones();
            room.AllowLevels(RoomElevation.AnyLowest, RoomElevation.AnyHighest);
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

        // Three tiles out from the west wall, four along it, `level` up, climbed west from (6, 1) by a flight of `rise`.
        private static ElevatedArea WestPlatform(int level, int rise) =>
            new(ElevationKind.Platform, level, Block(0, 0, 3, 4),
                new[] { new StairFlight(new Vector2Int(2 + rise, 1), Vector2Int.left, rise: rise) }, LedgeGuards.None);

        [Test]
        public void ALongFlightClimbsAStepALevel()
        {
            var flight = new StairFlight(new Vector2Int(5, 1), Vector2Int.left, rise: 3);

            Assert.That(flight.Rise, Is.EqualTo(3));
            Assert.That(flight.Foot, Is.EqualTo(new Vector2Int(6, 1)));
            Assert.That(flight.Head, Is.EqualTo(new Vector2Int(2, 1)));
            Assert.That(flight.StepAt(2), Is.EqualTo(new Vector2Int(3, 1)));
            Assert.That(new StairFlight(new Vector2Int(5, 1), Vector2Int.left).Rise, Is.EqualTo(1), "one level unless asked");
            Assert.That(default(StairFlight).Rise, Is.EqualTo(1));
        }

        [Test]
        public void APlatformAStoreyUpIsReachedByItsLongFlight()
        {
            RoomStructure room = TallHall();
            Assert.That(room.TryAddElevation(WestPlatform(3, 3)), Is.True);

            Assert.That(room.LevelOf(new Vector2Int(1, 2)), Is.EqualTo(3));
            Assert.That(room.LevelOf(new Vector2Int(5, 1)), Is.EqualTo(0), "the first step, on the floor");
            Assert.That(room.LevelOf(new Vector2Int(4, 1)), Is.EqualTo(1));
            Assert.That(room.LevelOf(new Vector2Int(3, 1)), Is.EqualTo(2));
            for (int x = 6; x > 2; x--)
            {
                Assert.That(room.CanStep(new Vector2Int(x, 1), new Vector2Int(x - 1, 1)), Is.True, $"up from {x}");
                Assert.That(room.CanStep(new Vector2Int(x - 1, 1), new Vector2Int(x, 1)), Is.True, $"down to {x}");
            }
            Assert.That(room.CanStep(new Vector2Int(4, 2), new Vector2Int(4, 1)), Is.False, "onto the flight from its side");
            Assert.That(room.IsLedge(new Vector2Int(2, 2), new Vector2Int(3, 2)), Is.True);
            Assert.That(room.CanDropDown(new Vector2Int(2, 2), new Vector2Int(3, 2)), Is.False, "three metres: no open drop");
            Assert.That(room.StaysConnected(System.Array.Empty<Vector2Int>()), Is.True);

            foreach (int x in new[] { 3, 4, 5 })
                Assert.That(room.Has(new Vector2Int(x, 1), RoomTileTags.Stairs), Is.True, $"step at {x}");
            Assert.That(room.Has(new Vector2Int(6, 1), RoomTileTags.Landing), Is.True, "the foot");
            Assert.That(room.Has(new Vector2Int(2, 1), RoomTileTags.Landing), Is.True, "the head");
            Assert.That(room.TryGetStairs(new Vector2Int(4, 1), out StairFlight step), Is.True);
            Assert.That(step.Head, Is.EqualTo(new Vector2Int(3, 1)), "each step leads to the next");
        }

        [Test]
        public void AnAreaHigherThanItsFlightsClimbIsRefusedAndLeftFlat()
        {
            RoomStructure room = TallHall();

            Assert.That(room.TryAddElevation(WestPlatform(3, 1)), Is.False, "three levels over one step");
            Assert.That(room.TryAddElevation(WestPlatform(4, 3)), Is.False, "a flight short of its head");
            Assert.That(room.HasElevation, Is.False);
            foreach (Vector2Int tile in room.Footprint.Tiles)
            {
                Assert.That(room.LevelOf(tile), Is.Zero, $"{tile} back to the floor");
                Assert.That(room.Has(tile, RoomTileTags.Stairs), Is.False, $"{tile}");
            }
        }

        [Test]
        public void ALongFlightStandsOnFlatFloor()
        {
            RoomStructure room = TallHall();
            var low = new ElevatedArea(ElevationKind.Platform, 1, Block(3, 0, 2, 2), new[] { new StairFlight(new Vector2Int(3, 2), Vector2Int.down) }, LedgeGuards.None);
            Assert.That(room.TryAddElevation(low), Is.True);

            // Its first step on the floor at (5, 1), the next two on the low platform's corner.
            Assert.That(room.TryAddElevation(WestPlatform(3, 3)), Is.False);
        }

        [Test]
        public void ALadderClimbsATallLedgeButNotAShortOne()
        {
            RoomStructure room = TallHall();
            Assert.That(room.TryAddElevation(WestPlatform(3, 3)), Is.True);

            Assert.That(room.TryAddLedgeLadder(new LedgeLadder(new Vector2Int(3, 3), new Vector2Int(2, 3), 3)), Is.True);
            Assert.That(room.LedgeLadderOnto(new Vector2Int(2, 3), Vector2Int.right), Is.Not.Null);
            Assert.That(room.Has(new Vector2Int(2, 3), RoomTileTags.Landing), Is.True, "kept clear at the top");
            Assert.That(room.TryAddLedgeLadder(new LedgeLadder(new Vector2Int(3, 3), new Vector2Int(2, 3), 2)), Is.False, "the wrong level");

            RoomStructure low = TallHall();
            Assert.That(low.TryAddElevation(WestPlatform(1, 1)), Is.True);
            Assert.That(low.TryAddLedgeLadder(new LedgeLadder(new Vector2Int(3, 3), new Vector2Int(2, 3), 1)), Is.False, "mantled, not laddered");
        }

        [Test]
        public void StoreyFeaturesClimbTheirRiseWithLongFlights(
            [Values(ElevationKind.Platform, ElevationKind.Island, ElevationKind.SunkenFloor)] ElevationKind kind)
        {
            ElevationStructureRule rule = Rule(kind, rise: 3, ladderChance: 1f);
            int tall = 0;
            for (int seed = 1; seed <= Seeds; seed++)
            {
                RoomStructure room = TallRoom(22, 18);
                rule.Apply(room, new RandomStream(new Seed((ulong)seed)));
                string at = $"seed {seed}";

                AssertSound(room, at);
                foreach (ElevatedArea area in room.Elevations)
                {
                    Assert.That(Mathf.Abs(area.Level), Is.EqualTo(3), $"{at}: a storey up or down");
                    Assert.That(area.Stairs, Is.Not.Empty, $"{at}: a way up");
                    Assert.That(area.Stairs, Has.All.Matches<StairFlight>(flight => flight.Rise == 3), $"{at}: long flights");
                    tall++;
                }
            }
            Assert.That(tall, Is.GreaterThan(Seeds / 2), "most rooms got one");
        }

        [Test]
        public void ARiseTheCeilingCannotTakeIsLowered()
        {
            // A 4 m ceiling leaves headroom up to level 2.
            var footprint = RoomFootprint.Rectangle(new RectInt(0, 0, 22, 18));
            RoomStructure room = new RoomStructurePlanner().Prepare(footprint, 4f, new[] { new Vector2Int(21, 9) });
            room.AssignZones();
            room.AllowLevels(-4, 4);
            Rule(ElevationKind.Platform, rise: 3, ladderChance: 0f).Apply(room, new RandomStream(new Seed(1UL)));

            foreach (ElevatedArea area in room.Elevations)
                Assert.That(area.Level, Is.EqualTo(2));
        }

        private static RoomStructure TallRoom(int width, int height)
        {
            var footprint = RoomFootprint.Rectangle(new RectInt(0, 0, width, height));
            RoomStructure room = new RoomStructurePlanner().Prepare(footprint, 8f, new[] { new Vector2Int(width - 1, height / 2) });
            room.AssignZones();
            room.AllowLevels(-4, 4);
            return room;
        }

        // Every tile reachable both ways, every doorway on level 0, no area further from its
        // neighbour than its flights climb, every ladder at least LeastRise.
        private static void AssertSound(RoomStructure room, string at)
        {
            Assert.That(room.StaysConnected(System.Array.Empty<Vector2Int>()), Is.True, $"{at}: every tile reachable both ways");
            foreach (Vector2Int entrance in room.Entrances)
                Assert.That(room.LevelOf(entrance), Is.Zero, $"{at}: a doorway opens onto the doorways' level");
            foreach (ElevatedArea area in room.Elevations)
                foreach (Vector2Int tile in area.Tiles)
                    foreach (Vector2Int side in GridNeighbours.Four)
                        if (room.Contains(tile + side))
                            Assert.That(Mathf.Abs(room.LevelOf(tile) - room.LevelOf(tile + side)), Is.LessThanOrEqualTo(area.Rise), $"{at}: {tile} beside {tile + side}");
            foreach (LedgeLadder ladder in room.LedgeLadders)
                Assert.That(ladder.Level - room.LevelOf(ladder.Foot), Is.GreaterThanOrEqualTo(LedgeLadder.LeastRise), $"{at}: ladder at {ladder.Foot}");
        }

        private static ElevationStructureRule Rule(ElevationKind kind, int rise, float ladderChance)
        {
            var rule = ScriptableObject.CreateInstance<ElevationStructureRule>();
            var serialized = new SerializedObject(rule);
            serialized.FindProperty("_kind").enumValueIndex = (int)kind;
            SetRange(serialized, "_rise", rise, rise);
            // Room in front of a platform's edge for three steps and their landing.
            SetRange(serialized, "_depth", 3, 4);
            SetRange(serialized, "_length", 4, 6);
            serialized.FindProperty("_ladderChance").floatValue = ladderChance;
            serialized.FindProperty("_maxShare").floatValue = 0.5f;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            return rule;
        }

        private static void SetRange(SerializedObject serialized, string name, int min, int max)
        {
            serialized.FindProperty(name).FindPropertyRelative("Min").intValue = min;
            serialized.FindProperty(name).FindPropertyRelative("Max").intValue = max;
        }
    }
}
