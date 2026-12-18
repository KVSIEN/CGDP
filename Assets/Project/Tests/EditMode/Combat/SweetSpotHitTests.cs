using NUnit.Framework;
using UnityEngine;
using CGD.Combat;

namespace CGD.Tests
{
    // A sweet-spot hit stays one through every copy of the hit and reaches the damage report,
    // where feedback reads it.
    public class SweetSpotHitTests
    {
        private GameObject _go;

        [TearDown]
        public void TearDown()
        {
            if (_go != null) Object.DestroyImmediate(_go);
        }

        [Test]
        public void TheFlagSurvivesEveryCopyOfTheHit()
        {
            DamageInfo sweet = new DamageInfo(10f).AsSweetSpot();

            Assert.IsTrue(sweet.IsSweetSpot);
            Assert.IsTrue(sweet.WithDamageScale(2f).IsSweetSpot);
            Assert.IsTrue(sweet.WithOnHitEffects(null).IsSweetSpot);
            Assert.IsTrue(sweet.AsReflected().IsSweetSpot);
            Assert.IsFalse(new DamageInfo(10f).IsSweetSpot);
        }

        [TestCase(true)]
        [TestCase(false)]
        public void TheReportSaysWhetherTheHitWasASweetSpot(bool sweet)
        {
            _go = new GameObject("Dummy");
            var target = _go.AddComponent<Destructible>();
            DamageReport? seen = null;
            void Record(DamageReport report) => seen = report;

            CombatEvents.DamageDealt += Record;
            try
            {
                var hit = new DamageInfo(5f);
                target.TakeDamage(sweet ? hit.AsSweetSpot() : hit);
            }
            finally
            {
                CombatEvents.DamageDealt -= Record;
            }

            Assert.IsTrue(seen.HasValue, "No damage report");
            Assert.AreEqual(sweet, seen.Value.IsSweetSpot);
        }
    }
}
