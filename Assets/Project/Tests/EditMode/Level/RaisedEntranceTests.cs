using System.Collections.Generic;
using CGD.Algorithms;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using CGD.Core;
using CGD.Level;
using CGD.Map;
using static CGD.Tests.RoomTestKit;

namespace CGD.Tests
{
    // Doorways onto raised floor: a room may lift the floor in front of a doorway (a landing the way
    // in arrives on) only as far as the corridor beyond can climb, and the corridor then climbs to
    // meet it, a level per flight on its straight runs.
    public class RaisedEntranceTests
    {
        private static List<Vector2Int> Line(Vector2Int from, Vector2Int step, int count)
        {
            var tiles = new List<Vector2Int>(count);
            for (int i = 0; i < count; i++) tiles.Add(from + step * i);
            return tiles;
        }

        // --- Corridors ------------------------------------------------------------------

        [Test]
        public void AStraightCorridorClimbsOnEveryTileButItsEnds()
        {
            List<Vector2Int> tiles = Line(Vector2Int.zero, Vector2Int.right, 6);

            Assert.That(CorridorSteps.MostClimb(tiles), Is.EqualTo(4));
            Assert.That(CorridorSteps.Plan(tiles, 0, 5), Is.Null, "more than it can climb");
        }

        [Test]
        public void FlightsStandNearestTheHigherDoorway()
        {
            List<Vector2Int> tiles = Line(Vector2Int.zero, Vector2Int.right, 6);
            CorridorSteps steps = CorridorSteps.Plan(tiles, 0, 2);

            Assert.That(new[] { steps.LevelAt(0), steps.LevelAt(1), steps.LevelAt(2), steps.LevelAt(3), steps.LevelAt(4), steps.LevelAt(5) },
                        Is.EqualTo(new[] { 0, 0, 0, 0, 1, 2 }));
            Assert.That(steps.HasFlight(2), Is.False);
            Assert.That(steps.UpAt(3), Is.EqualTo(Vector2Int.right));
            Assert.That(steps.UpAt(4), Is.EqualTo(Vector2Int.right));
            Assert.That(steps.HasFlight(5), Is.False, "the doorway keeps a flat tile in front of it");
        }

        [Test]
        public void ACorridorClimbingTowardItsStartFacesItsFlightsBack()
        {
            List<Vector2Int> tiles = Line(Vector2Int.zero, Vector2Int.up, 5);
            CorridorSteps steps = CorridorSteps.Plan(tiles, 1, 0);

            Assert.That(steps.LevelAt(0), Is.EqualTo(1));
            Assert.That(steps.HasFlight(1), Is.True);
            Assert.That(steps.UpAt(1), Is.EqualTo(Vector2Int.down), "climbing back toward the raised start");
            Assert.That(steps.LevelAt(1), Is.Zero, "a flight stands at its lower level");
            Assert.That(steps.LevelAt(4), Is.Zero);
        }

        [Test]
        public void NoFlightStandsOnABend()
        {
            var tiles = new List<Vector2Int> { new(0, 0), new(1, 0), new(2, 0), new(2, 1), new(2, 2) };

            Assert.That(CorridorSteps.MostClimb(tiles), Is.EqualTo(2), "(1, 0) and (2, 1), not the bend at (2, 0)");
            CorridorSteps steps = CorridorSteps.Plan(tiles, 0, 2);
            Assert.That(steps.HasFlight(2), Is.False);
            Assert.That(steps.UpAt(3), Is.EqualTo(Vector2Int.up));
            Assert.That(steps.LevelAt(4), Is.EqualTo(2));
        }

        [Test]
        public void AFlatCorridorStaysOnItsDecksFloor()
        {
            CorridorSteps steps = CorridorSteps.Plan(Line(Vector2Int.zero, Vector2Int.right, 4), 0, 0);
            for (int i = 0; i < steps.Count; i++)
            {
                Assert.That(steps.LevelAt(i), Is.Zero);
                Assert.That(steps.HasFlight(i), Is.False);
            }
        }

        // --- The room -------------------------------------------------------------------

        // A 10 by 8 room entered from the east wall at (9, 4).
        private static readonly Vector2Int Door = new(9, 4);

        private static RoomStructure Hall(int climb)
        {
            RoomStructure room = Room(10, 8, Door);
            room.AllowLevels(RoomElevation.AnyLowest, RoomElevation.AnyHighest);
            room.AllowRaisedEntrance(Door, Vector2Int.right, climb);
            return room;
        }

        // A landing three tiles out from the east wall, five along it, round the doorway, climbed from (6, 4).
        private static ElevatedArea Landing(int level = 1)
        {
            var tiles = new List<Vector2Int>();
            for (int x = 7; x <= 9; x++)
                for (int y = 2; y <= 6; y++)
                    tiles.Add(new Vector2Int(x, y));
            return new ElevatedArea(ElevationKind.Platform, level, tiles, new[] { new StairFlight(new Vector2Int(6, 4), Vector2Int.right) },
                                    LedgeGuards.All(LedgeGuard.Railing));
        }

        [Test]
        public void ADoorwaysFrontStaysOnTheFloorUnlessItsCorridorClimbs()
        {
            RoomStructure room = Room(10, 8, Door);
            room.AllowLevels(RoomElevation.AnyLowest, RoomElevation.AnyHighest);

            Assert.That(room.TryRaiseEntrance(new[] { Landing() }), Is.False);
            Assert.That(room.LevelOf(Door), Is.Zero);
        }

        [Test]
        public void OnlyALandingBuiltForItLiftsARaisableDoorway()
        {
            RoomStructure room = Hall(climb: 2);

            Assert.That(room.TryAddElevation(Landing()), Is.False, "any other feature keeps the doorway's front on level 0");
            Assert.That(room.LevelOf(Door), Is.Zero);
        }

        [Test]
        public void ARaisableDoorwaysFrontRisesAsFarAsItsCorridorClimbs()
        {
            Assert.That(Hall(climb: 1).TryRaiseEntrance(new[] { Landing(level: 2) }), Is.False, "higher than the corridor climbs");

            RoomStructure room = Hall(climb: 1);
            Assert.That(room.TryRaiseEntrance(new[] { Landing() }), Is.True);
            Assert.That(room.LevelOf(Door), Is.EqualTo(1));
            Assert.That(room.CanStep(new Vector2Int(5, 4), new Vector2Int(6, 4)), Is.True, "onto the stairs");
            Assert.That(room.CanStep(new Vector2Int(6, 4), new Vector2Int(7, 4)), Is.True, "up onto the landing");
            Assert.That(room.StaysConnected(System.Array.Empty<Vector2Int>()), Is.True);
        }

        [Test]
        public void ALandingsFlightKeepsOffTheDoorwaysOwnLanding()
        {
            // Climbing west onto the doorway's own tile from right beside it.
            var tooClose = new ElevatedArea(ElevationKind.Platform, 1, new List<Vector2Int> { Door, new(9, 5), new(9, 3) },
                                            new[] { new StairFlight(new Vector2Int(8, 4), Vector2Int.right) }, LedgeGuards.All(LedgeGuard.Railing));

            Assert.That(Hall(climb: 1).TryRaiseEntrance(new[] { tooClose }), Is.False);
        }

        [Test]
        public void ADoorwayIsNeverSunk()
        {
            ElevatedArea area = Landing(level: -1);
            var pit = new ElevatedArea(ElevationKind.SunkenFloor, -1, area.Tiles, System.Array.Empty<StairFlight>(), LedgeGuards.All(LedgeGuard.None));
            Assert.That(Hall(climb: 2).TryRaiseEntrance(new[] { pit }), Is.False);
        }

        private static ElevationStructureRule AtDoorway(int tiers = 1)
        {
            var rule = ScriptableObject.CreateInstance<ElevationStructureRule>();
            var serialized = new SerializedObject(rule);
            serialized.FindProperty("_kind").enumValueIndex = (int)ElevationKind.Platform;
            serialized.FindProperty("_atDoorway").boolValue = true;
            serialized.FindProperty("_railed").boolValue = true;
            serialized.FindProperty("_depth").FindPropertyRelative("Min").intValue = 3;
            serialized.FindProperty("_depth").FindPropertyRelative("Max").intValue = 4;
            serialized.FindProperty("_length").FindPropertyRelative("Min").intValue = 3;
            serialized.FindProperty("_length").FindPropertyRelative("Max").intValue = 5;
            serialized.FindProperty("_tiers").FindPropertyRelative("Min").intValue = tiers;
            serialized.FindProperty("_tiers").FindPropertyRelative("Max").intValue = tiers;
            serialized.FindProperty("_maxShare").floatValue = 0.5f;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            return rule;
        }

        [Test]
        public void TheRuleRaisesTheFloorInFrontOfARaisableDoorway()
        {
            ElevationStructureRule rule = AtDoorway();
            int raised = 0;
            for (int seed = 1; seed <= Seeds; seed++)
            {
                RoomStructure room = Hall(climb: 3);
                rule.Apply(room, new RandomStream(new Seed((ulong)seed)));
                if (room.LevelOf(Door) == 0) continue;

                raised++;
                Assert.That(room.LevelOf(Door), Is.EqualTo(1), "one tier");
                Assert.That(room.StaysConnected(System.Array.Empty<Vector2Int>()), Is.True, $"seed {seed}");
                Assert.That(room.TryGetStairs(Door, out _), Is.False, $"seed {seed}: the doorway keeps a flat landing");
            }
            Assert.That(raised, Is.GreaterThan(Seeds / 2), "most rooms got one");
        }

        [Test]
        public void TheRulesTiersStopAtHowFarTheCorridorClimbs()
        {
            ElevationStructureRule rule = AtDoorway(tiers: 3);
            for (int seed = 1; seed <= Seeds; seed++)
            {
                RoomStructure room = Hall(climb: 1);
                rule.Apply(room, new RandomStream(new Seed((ulong)seed)));
                Assert.That(room.LevelOf(Door), Is.LessThanOrEqualTo(1), $"seed {seed}");
            }
        }

        [Test]
        public void TheRuleDoesNothingWithoutARaisableDoorway()
        {
            ElevationStructureRule rule = AtDoorway();
            RoomStructure room = Room(10, 8, Door);
            room.AllowLevels(RoomElevation.AnyLowest, RoomElevation.AnyHighest);
            var random = new RandomStream(new Seed(7UL));
            ulong before = new RandomStream(new Seed(7UL)).NextULong();

            rule.Apply(room, random);

            Assert.That(room.HasElevation, Is.False);
            Assert.That(random.NextULong(), Is.EqualTo(before), "no number drawn");
        }

        // --- The layout -----------------------------------------------------------------

        // Two rooms on deck 0 joined by a straight corridor of `length` tiles between their east and west walls.
        private static (LevelLayout layout, LevelDoorway west, LevelDoorway east, LevelCorridor corridor) TwoRooms(int length)
        {
            var graph = new MapGraph();
            MapNode a = graph.AddNode(MapNodeType.Combat, Vector2.zero);
            MapNode b = graph.AddNode(MapNodeType.Combat, Vector2.zero);
            graph.Connect(a.Id, b.Id);
            MapConnection connection = graph.Connections[0];

            var layout = new LevelLayout(3f);
            var roomA = new LevelRoom(a, RoomFootprint.Rectangle(new RectInt(0, 0, 6, 6)), null, 6f);
            var roomB = new LevelRoom(b, RoomFootprint.Rectangle(new RectInt(6 + length, 0, 6, 6)), null, 6f);
            layout.AddRoom(roomA);
            layout.AddRoom(roomB);
            List<Vector2Int> tiles = Line(new Vector2Int(6, 3), Vector2Int.right, length);
            layout.AddCorridor(connection, 0, tiles);
            var west = new LevelDoorway(roomA, connection, new Vector2Int(5, 3), tiles[0], hasGate: true);
            var east = new LevelDoorway(roomB, connection, new Vector2Int(6 + length, 3), tiles[length - 1], hasGate: false);
            layout.Doorways.Add(west);
            layout.Doorways.Add(east);
            LevelCorridor corridor = null;
            foreach (LevelCorridor each in layout.Corridors) corridor = each;
            return (layout, west, east, corridor);
        }

        [Test]
        public void EachEndMayRiseAsFarAsTheCorridorClimbsFromTheOther()
        {
            var (layout, west, east, _) = TwoRooms(length: 5);
            var climbs = new CorridorClimbs(layout);

            Assert.That(climbs.HighestFor(west), Is.EqualTo(3), "three tiles between the ends");
            west.SetLevel(2);
            Assert.That(climbs.HighestFor(east), Is.EqualTo(5), "from the raised west end, three more");
        }

        [Test]
        public void TheCorridorClimbsToItsRaisedDoorway()
        {
            var (layout, west, east, corridor) = TwoRooms(length: 5);
            var climbs = new CorridorClimbs(layout);
            east.SetLevel(2);
            climbs.LayAll(layout);

            Assert.That(corridor.Steps, Is.Not.Null);
            Assert.That(layout.FloorHeight(new Vector2Int(6, 3)), Is.Zero, "the west doorway's floor");
            Assert.That(layout.FloorHeight(new Vector2Int(10, 3)), Is.EqualTo(RoomElevation.HeightOf(2)), "the east doorway's");
            Assert.That(layout.TryGetCorridorFlight(new Vector2Int(9, 3), out Vector2Int up), Is.True);
            Assert.That(up, Is.EqualTo(Vector2Int.right));
            Assert.That(layout.DoorwayMiddle(east).y, Is.EqualTo(RoomElevation.HeightOf(2)));
            Assert.That(layout.DoorwayMiddle(west).y, Is.Zero);
        }

        [Test]
        public void ADoorwayUnderALowCeilingOpensAsHighAsTheRoomLeaves()
        {
            var (_, _, east, _) = TwoRooms(length: 5);
            east.SetLevel(3);

            Assert.That(LevelLayout.DoorwayClearHeight(east, 4f), Is.EqualTo(3f), "a 6 m room over a doorway 3 m up");
        }
    }
}
