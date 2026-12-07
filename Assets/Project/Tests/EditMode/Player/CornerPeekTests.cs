using NUnit.Framework;
using UnityEngine;
using CGD.Player;

namespace CGD.Tests
{
    // The corner lean's timing and limits, against a scripted probe: it leans toward the open
    // side, holds through a flicker, never flips straight to the other side, eases back when
    // something moves in beside the eye and never lets the eye get closer than EyeRadius to it.
    public class CornerPeekTests
    {
        private const float Frame = 1f / 60f;

        private CornerPeekTuning _tuning;
        private FakeProbe        _probe;
        private CornerPeek       _peek;

        [SetUp]
        public void SetUp()
        {
            _tuning = new CornerPeekTuning();
            _probe  = new FakeProbe();
            _peek   = new CornerPeek(_tuning, _probe);
        }

        [Test]
        public void ACornerOnTheRight_LeansRightToTheFullDistance()
        {
            _probe.CornerRight = true;
            Run(1f);

            Assert.That(_peek.EyeOffset.x, Is.EqualTo(_tuning.LeanDistance).Within(0.01f));
            Assert.That(_peek.Roll, Is.LessThan(0f), "leaning right rolls clockwise");
        }

        [Test]
        public void ACornerOnTheLeft_LeansLeft()
        {
            _probe.CornerLeft = true;
            Run(1f);

            Assert.That(_peek.EyeOffset.x, Is.EqualTo(-_tuning.LeanDistance).Within(0.01f));
            Assert.That(_peek.Roll, Is.GreaterThan(0f));
        }

        [Test]
        public void NoCorner_StaysUpright()
        {
            Run(1f);

            Assert.That(_peek.EyeOffset, Is.EqualTo(Vector3.zero));
            Assert.That(_peek.Roll, Is.Zero);
        }

        [Test]
        public void NotAiming_StaysUprightAndLooksForNothing()
        {
            _probe.CornerRight = true;
            Run(1f, aiming: false);

            Assert.That(_peek.EyeOffset, Is.EqualTo(Vector3.zero));
            Assert.That(_probe.Samples, Is.Zero, "no rays while upright and not aiming");
        }

        [Test]
        public void SwitchedOff_StaysUpright()
        {
            _tuning.Enabled    = false;
            _probe.CornerRight = true;
            Run(1f);

            Assert.That(_peek.EyeOffset, Is.EqualTo(Vector3.zero));
        }

        [Test]
        public void ACornerFlickeringOutForAFrame_KeepsTheLean()
        {
            _probe.CornerRight = true;
            Run(1f);

            _probe.CornerRight = false;
            Run(Frame * 3f);
            _probe.CornerRight = true;
            Run(Frame);

            Assert.That(_peek.EyeOffset.x, Is.EqualTo(_tuning.LeanDistance).Within(0.02f));
        }

        [Test]
        public void ACornerGoneLongerThanTheHold_StraightensUp()
        {
            _probe.CornerRight = true;
            Run(1f);

            _probe.CornerRight = false;
            Run(_tuning.HoldTime + 1f);

            Assert.That(_peek.EyeOffset, Is.EqualTo(Vector3.zero));
            Assert.That(_peek.Roll, Is.Zero);
        }

        [Test]
        public void LettingGoOfAim_StraightensUpWithoutWaitingForTheHold()
        {
            _probe.CornerRight = true;
            Run(1f);

            Run(_tuning.SmoothTime * 8f, aiming: false);

            Assert.That(_peek.EyeOffset, Is.EqualTo(Vector3.zero));
        }

        [Test]
        public void TheOtherSideQualifying_DoesNotFlipBeforeTheHoldRunsOut()
        {
            _probe.CornerRight = true;
            Run(1f);

            _probe.CornerRight = false;
            _probe.CornerLeft  = true;
            Run(_tuning.HoldTime * 0.5f);

            Assert.That(_peek.EyeOffset.x, Is.GreaterThan(0f), "still leaning right during the hold");

            Run(_tuning.HoldTime + 1f);
            Assert.That(_peek.EyeOffset.x, Is.EqualTo(-_tuning.LeanDistance).Within(0.01f));
        }

        [Test]
        public void BothSidesQualifying_KeepsTheCurrentSide()
        {
            _probe.CornerRight = true;
            Run(1f);

            _probe.CornerLeft = true;
            Run(1f);

            Assert.That(_peek.EyeOffset.x, Is.EqualTo(_tuning.LeanDistance).Within(0.01f));
        }

        [Test]
        public void SomethingMovingInBesideTheEye_EasesTheLeanBack()
        {
            _probe.CornerRight = true;
            Run(1f);

            // A body steps in 0.5 m to the right: the lean should settle at 0.5 - padding,
            // getting there smoothly rather than in one jump.
            _probe.GapRight = 0.5f;
            float before = _peek.EyeOffset.x;
            Run(Frame);
            float firstStep = before - _peek.EyeOffset.x;
            Run(1f);

            Assert.That(firstStep, Is.LessThan(0.05f), "no snap on the first frame");
            Assert.That(_peek.EyeOffset.x, Is.EqualTo(0.5f - _tuning.WallPadding).Within(0.01f));
        }

        [Test]
        public void SomethingRightBesideTheEye_NeverLetsItCloserThanTheEyeRadius()
        {
            _probe.CornerRight = true;
            Run(1f);

            // Lurches to 0.15 m in a single frame — faster than any easing.
            _probe.GapRight = 0.15f;
            Run(Frame);

            Assert.That(_peek.EyeOffset.x, Is.LessThanOrEqualTo(0.15f - _tuning.EyeRadius + 1e-4f));
        }

        [Test]
        public void ABodyPassingBesideTheEye_LetsTheLeanReturnSmoothly()
        {
            _probe.CornerRight = true;
            Run(1f);
            _probe.GapRight = 0.4f;
            Run(1f);

            _probe.GapRight = Mathf.Infinity;
            float before = _peek.EyeOffset.x;
            Run(Frame);

            Assert.That(_peek.EyeOffset.x - before, Is.LessThan(0.05f), "no jump back out");
            Run(1f);
            Assert.That(_peek.EyeOffset.x, Is.EqualTo(_tuning.LeanDistance).Within(0.01f));
        }

        [Test]
        public void TheLean_StaysWithinTheLeanDistanceAndRoll()
        {
            _probe.CornerRight = true;
            for (int i = 0; i < 120; i++)
            {
                _peek.Tick(Vector3.zero, 0f, true, Frame);
                Assert.That(_peek.EyeOffset.magnitude, Is.LessThanOrEqualTo(_tuning.LeanDistance + 1e-4f));
                Assert.That(Mathf.Abs(_peek.Roll), Is.LessThanOrEqualTo(_tuning.Roll + 1e-4f));
            }
        }

        private void Run(float seconds, bool aiming = true)
        {
            int frames = Mathf.Max(1, Mathf.RoundToInt(seconds / Frame));
            for (int i = 0; i < frames; i++) _peek.Tick(Vector3.zero, 0f, aiming, Frame);
        }

        private sealed class FakeProbe : ICornerProbe
        {
            public bool  CornerLeft;
            public bool  CornerRight;
            public float GapLeft  = Mathf.Infinity;
            public float GapRight = Mathf.Infinity;
            public int   Samples;

            public CornerSample Sample(Vector3 eye, float yaw, bool lookForCorners)
            {
                Samples++;
                return new CornerSample(Vector3.right, GapLeft, GapRight,
                                        lookForCorners && CornerLeft, lookForCorners && CornerRight);
            }
        }
    }
}
