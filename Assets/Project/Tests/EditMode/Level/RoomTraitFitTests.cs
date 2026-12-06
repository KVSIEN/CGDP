using NUnit.Framework;
using UnityEngine;
using CGD.Core;
using CGD.Level;
using CGD.Stealth;
using static CGD.Tests.RoomTestKit;
using Object = UnityEngine.Object;

namespace CGD.Tests
{
    // Generation follows a faction's priorities: concealment props and hazards scale with their
    // 60-30-10 shares, and the try whose mix of traits misses the priorities least is kept.
    public class RoomTraitFitTests
    {
        // A reading of so many units of each trait (RoomTraitMeasure.FullShareOf a unit each).
        private static RoomTraitReading Units(float concealment, float cover, float hazards) =>
            new(concealment * RoomTraitMeasure.ConcealmentFullShare, 0f, 0, default, false,
                cover * RoomTraitMeasure.CoverFullShare, hazards * RoomTraitMeasure.HazardFullShare);

        private static readonly RoomTraitPriorities Bio  = new(TraitPriority.High, TraitPriority.Low, TraitPriority.Medium);
        private static readonly RoomTraitPriorities Tech = new(TraitPriority.Medium, TraitPriority.High, TraitPriority.Low);

        [Test]
        public void ARoomOnItsMixAndBudgetFits()
        {
            Assert.AreEqual(0, RoomTraitFit.Miss(Units(0.6f, 0.1f, 0.3f), Bio));
            Assert.AreEqual(0, RoomTraitFit.Miss(Units(0.3f, 0.6f, 0.1f), Tech));
        }

        [Test]
        public void MissCountsLevelsOffTarget()
        {
            Assert.AreEqual(4, RoomTraitFit.Miss(Units(0.6f, 0.1f, 0.3f), Tech), "BIO's mix read as TECH's: High/Low swapped, Medium/Low swapped");
            Assert.AreEqual(1, RoomTraitFit.Miss(Units(0.6f, 0.1f, 0.3f), Bio) + RoomTraitFit.Miss(Units(0.06f, 0.01f, 0.03f), Bio),
                            "the right mix with a tenth of the budget misses only the budget");
        }

        [Test]
        public void TheSameMixFitsWhateverItsTotalWithinTheSlack()
        {
            Assert.AreEqual(0, RoomTraitFit.Miss(Units(1.08f, 0.18f, 0.54f), Bio));
            Assert.AreEqual(0, RoomTraitFit.Miss(Units(0.36f, 0.06f, 0.18f), Bio));
            Assert.AreEqual(1, RoomTraitFit.Miss(Units(3f, 0.5f, 1.5f), Bio), "five times the budget");
        }

        [Test]
        public void AGapIsZeroExactlyWhenNothingMisses()
        {
            RoomTraitPriorities[] wants = { Bio, Tech, new(TraitPriority.Medium, TraitPriority.Medium, TraitPriority.Medium) };
            RoomTraitReading[] readings =
            {
                Units(0.6f, 0.1f, 0.3f),
                Units(0.2f, 0.2f, 0.6f),
                Units(0.45f, 0.35f, 0.2f),     // traits on the edges of their bands
                Units(0f, 0f, 0f),
                Units(4f, 0f, 0f),
            };
            foreach (RoomTraitReading reading in readings)
                foreach (RoomTraitPriorities wanted in wants)
                    Assert.AreEqual(RoomTraitFit.Miss(reading, wanted) == 0, RoomTraitFit.Gap(reading, wanted) == 0f,
                                    $"miss {RoomTraitFit.Miss(reading, wanted)}, gap {RoomTraitFit.Gap(reading, wanted)}");
        }

        [Test]
        public void AGapShrinksAsTheMixNearsItsTarget()
        {
            float previous = float.MaxValue;
            foreach (float cover in new[] { 0f, 0.15f, 0.25f, 0.4f })   // toward TECH's mix: its cover past 45%, its budget past half
            {
                float gap = RoomTraitFit.Gap(Units(0.3f, cover, 0.1f), Tech);
                Assert.Less(gap, previous, $"{cover} units of cover");
                previous = gap;
            }
            Assert.AreEqual(0f, previous);
        }

        [Test]
        public void HazardsAreLeftOutForADesignThatPlacesNone()
        {
            RoomTraitReading noHazards = Units(0.6f, 0.3f, 0f);
            Assert.Greater(RoomTraitFit.Miss(noHazards, Bio), 0);
            Assert.AreEqual(RoomTraitFit.Miss(noHazards, Bio, countHazards: false) + 1, RoomTraitFit.Miss(noHazards, Bio));
        }

        [Test]
        public void ALevelIsTheWholePartOfItsPosition()
        {
            RoomTraitReading[] readings =
            {
                Units(0.6f, 0.1f, 0.3f), Units(0.2f, 0.2f, 0.6f), Units(0.45f, 0.35f, 0.2f), Units(1f, 1f, 1f), Units(0f, 0f, 0f),
            };
            foreach (RoomTraitReading reading in readings)
                foreach (RoomTrait trait in new[] { RoomTrait.Concealment, RoomTrait.Cover, RoomTrait.Hazards })
                {
                    float position = reading.PositionOf(trait);
                    Assert.GreaterOrEqual(position, 0f);
                    Assert.Less(position, 3f);
                    Assert.AreEqual((int)Mathf.Floor(position), (int)reading.LevelOf(trait));
                }
        }

        [Test]
        public void ABareStructureIsJudgedOnItsCoverAlone()
        {
            Assert.AreEqual(0, RoomTraitFit.Miss(Units(0f, 0.6f, 0f), Tech, countProps: false), "TECH's share of cover");
            Assert.AreEqual(1, RoomTraitFit.Miss(Units(0f, 0.6f, 0f), Bio, countProps: false), "six times BIO's tenth");
        }

        [Test]
        public void TheFirstTryIsTheRoomsOwnSeed()
        {
            Seed seed = Seed.From(42);
            Assert.AreEqual(seed, RoomTraitFit.Try(seed, 0));
            Assert.AreNotEqual(seed, RoomTraitFit.Try(seed, 1));
            Assert.AreNotEqual(RoomTraitFit.Try(seed, 1), RoomTraitFit.Try(seed, 2));
        }

        [Test]
        public void OnlyRoomsWithEnemiesAreFightRooms()
        {
            Assert.IsFalse(RoomTraitFit.IsFightRoom(null));
            Assert.IsFalse(RoomTraitFit.IsFightRoom(new RoomContentRule { EnemyCount = new IntRange(0, 0) }));
            Assert.IsTrue(RoomTraitFit.IsFightRoom(new RoomContentRule { EnemyCount = new IntRange(0, 2) }));
        }

        [Test]
        public void ACopyCanBeFurnishedWithoutTouchingTheOriginal()
        {
            RoomStructure room = Room(8, 8, new Vector2Int(7, 4));
            RoomStructure copy = room.Copy();

            Assert.IsTrue(copy.TryClaim(new[] { new Vector2Int(1, 1) }, RoomTileTags.Prop));
            Assert.IsTrue(copy.Has(new Vector2Int(1, 1), RoomTileTags.Prop));
            Assert.IsFalse(room.Has(new Vector2Int(1, 1), RoomTileTags.Prop));
            Assert.AreEqual(room.Entrances.Count, copy.Entrances.Count);
            Assert.AreEqual(TilesWith(room, RoomTileTags.Walkway), TilesWith(copy, RoomTileTags.Walkway));
        }

        [TestCase(TraitPriority.Low, 1)]
        [TestCase(TraitPriority.Medium, 4)]
        [TestCase(TraitPriority.High, 8)]
        public void ConcealmentPropsScaleWithTheConcealmentPriority(TraitPriority priority, int wanted)
        {
            var patch = new GameObject("Patch", typeof(BoxCollider), typeof(ConcealmentZone));
            try
            {
                RoomStructure room = Room(12, 12, new Vector2Int(11, 6));
                var planner = new RoomPropPlanner(room, room.Footprint.Anchor, Seed.From(1).Stream(),
                                                  concealmentScale: ConceptShare.ScaleOf(priority));
                planner.Add(new RoomPropPlacement { Prefabs = new[] { patch }, Count = new IntRange(4, 4), Decor = true });

                Assert.AreEqual(wanted, planner.Outcomes[0].Wanted);
            }
            finally
            {
                Object.DestroyImmediate(patch);
            }
        }

        [Test]
        public void WhatARoomTypeNeedsKeepsItsConcealment()
        {
            var patch = new GameObject("Patch", typeof(BoxCollider), typeof(ConcealmentZone));
            try
            {
                RoomStructure room = Room(12, 12, new Vector2Int(11, 6));
                var planner = new RoomPropPlanner(room, room.Footprint.Anchor, Seed.From(1).Stream(), concealmentScale: 0.5f);
                planner.Add(new RoomPropPlacement { Prefabs = new[] { patch }, Count = new IntRange(4, 4), Decor = true }, exactConcealment: true);

                Assert.AreEqual(4, planner.Outcomes[0].Wanted);
            }
            finally
            {
                Object.DestroyImmediate(patch);
            }
        }

        [Test]
        public void OtherPropsIgnoreTheConcealmentPriority()
        {
            RoomStructure room = Room(12, 12, new Vector2Int(11, 6));
            var planner = new RoomPropPlanner(room, room.Footprint.Anchor, Seed.From(1).Stream(), concealmentScale: 1.5f);
            planner.Add(Placement(4, 4));

            Assert.AreEqual(4, planner.Outcomes[0].Wanted);
        }
    }
}
