using NUnit.Framework;
using UnityEngine;
using CGD.Combat;

namespace CGD.Tests
{
    // How a projectile's profile moves it: plain flight is unchanged ballistics; drag, thrust, a
    // speed cap, homing, orbiting and bouncing each change only what they say.
    public class ProjectileMotionTests
    {
        private const float Dt = 1f / 60f;

        private ProjectileProfile _profile;
        private readonly ProjectileMotion _motion = new();

        [SetUp]
        public void SetUp() => _profile = ScriptableObject.CreateInstance<ProjectileProfile>();

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(_profile);

        [Test]
        public void APlainRound_FliesTheSameBallisticArcAsBefore()
        {
            _motion.Begin(_profile, new Vector3(0f, 0f, 30f), 9.81f, Vector3.zero, Vector3.zero);
            Vector3 step = Step();

            Vector3 expected = new Vector3(0f, -9.81f * Dt, 30f);
            AssertNear(_motion.Velocity, expected);
            AssertNear(step, expected * Dt);
        }

        [Test]
        public void Weight_ScalesTheLauncherGravityAndAddsItsOwn()
        {
            _profile.Flight.GravityScale = 0f;
            _profile.Flight.ExtraGravity = 4f;
            _motion.Begin(_profile, Vector3.forward * 10f, 9.81f, Vector3.zero, Vector3.zero);
            Step();

            Assert.That(_motion.Velocity.y, Is.EqualTo(-4f * Dt).Within(1e-4f));
        }

        [Test]
        public void Drag_ShedsItsShareOfSpeedEachSecond()
        {
            _profile.Flight.Drag = 1f;
            _motion.Begin(_profile, Vector3.forward * 20f, 0f, Vector3.zero, Vector3.zero);
            Fly(1f);

            Assert.That(_motion.Velocity.magnitude, Is.EqualTo(20f * Mathf.Exp(-1f)).Within(0.05f));
        }

        [Test]
        public void Thrust_AcceleratesUntilItBurnsOut_ThenItCoasts()
        {
            _profile.Flight.Thrust     = 10f;
            _profile.Flight.ThrustTime = 0.5f;
            _motion.Begin(_profile, Vector3.forward * 5f, 0f, Vector3.zero, Vector3.zero);
            Fly(1f);

            Assert.That(_motion.Velocity.magnitude, Is.EqualTo(10f).Within(0.25f));
        }

        [Test]
        public void MaxSpeed_CapsHowFastThrustCanTakeIt()
        {
            _profile.Flight.Thrust   = 100f;
            _profile.Flight.MaxSpeed = 12f;
            _motion.Begin(_profile, Vector3.forward * 5f, 0f, Vector3.zero, Vector3.zero);
            Fly(1f);

            Assert.That(_motion.Velocity.magnitude, Is.EqualTo(12f).Within(1e-3f));
        }

        [Test]
        public void Homing_TurnsTowardItsTargetNoFasterThanItsTurnRate()
        {
            _profile.Homing.TurnRate = 90f;
            _motion.Begin(_profile, Vector3.forward * 10f, 0f, Vector3.zero, Vector3.zero);
            _motion.Step(Dt, 1f, Vector3.zero, Vector3.zero, true, new Vector3(10f, 0f, 0f));

            Assert.That(Vector3.Angle(Vector3.forward, _motion.Velocity), Is.EqualTo(90f * Dt).Within(1e-3f));
            Assert.That(_motion.Velocity.x, Is.GreaterThan(0f));
        }

        [Test]
        public void AnOrbit_EasesOutToItsRadiusAndKeepsItsHeight()
        {
            _profile.Orbit.Radius = 3f;
            _profile.Orbit.Rate   = 180f;
            Vector3 anchor   = new Vector3(5f, 0f, 5f);
            Vector3 position = anchor + new Vector3(1f, 1.5f, 0f);
            _motion.Begin(_profile, Vector3.right * 10f, 9.81f, position, anchor);

            for (float t = 0f; t < 1f; t += Dt)
                position += _motion.Step(Dt, t, position, anchor, false, default);

            Vector3 offset = position - anchor;
            Assert.That(new Vector2(offset.x, offset.z).magnitude, Is.EqualTo(3f).Within(1e-3f));
            Assert.That(offset.y, Is.EqualTo(1.5f).Within(1e-4f));
            Assert.That(_motion.Orbiting, Is.True);
        }

        [Test]
        public void AnOrbitWithADuration_ReleasesAlongItsCircleAtLaunchSpeed()
        {
            _profile.Orbit.Radius   = 2f;
            _profile.Orbit.Rate     = 90f;
            _profile.Orbit.Duration = 0.5f;
            Vector3 position = new Vector3(2f, 0f, 0f);
            _motion.Begin(_profile, Vector3.forward * 8f, 0f, position, Vector3.zero);

            float t = 0f;
            for (; t < 0.5f; t += Dt) position += _motion.Step(Dt, t, position, Vector3.zero, false, default);
            _motion.Step(Dt, t, position, Vector3.zero, false, default);

            Vector3 radial = new Vector3(position.x, 0f, position.z).normalized;
            Assert.That(_motion.Orbiting, Is.False);
            Assert.That(_motion.Velocity.magnitude, Is.EqualTo(8f).Within(1e-3f));
            Assert.That(Vector3.Dot(radial, _motion.Velocity.normalized), Is.EqualTo(0f).Within(0.05f));
        }

        [Test]
        public void ABounce_ReflectsAndKeepsItsShareOfSpeed()
        {
            _profile.Contact.Bounciness = 0.5f;
            _motion.Begin(_profile, new Vector3(0f, -10f, 10f), 0f, Vector3.zero, Vector3.zero);

            Assert.That(_motion.TryBounce(Vector3.up, 1f), Is.True);
            AssertNear(_motion.Velocity, new Vector3(0f, 5f, 5f));
        }

        [Test]
        public void ABounceTooSlowToCarryOn_IsRefused()
        {
            _profile.Contact.Bounciness = 0.1f;
            _motion.Begin(_profile, new Vector3(0f, -5f, 0f), 0f, Vector3.zero, Vector3.zero);

            Assert.That(_motion.TryBounce(Vector3.up, 1f), Is.False);
            AssertNear(_motion.Velocity, new Vector3(0f, -5f, 0f));
        }

        [Test]
        public void Spiral_RollsAroundItsFlightWhileFacingIt()
        {
            _profile.Spin.Facing = ProjectileSpin.Mode.Spiral;
            _profile.Spin.Rate   = 90f;
            _motion.Begin(_profile, Vector3.forward * 10f, 0f, Vector3.zero, Vector3.zero);

            Quaternion facing = _motion.Facing(Quaternion.identity, 1f);
            AssertNear(facing * Vector3.forward, Vector3.forward);
            AssertNear(facing * Vector3.up, Vector3.left);
        }

        private Vector3 Step() => _motion.Step(Dt, 0f, Vector3.zero, Vector3.zero, false, default);

        private void Fly(float seconds)
        {
            for (float t = 0f; t < seconds - Dt * 0.5f; t += Dt)
                _motion.Step(Dt, t, Vector3.zero, Vector3.zero, false, default);
        }

        private static void AssertNear(Vector3 actual, Vector3 expected) =>
            Assert.That(Vector3.Distance(actual, expected), Is.LessThan(1e-3f), $"{actual} vs {expected}");
    }
}
