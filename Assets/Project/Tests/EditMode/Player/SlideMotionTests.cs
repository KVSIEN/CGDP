using NUnit.Framework;
using UnityEngine;
using CGD.Player;

namespace CGD.Tests
{
    public class SlideMotionTests
    {
        private PlayerMovementSettings _settings;
        private SlideMotion _slide;

        [SetUp]
        public void SetUp()
        {
            _settings = ScriptableObject.CreateInstance<PlayerMovementSettings>();
            _slide = new SlideMotion(_settings);
        }

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(_settings);

        [Test]
        public void ASlideNeedsMostOfASprint()
        {
            Assert.That(_slide.CanStart(_settings.SprintSpeed, 1f), Is.True);
            Assert.That(_slide.CanStart(_settings.WalkSpeed, 1f), Is.False);
        }

        [Test]
        public void ItLaunchesFasterThanASprintAlongTheWayYouWereGoing()
        {
            Vector3 launch = _slide.Start(Vector3.right * _settings.SprintSpeed, Vector3.forward, 1f);
            Assert.That(launch.normalized, Is.EqualTo(Vector3.right));
            Assert.That(launch.magnitude, Is.EqualTo(_settings.SprintSpeed + _settings.SlideBoost).Within(0.001f));
            Assert.That(_slide.IsActive, Is.True);
        }

        [Test]
        public void StandingStillItLaunchesTheWayYouFace()
        {
            Vector3 launch = _slide.Start(Vector3.zero, Vector3.forward, 1f);
            Assert.That(launch.normalized, Is.EqualTo(Vector3.forward));
        }

        [Test]
        public void FrictionIsConstant()
        {
            Vector3 fast = _slide.Step(Vector3.forward * 10f, Vector3.zero, 0.1f);
            Vector3 slow = _slide.Step(Vector3.forward * 4f, Vector3.zero, 0.1f);
            Assert.That(10f - fast.magnitude, Is.EqualTo(4f - slow.magnitude).Within(0.001f));
        }

        [Test]
        public void AHeldDirectionBendsTheSlideWithoutSpeedingItUp()
        {
            Vector3 v = Vector3.forward * 8f;
            for (int i = 0; i < 25; i++) v = _slide.Step(v, Vector3.right, 0.02f);
            Assert.That(v.x, Is.GreaterThan(0f));
            Assert.That(v.magnitude, Is.LessThan(8f));
        }

        [TestCase(0.5f, 8f, true, true, true)]    // still sliding
        [TestCase(0.5f, 0.5f, true, true, false)] // too slow
        [TestCase(0.5f, 8f, false, true, false)]  // crouch let go
        [TestCase(0.5f, 8f, true, false, false)]  // left the ground
        [TestCase(5f, 8f, true, true, false)]     // timer ran out
        public void ItEndsWhenItShould(float seconds, float speed, bool crouchHeld, bool grounded, bool stillActive)
        {
            _slide.Start(Vector3.forward * 8f, Vector3.forward, 1f);
            _slide.Tick(speed, crouchHeld, grounded, seconds);
            Assert.That(_slide.IsActive, Is.EqualTo(stillActive));
        }
    }
}
