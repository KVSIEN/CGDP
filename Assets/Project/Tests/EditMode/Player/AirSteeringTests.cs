using NUnit.Framework;
using UnityEngine;
using CGD.Player;

namespace CGD.Tests
{
    public class AirSteeringTests
    {
        private const float Dt = 0.02f;
        private const float Rate = 16f;
        private const float Drag = 0.6f;

        private static Vector3 Run(Vector3 velocity, Vector3 wish, float stance, float takeoff, float seconds)
        {
            for (float t = 0f; t < seconds; t += Dt)
                velocity = AirSteering.Step(velocity, wish, stance, takeoff, Rate, Drag, Dt);
            return velocity;
        }

        [Test]
        public void ASprintJumpKeepsItsSpeedWhileHoldingForward()
        {
            Vector3 v = Run(Vector3.forward * 7.5f, Vector3.forward, stance: 4.5f, takeoff: 7.5f, seconds: 0.6f);
            Assert.That(v.magnitude, Is.EqualTo(7.5f).Within(0.01f));
        }

        [Test]
        public void LettingGoOfTheStickGlidesOnInsteadOfStopping()
        {
            Vector3 v = Run(Vector3.forward * 7.5f, Vector3.zero, stance: 4.5f, takeoff: 7.5f, seconds: 0.5f);
            Assert.That(v.magnitude, Is.GreaterThan(5f));
            Assert.That(v.magnitude, Is.LessThan(7.5f));
        }

        [Test]
        public void SteeringTurnsTheJumpWithoutAddingSpeed()
        {
            Vector3 v = Run(Vector3.forward * 7.5f, Vector3.right, stance: 4.5f, takeoff: 7.5f, seconds: 0.3f);
            Assert.That(v.x, Is.GreaterThan(3f));
            Assert.That(v.magnitude, Is.LessThanOrEqualTo(7.5f + 0.01f));
        }

        [Test]
        public void SpeedPastTheTakeoffSpeedBleedsOffTowardIt()
        {
            Vector3 v = Run(Vector3.forward * 20f, Vector3.zero, stance: 4.5f, takeoff: 4.5f, seconds: 1f);
            Assert.That(v.magnitude, Is.LessThan(6f));
        }

        [Test]
        public void StandingStillAtTakeoffStaysStill()
        {
            Assert.That(Run(Vector3.zero, Vector3.zero, 4.5f, 0f, 0.5f), Is.EqualTo(Vector3.zero));
        }

        [Test]
        public void ARunningJumpIsNeverSlowerThanWalking()
        {
            Vector3 v = Run(Vector3.forward * 2f, Vector3.forward, stance: 4.5f, takeoff: 2f, seconds: 1f);
            Assert.That(v.magnitude, Is.EqualTo(4.5f).Within(0.05f));
        }
    }
}
