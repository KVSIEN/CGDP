using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using CGD.Core;
using CGD.Level;

namespace CGD.Tests
{
    // Galleries: a balcony along a tall room's wall with standing room under it, a stair from the
    // floor onto one or both ends; the floor under the deck stays walkable with nothing put there,
    // the stair is solid, its foot kept clear; a lift or a ladder up its side takes the far end of
    // some; and the rule lays one where the ceiling allows. A skybridge joins two facing galleries.
    public class GalleryTests
    {
        // A `width` by `depth` room `wallHeight` tall, entered from the east.
        private static RoomStructure Hall(float wallHeight, int width = 12, int depth = 10)
        {
            var footprint = RoomFootprint.Rectangle(new RectInt(0, 0, width, depth));
            RoomStructure room = new RoomStructurePlanner().Prepare(footprint, wallHeight, new[] { new Vector2Int(width - 1, depth / 2) });
            room.AssignZones();
            room.AllowLevels(RoomElevation.AnyLowest, RoomElevation.AnyHighest);
            return room;
        }

        // Along the south wall (row 0), from x = `from` to `to`.
        private static List<Vector2Int> Row(int from, int to)
        {
            var tiles = new List<Vector2Int>();
            for (int x = from; x <= to; x++) tiles.Add(new Vector2Int(x, 0));
            return tiles;
        }

        [Test]
        public void AGalleryStandsOverTheFloorWithASolidStairOntoIt()
        {
            RoomStructure room = Hall(7f);
            var gallery = new Gallery(3, Vector2Int.down, Row(2, 9), stairsBothEnds: false);

            Assert.AreEqual(3, gallery.Stairs.Count, "a level a tile");
            Assert.AreEqual(5, gallery.Deck.Count);
            Assert.That(room.TryAddGallery(gallery), Is.True);

            Assert.That(room.GalleryAbove(new Vector2Int(6, 0)), Is.SameAs(gallery));
            Assert.That(room.CanStep(new Vector2Int(6, 1), new Vector2Int(6, 0)), Is.True, "the floor under the deck is walked");
            Assert.That(room.IsFree(new Vector2Int(6, 0)), Is.False, "and nothing is put there");
            Assert.That(room.Has(new Vector2Int(3, 0), RoomTileTags.Structure), Is.True, "the stair is solid");
            Assert.That(room.Has(new Vector2Int(1, 0), RoomTileTags.Landing), Is.True, "its foot is kept clear");
            Assert.That(room.Copy().Galleries, Has.Count.EqualTo(1));
        }

        // A tall hall's entrance a deck (8 levels) up a wall too short for the straight stair: a
        // flight up the floor beside the wall to a landing half way, then back along the wall onto
        // the deck at the doorway, each step meeting the next.
        [Test]
        public void ATurningGalleryClimbsHalfWayToALandingThenBackAlongTheWall()
        {
            const int levels = 8;
            var footprint = RoomFootprint.Rectangle(new RectInt(0, 0, 9, 9));
            var doorway = new Vector2Int(1, 0);
            Assert.IsNull(ThroughRoomEntrance.RunFor(footprint, doorway, Vector2Int.down, levels), "nine tiles of wall are too few for the straight stair");
            Gallery gallery = ThroughRoomEntrance.GalleryFor(footprint, doorway, Vector2Int.down, levels);
            Assert.IsNotNull(gallery);
            Assert.IsTrue(gallery.Turns);

            Assert.AreEqual(levels, gallery.Stairs.Count, "a level a tile");
            Assert.AreEqual(levels / 2, gallery.LandingLevel);
            CollectionAssert.Contains(gallery.Deck, doorway, "the doorway's tile is on the deck");
            var flights = new Dictionary<Vector2Int, GalleryFlight>();
            foreach (GalleryFlight flight in gallery.Stairs) flights[flight.Tile] = flight;
            foreach (GalleryFlight flight in gallery.Stairs)
            {
                Vector2Int head = flight.Tile + flight.Up;
                if (flight.Step == levels - 1) CollectionAssert.Contains(gallery.Deck, head, "the top step meets the deck");
                else if (flight.Step == gallery.LandingLevel - 1) CollectionAssert.Contains(gallery.Landings, head, "the lower flight meets the landing");
                else Assert.AreEqual(flight.Step + 1, flights[head].Step, $"step {flight.Step} meets the next");
                if (flight.Step == gallery.LandingLevel) CollectionAssert.Contains(gallery.Landings, flight.Tile - flight.Up, "the upper flight starts at the landing");
            }
            foreach (Vector2Int tile in gallery.Run) Assert.IsFalse(footprint.Contains(tile + gallery.Wall), $"{tile} stands against the wall");
            Assert.That(gallery.Feet, Is.EquivalentTo(new[] { doorway + Vector2Int.up }), "the climb starts on the floor beside the doorway");

            RoomStructure room = new RoomStructurePlanner().Prepare(footprint, 17f, new[] { new Vector2Int(8, 4) });
            room.AssignZones();
            room.AllowLevels(RoomElevation.AnyLowest, RoomElevation.AnyHighest);
            Assert.That(room.TryAddGallery(gallery, entrance: true), Is.True);
            foreach (Vector2Int landing in gallery.Landings) Assert.That(room.Has(landing, RoomTileTags.Structure), Is.True, "the landing is solid");
            foreach (GalleryFlight flight in gallery.Stairs) Assert.That(room.Has(flight.Tile, RoomTileTags.Structure), Is.True, "the stairs are solid");
            Assert.That(room.Has(doorway + Vector2Int.up, RoomTileTags.Landing), Is.True, "its foot is kept clear");
            Assert.That(room.GalleryAbove(doorway), Is.SameAs(gallery));
        }

        [Test]
        public void AWallTooShortForATurningGalleryTakesNone()
        {
            var footprint = RoomFootprint.Rectangle(new RectInt(0, 0, 5, 9));
            Assert.IsNull(ThroughRoomEntrance.GalleryFor(footprint, new Vector2Int(0, 0), Vector2Int.down, 8));
        }

        [Test]
        public void ADoubleStairClimbsOntoBothEnds()
        {
            var gallery = new Gallery(3, Vector2Int.down, Row(1, 10), stairsBothEnds: true);

            Assert.AreEqual(6, gallery.Stairs.Count);
            Assert.AreEqual(4, gallery.Deck.Count);
            Assert.That(gallery.Feet, Is.EquivalentTo(new[] { new Vector2Int(0, 0), new Vector2Int(11, 0) }));
            Assert.That(Hall(7f).TryAddGallery(gallery), Is.True);
        }

        [Test]
        public void ALiftTakesTheFarEndBoardedFromUnderTheDeck()
        {
            RoomStructure room = Hall(7f);
            var gallery = new Gallery(3, Vector2Int.down, Row(2, 9), stairsBothEnds: false, lift: true);

            Assert.That(gallery.HasLift, Is.True);
            Assert.AreEqual(new Vector2Int(9, 0), gallery.LiftTile);
            Assert.AreEqual(new Vector2Int(8, 0), gallery.LiftFoot, "boarded from under the deck's end");
            Assert.AreEqual(4, gallery.Deck.Count);
            Assert.That(new Gallery(3, Vector2Int.down, Row(1, 10), true, lift: true).HasLift, Is.False, "not with a stair at both ends");

            Assert.That(room.TryAddGallery(gallery), Is.True);
            Assert.That(room.Has(gallery.LiftTile, RoomTileTags.Structure), Is.True, "the shaft is kept clear");
            Assert.That(room.CanStep(new Vector2Int(8, 1), gallery.LiftFoot), Is.True, "its foot is walked to");
        }

        [Test]
        public void ALiftRidesToTheStopItIsSentToAndHoldsOverSomeone()
        {
            var lift = new CGD.Interaction.LiftMotion(4f, 2f, 3f);
            Assert.AreEqual(0, lift.At);

            lift.Send(1);
            float seconds = 0f;
            while (lift.IsMoving && seconds < 10f)
            {
                lift.Step(0.02f, blockedBelow: false);
                Assert.LessOrEqual(Mathf.Abs(lift.Velocity), 2f + 1e-4f);
                seconds += 0.02f;
            }
            Assert.AreEqual(1, lift.At);
            Assert.AreEqual(4f, lift.Height, 1e-4f);

            lift.Send(0);
            for (int i = 0; i < 25; i++) lift.Step(0.02f, blockedBelow: false);
            float held = lift.Height;
            for (int i = 0; i < 25; i++) lift.Step(0.02f, blockedBelow: true);
            Assert.AreEqual(held, lift.Height, 1e-5f, "it doesn't come down onto someone");
            Assert.AreEqual(-1, lift.At);
        }

        [Test]
        public void ALadderClimbsTheDeckSideFromTheFloorInFrontOfIt()
        {
            RoomStructure room = Hall(7f);
            var gallery = new Gallery(3, Vector2Int.down, Row(2, 9), stairsBothEnds: false);
            Assert.That(room.TryAddGallery(gallery), Is.True);
            Vector2Int end = gallery.Deck[gallery.Deck.Count - 1];

            Assert.That(room.TryAddLedgeLadder(new LedgeLadder(end + Vector2Int.up, end, 2)), Is.False, "not at another level than the deck's");
            Assert.That(room.TryAddLedgeLadder(new LedgeLadder(gallery.Deck[0], gallery.Deck[1], 3)), Is.False, "not from under the deck");
            var ladder = new LedgeLadder(end + Vector2Int.up, end, 3);
            Assert.That(room.TryAddLedgeLadder(ladder), Is.True);
            Assert.That(room.Has(ladder.Foot, RoomTileTags.Landing), Is.True, "its foot is kept clear");
            Assert.That(room.LedgeLadderOnto(end, Vector2Int.up), Is.SameAs(ladder), "the railing opens on that side");
            Assert.That(room.TryAddLedgeLadder(new LedgeLadder(end + Vector2Int.up, end, 3)), Is.False, "one a side");
            Assert.That(room.Copy().LedgeLadders, Has.Count.EqualTo(1));
        }

        // Galleries on the south and north walls of a 12 by 10 hall, three levels up, decks x 5–9.
        private static RoomStructure FacingGalleries()
        {
            RoomStructure room = Hall(7f);
            var north = new List<Vector2Int>();
            for (int x = 2; x <= 9; x++) north.Add(new Vector2Int(x, 9));
            Assert.That(room.TryAddGallery(new Gallery(3, Vector2Int.down, Row(2, 9), stairsBothEnds: false)), Is.True);
            Assert.That(room.TryAddGallery(new Gallery(3, Vector2Int.up, north, stairsBothEnds: false)), Is.True);
            return room;
        }

        [Test]
        public void ASkybridgeJoinsTwoFacingGalleriesOverStandingRoom()
        {
            RoomStructure room = FacingGalleries();
            var bridge = new Skybridge(3, new Vector2Int(6, 0), new Vector2Int(6, 9));
            Assert.AreEqual(8, bridge.Deck.Count, "every tile between the galleries");
            Assert.That(room.TryAddSkybridge(bridge), Is.True);

            Assert.That(room.CanStep(new Vector2Int(5, 5), new Vector2Int(6, 5)), Is.True, "the floor under it is walked");
            Assert.That(room.IsFree(new Vector2Int(6, 5)), Is.False, "and nothing is put there");
            Assert.That(room.SkybridgeOnto(new Vector2Int(6, 0), Vector2Int.up), Is.SameAs(bridge), "the south gallery's railing opens toward it");
            Assert.That(room.SkybridgeOnto(new Vector2Int(6, 9), Vector2Int.down), Is.SameAs(bridge), "and the north's");
            Assert.IsNull(room.SkybridgeOnto(new Vector2Int(7, 0), Vector2Int.up));
            Assert.That(room.TryAddSkybridge(new Skybridge(3, new Vector2Int(6, 0), new Vector2Int(6, 9))), Is.False, "never under another deck");
            Assert.That(room.Copy().Skybridges, Has.Count.EqualTo(1));
        }

        [Test]
        public void ASkybridgeNeedsAGalleryAtEachEndAndNothingTallUnderIt()
        {
            RoomStructure room = FacingGalleries();
            Assert.That(room.TryAddSkybridge(new Skybridge(3, new Vector2Int(3, 0), new Vector2Int(3, 9))), Is.False, "not from a stair");
            Assert.That(room.TryAddSkybridge(new Skybridge(4, new Vector2Int(6, 0), new Vector2Int(6, 9))), Is.False, "not at another level than the galleries'");
            Assert.That(room.TryAddSkybridge(new Skybridge(3, new Vector2Int(6, 0), new Vector2Int(6, 5))), Is.False, "not to open floor");

            Assert.That(room.TryAddPillar(new Vector2(7.5f, 4.5f), 0.8f, null), Is.True);
            Assert.That(room.TryAddSkybridge(new Skybridge(3, new Vector2Int(7, 0), new Vector2Int(7, 9))), Is.False, "not through a pillar");

            Assert.That(room.TryAddLedgeLadder(new LedgeLadder(new Vector2Int(9, 1), new Vector2Int(9, 0), 3)), Is.True);
            Assert.That(room.TryAddSkybridge(new Skybridge(3, new Vector2Int(9, 0), new Vector2Int(9, 9))), Is.False, "not onto a ladder's top");
        }

        [Test]
        public void TheSkybridgeRuleJoinsFacingGalleriesAndDrawsNothingWithoutThem()
        {
            var rule = ScriptableObject.CreateInstance<SkybridgeStructureRule>();
            try
            {
                typeof(SkybridgeStructureRule).GetField("_chance", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).SetValue(rule, 1f);
                for (int seed = 1; seed <= 10; seed++)
                {
                    RoomStructure room = FacingGalleries();
                    rule.Apply(room, new Seed((ulong)seed).Stream());
                    Assert.AreEqual(1, room.Skybridges.Count, $"seed {seed}");
                    Skybridge bridge = room.Skybridges[0];
                    Assert.That(room.GalleryAbove(bridge.Start), Is.Not.Null, $"seed {seed}");
                    Assert.That(room.GalleryAbove(bridge.End), Is.Not.Null, $"seed {seed}");
                }

                RoomStructure one = Hall(7f);
                Assert.That(one.TryAddGallery(new Gallery(3, Vector2Int.down, Row(2, 9), stairsBothEnds: false)), Is.True);
                RandomStream stream = new Seed(5).Stream(), untouched = new Seed(5).Stream();
                rule.Apply(one, stream);
                Assert.IsEmpty(one.Skybridges);
                Assert.AreEqual(untouched.Range(0, int.MaxValue), stream.Range(0, int.MaxValue), "no draw without two facing galleries");
            }
            finally
            {
                Object.DestroyImmediate(rule);
            }
        }

        [Test]
        public void AGalleryNeedsStandingRoomUnderItAndHeadroomOverIt()
        {
            Assert.That(Hall(4f).TryAddGallery(new Gallery(3, Vector2Int.down, Row(2, 9), false)), Is.False, "a 4 m room is too low");
            Assert.That(Hall(7f).TryAddGallery(new Gallery(2, Vector2Int.down, Row(2, 9), false)), Is.False, "level 2 leaves no standing room under it");
            Assert.That(Hall(7f).TryAddGallery(new Gallery(3, Vector2Int.up, Row(2, 9), false)), Is.False, "it backs onto a wall");
        }

        [Test]
        public void TheRuleLaysOneInATallRoomAndNoneInALowOne()
        {
            var rule = ScriptableObject.CreateInstance<GalleryStructureRule>();
            try
            {
                for (int seed = 1; seed <= 20; seed++)
                {
                    RoomStructure tall = Hall(7f, 20, 14);
                    rule.Apply(tall, new Seed((ulong)seed).Stream());
                    Assert.AreEqual(1, tall.Galleries.Count, $"seed {seed}");
                    Gallery gallery = tall.Galleries[0];
                    foreach (Vector2Int tile in gallery.Run)
                        Assert.IsFalse(tall.Contains(tile + gallery.Wall), $"seed {seed}: {tile} backs onto the wall");
                    Assert.LessOrEqual(gallery.Level, RoomElevation.HighestUnder(tall.WallHeight), $"seed {seed}: headroom");
                }
                RoomStructure low = Hall(4f);
                rule.Apply(low, new Seed(3).Stream());
                Assert.IsEmpty(low.Galleries);
            }
            finally
            {
                Object.DestroyImmediate(rule);
            }
        }
    }
}
