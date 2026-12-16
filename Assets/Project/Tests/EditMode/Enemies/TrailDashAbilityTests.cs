using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using CGD.Abilities;
using CGD.Combat;

namespace CGD.Tests
{
    // Thruster Dash (a dash event with a trail): dashes through the caster's dasher the way the caster faces,
    // with its own distance, time and trail spacing, and only when the caster can dash and isn't already.
    public class TrailDashAbilityTests
    {
        private DashEvent  _dash;
        private GameObject _zone;
        private GameObject _caster;

        private static void Set(object target, string field, object value) =>
            typeof(DashEvent).GetField(field, BindingFlags.NonPublic | BindingFlags.Instance).SetValue(target, value);

        [SetUp]
        public void SetUp()
        {
            _zone = new GameObject("Zone", typeof(MeshRenderer), typeof(DamageZone));
            _dash = new DashEvent();
            Set(_dash, "_heading", MoveHeading.Facing);
            Set(_dash, "_distance", 7f);
            Set(_dash, "_seconds", 0.3f);
            Set(_dash, "_trailSpacing", 1.2f);
            Set(_dash, "_trailPrefab", _zone);
            _caster = new GameObject("Caster");
            _caster.transform.rotation = Quaternion.Euler(0f, 90f, 0f);
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(_zone);
            Object.DestroyImmediate(_caster);
        }

        [Test]
        public void NeedsACasterThatCanDashAndIsNotAlready()
        {
            Assert.IsFalse(_dash.CanAct(new AbilityContext()));
            Assert.IsTrue(_dash.CanAct(new AbilityContext { Dasher = new FakeDasher() }));
            Assert.IsFalse(_dash.CanAct(new AbilityContext { Dasher = new FakeDasher { IsDashing = true } }));
        }

        [Test]
        public void DashesTheWayItFacesWithItsOwnDistanceTimeAndSpacing()
        {
            var dasher = new FakeDasher();
            _dash.OnEnter(new AbilityActionContext { Caster = new AbilityContext { Dasher = dasher, CasterTransform = _caster.transform } });

            Assert.AreEqual(1, dasher.Asked);
            Assert.That(Vector3.Distance(Vector3.right, dasher.Direction), Is.LessThan(0.001f));
            Assert.AreEqual(7f, dasher.Distance);
            Assert.AreEqual(0.3f, dasher.Seconds);
            Assert.AreEqual(1.2f, dasher.Spacing);
        }
    }
}
