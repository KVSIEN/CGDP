using NUnit.Framework;
using UnityEngine;
using CGD.Combat;

namespace CGD.Tests
{
    // Each source keeps its own armor reduction and the strongest applies, as with slows.
    public class ArmorReductionTests
    {
        private GameObject _go;
        private HealthManager _health;

        [SetUp]
        public void SetUp()
        {
            _go     = new GameObject("Chilled");
            _health = _go.AddComponent<Destructible>();
        }

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(_go);

        [Test]
        public void TheStrongestSourceApplies()
        {
            _health.SetArmorReduction("ice", 0.2f);
            _health.SetArmorReduction("cryo", 0.35f);

            Assert.AreEqual(0.35f, _health.ArmorReductionPercent, 0.0001f);
        }

        [Test]
        public void OneSourceEndingLeavesTheOthers()
        {
            _health.SetArmorReduction("ice", 0.2f);
            _health.SetArmorReduction("cryo", 0.35f);

            _health.SetArmorReduction("cryo", 0f);

            Assert.AreEqual(0.2f, _health.ArmorReductionPercent, 0.0001f);
        }

        [Test]
        public void ASourceReplacesItsOwnReductionAndNeverExceedsAll()
        {
            _health.SetArmorReduction("ice", 0.5f);
            _health.SetArmorReduction("ice", 3f);
            Assert.AreEqual(1f, _health.ArmorReductionPercent);

            _health.SetArmorReduction("ice", 0f);
            _health.SetArmorReduction("never set", 0f);
            Assert.AreEqual(0f, _health.ArmorReductionPercent);
        }
    }
}
