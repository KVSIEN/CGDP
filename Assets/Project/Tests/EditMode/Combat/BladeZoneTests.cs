using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using CGD.Combat;

namespace CGD.Tests
{
    // A blade's sweet and weak spots: the zone a hit lands in along the blade sets its damage,
    // and the game-wide Sweet Spots rule can switch every profile off.
    public class BladeZoneTests
    {
        private const string EdgePath = "Assets/Project/Data/Combat/BladeProfiles/ArmingSwordEdgeBladeProfile.asset";

        [TearDown]
        public void TearDown()
        {
            if (CombatRuleset.Rules != null) Object.DestroyImmediate(CombatRuleset.Rules);
            CombatRuleset.Rules = null;
        }

        private static BladeProfile Edge()
        {
            var edge = AssetDatabase.LoadAssetAtPath<BladeProfile>(EdgePath);
            Assert.IsNotNull(edge, $"Missing blade profile at {EdgePath}");
            return edge;
        }

        private static void SetSweetSpots(bool on)
        {
            var rules = ScriptableObject.CreateInstance<CombatRules>();
            var serialized = new SerializedObject(rules);
            serialized.FindProperty("_sweetSpots").boolValue = on;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            CombatRuleset.Rules = rules;
        }

        [Test]
        public void TheArmingSwordsTipBitesAndItsHiltIsWeak()
        {
            BladeProfile edge = Edge();
            Assert.Greater(BladeProfile.Multiplier(edge, 0.9f), 1f);
            Assert.Less(BladeProfile.Multiplier(edge, 0.1f), 1f);
            Assert.AreEqual(1f, BladeProfile.Multiplier(edge, 0.5f));
        }

        [Test]
        public void SweetSpotsOffMakeEveryBladeHitAlike()
        {
            SetSweetSpots(false);
            Assert.IsFalse(CombatRuleset.SweetSpots);
            Assert.AreEqual(1f, BladeProfile.Multiplier(Edge(), 0.9f));
            Assert.AreEqual(1f, BladeProfile.Multiplier(Edge(), 0.1f));
        }

        [Test]
        public void WithoutRulesOrAProfileTheDefaultsHold()
        {
            Assert.IsTrue(CombatRuleset.SweetSpots, "With no rules registered every mechanic is on");
            Assert.AreEqual(1f, BladeProfile.Multiplier(null, 0.9f));
        }

        private static readonly BladeZone[] TipAndHilt =
        {
            new(0.7f, 1f, 1.25f),
            new(0f, 0.2f, 0.6f),
        };

        [TestCase(0.9f, 1.25f)]
        [TestCase(0.1f, 0.6f)]
        [TestCase(0.5f, 1f)]
        public void TheZoneAHitLandsInSetsItsDamage(float along, float expected)
        {
            Assert.AreEqual(expected, BladeZone.DamageAt(TipAndHilt, along), 1e-5f);
        }

        [Test]
        public void NoZonesHitAlike()
        {
            Assert.AreEqual(1f, BladeZone.DamageAt(null, 0.9f));
            Assert.AreEqual(1f, BladeZone.DamageAt(new BladeZone[0], 0.9f));
        }

        [Test]
        public void TheFirstOverlappingZoneWins()
        {
            BladeZone[] zones = { new(0.5f, 1f, 2f), new(0.8f, 1f, 3f) };
            Assert.AreEqual(2f, BladeZone.DamageAt(zones, 0.9f));
        }

        [Test]
        public void AlongMeasuresFromTheNearEnd()
        {
            var blade = SwingBlade.At(Vector3.zero, Quaternion.identity, new SwingPose(0f), 1f, 3f);
            Assert.AreEqual(0f,   blade.Along(new Vector3(0f, 0f, 0.5f)), 1e-5f);
            Assert.AreEqual(0.5f, blade.Along(new Vector3(0.3f, 0f, 2f)), 1e-5f);
            Assert.AreEqual(1f,   blade.Along(new Vector3(0f, 0f, 9f)), 1e-5f);
        }
    }
}
