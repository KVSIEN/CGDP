using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using CGD.Core;
using CGD.Factions;
using CGD.Level;

namespace CGD.Tests
{
    // Checks the shipped faction data: every faction is built by a complete design, and every
    // prop a dressing places is a real prefab of the right kind. Guards against broken references
    // and a decoration that would block the way (or furniture you could walk through).
    public class FactionDesignAssetTests
    {
        private const string SettingsPath = "Assets/Project/Data/Level/DefaultLevelBuildSettings.asset";

        private static LevelBuildSettings Settings()
        {
            var settings = AssetDatabase.LoadAssetAtPath<LevelBuildSettings>(SettingsPath);
            Assert.IsNotNull(settings, $"Missing {SettingsPath}");
            return settings;
        }

        private static T Load<T>(string path) where T : Object
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            Assert.IsNotNull(asset, $"Missing {path}");
            return asset;
        }

        [TestCase("Tech")]
        [TestCase("Bio")]
        [TestCase("Void")]
        public void EveryFactionHasACompleteDesign(string name)
        {
            var faction = Load<FactionDefinition>($"Assets/Project/Data/Factions/{name}Faction.asset");
            FactionDesign design = Settings().DesignFor(faction);

            Assert.IsNotNull(design, $"{name} has no design in the level build settings");
            Assert.Greater(design.Structure.Count, 0, $"{name} builds no structure");
            foreach (RoomStructureRule rule in design.Structure) Assert.IsNotNull(rule, $"{name} lists a missing structure rule");
            Assert.IsNotNull(design.Dressing, $"{name} has no dressing of its own");

            var cover = Load<RoomDressing>("Assets/Project/Data/Level/Dressing/CombatCoverRoomDressing.asset");
            var loot = Load<RoomDressing>("Assets/Project/Data/Level/Dressing/LootRoomDressing.asset");
            var stealth = Load<RoomDressing>("Assets/Project/Data/Level/Dressing/StealthRoomDressing.asset");
            Assert.AreNotSame(cover, design.Dress(cover), $"{name} has no version of the combat cover");
            Assert.AreNotSame(loot, design.Dress(loot), $"{name} has no version of the loot dressing");
            Assert.AreNotSame(stealth, design.Dress(stealth), $"{name} has no version of the stealth dressing");
        }

        // Each leaning is High for one faction, Medium for one and Low for one (60-30-10), and even
        // a Low one shows now and then, so every faction has its barrier, loop and dead end.
        [TestCase("Bio",  TraitPriority.Low,    TraitPriority.Low,    TraitPriority.High,   TraitPriority.Medium)]
        [TestCase("Void", TraitPriority.Medium, TraitPriority.Medium, TraitPriority.Low,    TraitPriority.High)]
        [TestCase("Tech", TraitPriority.High,   TraitPriority.High,   TraitPriority.Medium, TraitPriority.Low)]
        public void EachFactionHasItsLeanings(string faction, TraitPriority highGround, TraitPriority fortification,
                                              TraitPriority loops, TraitPriority deadEnds)
        {
            var design = Load<FactionDesign>($"Assets/Project/Data/Level/Designs/{faction}FactionDesign.asset");
            Assert.AreEqual(highGround,    design.Leanings.HighGround);
            Assert.AreEqual(fortification, design.Leanings.Fortification);
            Assert.AreEqual(loops,         design.Leanings.Loops);
            Assert.AreEqual(deadEnds,      design.Leanings.DeadEnds);
            Assert.IsNotNull(design.EntranceBarrier, $"{faction} fortifies {ConceptShare.Of(fortification):0%} of its doorways with no barrier");
            Assert.IsNotNull(design.Loop, $"{faction} loops {ConceptShare.Of(loops):0%} of its rooms with no loop");
            Assert.IsNotNull(design.DeadEnd, $"{faction} carves dead ends at {ConceptShare.Of(deadEnds):0%} with no dead end");
        }

        // The atmosphere group (ROOM_GENERATION.md › Realities): TECH lit evenly, BIO dappled and
        // VOID dark (Light); BIO overgrown, VOID frosted and TECH bare (Ground cover). A faction
        // that grows anything has the profile to grow, and every faction lights its rooms.
        [TestCase("Tech", TraitPriority.High,   TraitPriority.Low,    false)]
        [TestCase("Bio",  TraitPriority.Medium, TraitPriority.High,   true)]
        [TestCase("Void", TraitPriority.Low,    TraitPriority.Medium, true)]
        public void EachFactionHasItsAtmosphere(string faction, TraitPriority light, TraitPriority groundCover, bool grows)
        {
            var design = Load<FactionDesign>($"Assets/Project/Data/Level/Designs/{faction}FactionDesign.asset");
            Assert.AreEqual(light,       design.Leanings.Light);
            Assert.AreEqual(groundCover, design.Leanings.GroundCover);
            Assert.IsNotNull(design.Lighting, $"{faction} lights {ConceptShare.Of(light):0%} of its floor with no lighting");
            Assert.AreEqual(grows, design.Overgrowth != null, $"{faction}'s overgrowth");
            if (grows) Assert.IsNotNull(design.Overgrowth.Material, $"{faction}'s overgrowth has no look of its own");
        }

        // A fight room's foothold (ROOM_GENERATION.md, section 15) in each faction's own pieces,
        // and only ever by the way in.
        [TestCase("Tech")]
        [TestCase("Bio")]
        [TestCase("Void")]
        public void EveryFactionHasItsOwnFoothold(string name)
        {
            RoomDressing foothold = Settings().FootholdDressing;
            Assert.IsNotNull(foothold, "the level build settings have no foothold dressing");
            var design = Load<FactionDesign>($"Assets/Project/Data/Level/Designs/{name}FactionDesign.asset");

            RoomDressing own = design.Dress(foothold);
            Assert.AreNotSame(foothold, own, $"{name} has no version of the foothold");
            Assert.Greater(own.Props.Count, 0, $"{name}'s foothold places nothing");
            foreach (RoomPropPlacement placement in own.Props)
                Assert.AreEqual(RoomFlowBand.Threshold, placement.Band, $"{own.name} places something outside the threshold");
        }

        [Test]
        public void EveryPlacedPropIsARealPrefabOfTheRightKind()
        {
            var checkedPrefabs = new HashSet<GameObject>();
            foreach (string guid in AssetDatabase.FindAssets("t:RoomDressing"))
            {
                var dressing = AssetDatabase.LoadAssetAtPath<RoomDressing>(AssetDatabase.GUIDToAssetPath(guid));
                foreach (RoomPropPlacement placement in dressing.Props) AssertRightKind(placement, dressing.name, checkedPrefabs);
            }
            Assert.Greater(checkedPrefabs.Count, 10);
        }

        // Every place is furnished (ROOM_GENERATION.md, Furnishing rules), with real prefabs, and
        // its anchor — when it has one — goes down before its furniture.
        [Test]
        public void EveryPlaceIsFurnishedAnchorFirst()
        {
            var checkedPrefabs = new HashSet<GameObject>();
            foreach (RoomFunction function in Settings().Functions)
            {
                // A town is furnished by its buildings' rooms' places, not by props of its own.
                if (function.Landmark != null || function.IsTown || function.name == "JunctionRoomFunction") continue;
                Assert.Greater(function.Props.Count, 0, $"{function.name} has no furniture");
                for (int i = 0; i < function.Props.Count; i++)
                {
                    AssertRightKind(function.Props[i], function.name, checkedPrefabs);
                    if (i > 0 && function.Props[i].Required && !function.Props[i - 1].Required)
                        Assert.Fail($"{function.name}: a required piece comes after optional furniture");
                }
            }
        }

        private static void AssertRightKind(RoomPropPlacement placement, string owner, HashSet<GameObject> checkedPrefabs)
        {
            Assert.Greater(placement.Prefabs.Length, 0, $"{owner} has a placement with no prefab");
            foreach (GameObject prefab in placement.Prefabs)
            {
                Assert.IsNotNull(prefab, $"{owner} places a missing prefab");
                if (!checkedPrefabs.Add(prefab)) continue;

                bool solid = prefab.GetComponentInChildren<Collider>() != null;
                // A trap is walked over, but has a body to shoot.
                if (placement.Decor && RoomTraitMeasure.IsHazard(prefab)) continue;
                if (placement.Decor) Assert.IsFalse(solid, $"{prefab.name} is ground cover but has a collider");
                else Assert.IsTrue(solid, $"{prefab.name} is furniture but has no collider");
            }
        }

        // Each faction leans on its own trait: BIO hides, TECH fights from hard cover, VOID makes
        // the floor itself dangerous. Each is High in one, Medium in one and Low in one, and each
        // trait is High for one faction, Medium for one and Low for one.
        [TestCase("Bio",  TraitPriority.High,   TraitPriority.Low,    TraitPriority.Medium)]
        [TestCase("Void", TraitPriority.Low,    TraitPriority.Medium, TraitPriority.High)]
        [TestCase("Tech", TraitPriority.Medium, TraitPriority.High,   TraitPriority.Low)]
        public void EachFactionHasItsPriorities(string faction, TraitPriority concealment, TraitPriority cover, TraitPriority hazards)
        {
            var design = Load<FactionDesign>($"Assets/Project/Data/Level/Designs/{faction}FactionDesign.asset");
            Assert.AreEqual(concealment, design.Priorities.Of(RoomTrait.Concealment));
            Assert.AreEqual(cover,       design.Priorities.Of(RoomTrait.Cover));
            Assert.AreEqual(hazards,     design.Priorities.Of(RoomTrait.Hazards));
        }

        // Every faction has its own hazards (60-30-10 by its priority: even a Low one is an accent),
        // three kinds each, and every one a RoomHazard, so its rooms read them.
        [TestCase("Bio")]
        [TestCase("Void")]
        [TestCase("Tech")]
        public void EveryFactionPlacesItsHazards(string faction)
        {
            var design = Load<FactionDesign>($"Assets/Project/Data/Level/Designs/{faction}FactionDesign.asset");
            Assert.IsNotNull(design.Hazards, $"{faction} has no hazards");
            Assert.AreEqual(3, design.Hazards.Props.Count, $"{faction} doesn't place a patch, a trap and a totem");
            foreach (RoomPropPlacement placement in design.Hazards.Props)
                foreach (GameObject prefab in placement.Prefabs)
                    Assert.IsTrue(RoomTraitMeasure.IsHazard(prefab), $"{prefab.name} in {faction}'s hazards is no hazard");
        }

        // What still marks a room with its own layout as this faction's: BIO's wall stubs,
        // VOID's folds. TECH adds nothing, to keep its lanes open: its checkpoints inside every
        // doorway (Fortification High) mark its rooms instead.
        [TestCase("Bio", 1)]
        [TestCase("Void", 1)]
        [TestCase("Tech", 0)]
        public void EachFactionAddsItsOwnStructure(string faction, int additions)
        {
            var design = Load<FactionDesign>($"Assets/Project/Data/Level/Designs/{faction}FactionDesign.asset");
            Assert.AreEqual(additions, design.Additions.Count);
            foreach (RoomStructureRule rule in design.Additions) Assert.IsNotNull(rule, $"{faction} adds a missing structure rule");
        }

        // Every place has its layout pattern's structure (ROOM_GENERATION.md, section 2), except
        // those left to the holding faction and the hand-built landmarks.
        [Test]
        public void EveryPlaceBuildsItsPattern()
        {
            var leftToTheFaction = new HashSet<string> { "Park", "Farm", "Junction" };
            foreach (RoomFunction function in Settings().Functions)
            {
                Assert.IsNotNull(function, "the level build settings list a missing room function");
                foreach (RoomStructureRule rule in function.Structure) Assert.IsNotNull(rule, $"{function.name} lists a missing structure rule");
                if (function.Landmark != null || leftToTheFaction.Contains(function.name.Replace("RoomFunction", ""))) continue;
                Assert.Greater(function.Structure.Count, 0, $"{function.name} has no structure of its own");
            }
        }
    }
}
