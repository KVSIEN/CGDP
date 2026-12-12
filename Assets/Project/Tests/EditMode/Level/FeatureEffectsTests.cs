using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using CGD.Editor;
using CGD.Level;

namespace CGD.Tests
{
    // The sweep's by-feature reading (FeatureEffects): how often a world feature stands, and how the
    // rooms with it differ from those without, compared place by place.
    public class FeatureEffectsTests
    {
        private const string Camp = "Camp (BioCampFeature)";

        private static RoomSweepResult Room(string place, float concealed, params string[] features) =>
            new(place, "BIO · Depths", "seed", new RoomTraitReading(concealed, 0f, 0, default, false), null, 0, 1, default, null,
                features: features);

        private static float? Concealed(List<RoomSweepResult> rooms, out int compared) =>
            FeatureEffects.PairedEffect(rooms, Camp, r => r.Traits.ConcealedShare * 100f, out compared);

        [Test]
        public void RoomsAreComparedWithinTheirPlace()
        {
            var rooms = new List<RoomSweepResult>
            {
                Room("Storage", 0.30f, Camp), Room("Storage", 0.18f), Room("Storage", 0.22f),
                Room("Hangar",  0.60f, Camp), Room("Hangar",  0.50f),
            };
            float? effect = Concealed(rooms, out int compared);
            Assert.AreEqual(2, compared);
            Assert.AreEqual(10f, effect.Value, 0.01f, "ten points more in each place");
        }

        [Test]
        public void AFeatureOnlyInSomePlacesIsNotCreditedWithTheirDifference()
        {
            var rooms = new List<RoomSweepResult>
            {
                Room("Hangar", 0.50f, Camp), Room("Hangar", 0.50f, Camp),
                Room("Closet", 0.10f), Room("Closet", 0.10f),
            };
            Assert.IsNull(Concealed(rooms, out int compared), "no place has rooms both ways");
            Assert.AreEqual(0, compared);
        }

        [Test]
        public void EachFeatureIsCountedByRoomAndByStandAndTheMissNeedsADesign()
        {
            var rooms = new List<RoomSweepResult>
            {
                Room("Storage", 0.3f, Camp, Camp, "Den (BioDenFeature)"), Room("Storage", 0.2f),
                Room("Storage", 0.2f, Camp), Room("Storage", 0.1f),
            };
            List<FeatureEffects.Row> rows = FeatureEffects.Of(rooms);
            Assert.AreEqual(2, rows.Count);
            FeatureEffects.Row camp = rows[0];
            Assert.AreEqual(Camp, camp.Feature, "the most often standing first");
            Assert.AreEqual(2, camp.Rooms);
            Assert.AreEqual(0.5f, camp.Share, 1e-4f);
            Assert.AreEqual(1.5f, camp.PerRoom, 1e-4f, "three stands in two rooms");
            Assert.AreEqual(1, camp.PlacesCompared);
            int miss = System.Array.FindIndex(FeatureEffects.Measures, m => m.Name == "miss");
            Assert.IsNull(camp.Effects[miss], "no design, no miss");
        }
    }
}
