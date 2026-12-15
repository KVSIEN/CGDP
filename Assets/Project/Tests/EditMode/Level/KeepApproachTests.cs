using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using CGD.Level;

namespace CGD.Tests
{
    // A castle keep's way in from the ground (KeepApproach): a broad stair straight at the keep's
    // face (Gallery.Approach), a level a tile, with a landing half way where the floor is deep
    // enough, narrower where the keep's face is, and the stair along the face where none fits.
    public class KeepApproachTests
    {
        private const int Levels = 8;
        private static readonly Vector2Int North = Vector2Int.up;
        // The keep, against which the stairs arrive, its south face on row KeepRow.
        private static readonly RectInt Keep = new(4, 12, 12, 5);
        private const int KeepRow = 12;

        // An outdoor room's floor over `area` with the keep cut out of it.
        private static RoomFootprint GroundAround(RectInt area)
        {
            var tiles = new List<Vector2Int>();
            foreach (Vector2Int tile in area.allPositionsWithin)
                if (!Keep.Contains(tile)) tiles.Add(tile);
            return new RoomFootprint(tiles);
        }

        private static bool IsKeep(Vector2Int tile) => Keep.Contains(tile);

        [Test]
        public void AnApproachClimbsALevelATileStraightAtTheWallWithALandingHalfWay()
        {
            var top = new List<Vector2Int> { new(7, 11), new(8, 11), new(9, 11) };

            Gallery stair = Gallery.Approach(Levels, North, top, landing: true);

            Assert.IsTrue(stair.Approaches);
            Assert.IsFalse(stair.Turns, "an approach is no turning gallery");
            CollectionAssert.AreEqual(top, stair.Deck, "it arrives on the row against the wall");
            Assert.AreEqual(3 * Levels, stair.Stairs.Count, "a flight a level for each column");
            foreach (GalleryFlight flight in stair.Stairs)
            {
                Assert.AreEqual(North, flight.Up, "every flight climbs toward the wall");
                int row = 11 - flight.Tile.y;
                int expected = row <= Levels / 2 ? Levels - row : Levels + 1 - row;
                Assert.AreEqual(expected, flight.Step, $"{flight.Tile}: a level a tile, paused at the landing");
            }
            Assert.AreEqual(3, stair.Landings.Count);
            Assert.AreEqual(Levels / 2, stair.LandingLevel);
            foreach (Vector2Int landing in stair.Landings) Assert.AreEqual(11 - (Levels / 2 + 1), landing.y);
            foreach (Vector2Int foot in stair.Feet) Assert.AreEqual(11 - (Levels + 2), foot.y, "the climb starts a row past the last flight");
            CollectionAssert.IsSubsetOf(top, new List<Vector2Int>(stair.Solid), "its deck is solid to the top");
        }

        [Test]
        public void TheGrandestStairThatFitsComesFirst()
        {
            RoomFootprint ground = GroundAround(new RectInt(0, 0, 20, 20));

            Gallery stair = KeepApproach.For(0, ground, new Vector2Int(8, KeepRow - 1), North, Levels, IsKeep, Vector2.zero);

            Assert.IsNotNull(stair, "deep floor takes the broad stair with a landing");
            Assert.AreEqual(3, stair.Deck.Count);
            Assert.AreEqual(3, stair.Landings.Count);
        }

        [Test]
        public void FloorTooShallowForALandingTakesTheStairWithout()
        {
            // Rows 2 to 11 in front of the keep: room for eight flights and their feet, not a landing too.
            RoomFootprint ground = GroundAround(new RectInt(0, 2, 20, 18));
            var gate = new Vector2Int(8, KeepRow - 1);

            Assert.IsNull(KeepApproach.For(0, ground, gate, North, Levels, IsKeep, Vector2.zero));
            Gallery stair = KeepApproach.For(1, ground, gate, North, Levels, IsKeep, Vector2.zero);

            Assert.IsNotNull(stair);
            Assert.AreEqual(3, stair.Deck.Count);
            Assert.AreEqual(0, stair.Landings.Count);
        }

        [Test]
        public void ABroadStairNeedsTheKeepBehindItsWholeTopRow()
        {
            RoomFootprint ground = GroundAround(new RectInt(0, 0, 20, 20));
            // The keep's south-west corner column: the tile west of it has no keep behind it.
            var gate = new Vector2Int(Keep.xMin, KeepRow - 1);

            Assert.IsNull(KeepApproach.For(0, ground, gate, North, Levels, IsKeep, Vector2.zero));
            Gallery narrow = KeepApproach.For(2, ground, gate, North, Levels, IsKeep, Vector2.zero);

            Assert.IsNotNull(narrow, "a tile wide still fits");
            Assert.AreEqual(1, narrow.Deck.Count);
        }

        [Test]
        public void NoApproachFitsAShallowFloorButTheStairAlongTheFaceDoes()
        {
            // Four rows in front of the keep: no straight climb of a deck fits.
            RoomFootprint ground = GroundAround(new RectInt(0, 8, 20, 12));
            var gate = new Vector2Int(9, KeepRow - 1);

            for (int shape = 0; shape < KeepApproach.ShapeCount - 1; shape++)
                Assert.IsNull(KeepApproach.For(shape, ground, gate, North, Levels, IsKeep, Vector2.zero), $"shape {shape}");
            Gallery along = KeepApproach.For(KeepApproach.ShapeCount - 1, ground, gate, North, Levels, IsKeep, Vector2.zero);

            Assert.IsNotNull(along, "the stair along the keep's face");
            Assert.IsFalse(along.Approaches);
        }
    }
}
