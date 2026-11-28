using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using CGD.Level;
using static CGD.Tests.RoomTestKit;

namespace CGD.Tests
{
    // Searchable clutter spills what it holds out of its front, so a loose piece is turned until
    // its front faces open floor (PropPlacementRules.OpenFacing).
    public class SearchableFacingTests
    {
        private static PropPlacementRules Rules(RoomStructure room) =>
            new(room, new Vector2(3f, 3f), new SightlineMap(room), new RouteMap(room),
                new Dictionary<string, List<RectInt>>(), new List<RectInt>());

        [Test]
        public void APieceFacingAWallIsTurnedAQuarterAtATime()
        {
            RoomStructure room = Room(6, 6, new Vector2Int(5, 3));
            PropPlacementRules rules = Rules(room);

            Assert.AreEqual(370f, rules.OpenFacing(new Vector2Int(0, 2), 280f), 1e-3f, "facing the west wall: a quarter turn on, to the north");
            Assert.AreEqual(380f, rules.OpenFacing(new Vector2Int(0, 0), 200f), 1e-3f, "in the south-west corner: two quarter turns on");
            Assert.AreEqual(100f, rules.OpenFacing(new Vector2Int(2, 2), 100f), 1e-3f, "open floor all round: as it was");
        }

        [Test]
        public void AColumnInFrontCountsAsAWall()
        {
            RoomStructure room = Room(6, 6, new Vector2Int(5, 3));
            Assert.IsTrue(room.TryAddPillar(new Vector2(1.5f, 2.5f), 0.8f, null));
            PropPlacementRules rules = Rules(room);

            Assert.AreEqual(90f, rules.OpenFacing(new Vector2Int(1, 1), 0f), 1e-3f, "the column north of it turns it east");
        }
    }
}
