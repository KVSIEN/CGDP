using NUnit.Framework;
using UnityEngine;
using CGD.Combat;

namespace CGD.Tests
{
    // A blade's sweet and weak spots: the zone a hit lands in along the blade sets its damage.
    public class BladeZoneTests
    {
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
