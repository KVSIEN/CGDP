using NUnit.Framework;
using UnityEngine;
using CGD.Level;

namespace CGD.Tests
{
    // What a camera sees through a doorway box (PortalView): a camera at the origin looking down +z,
    // 60° tall and square, seeing out to 100 m.
    public class PortalViewTests
    {
        private PortalView _view;

        [SetUp]
        public void Look()
        {
            Matrix4x4 worldToCamera = Matrix4x4.Scale(new Vector3(1f, 1f, -1f)) * Matrix4x4.identity;
            _view = new PortalView();
            _view.Set(Matrix4x4.Perspective(60f, 1f, 0.3f, 100f) * worldToCamera, 100f);
        }

        private static Bounds Box(float x, float y, float z, float size = 1f) => new(new Vector3(x, y, z), Vector3.one * size);

        [Test]
        public void ABoxAheadIsSeenAndCoversAPartOfTheScreen()
        {
            Assert.That(_view.TryNarrow(Box(0f, 0f, 10f), ScreenRect.Full, out ScreenRect seen), Is.True);

            Assert.That(seen.MinX, Is.LessThan(0f));
            Assert.That(seen.MaxX, Is.GreaterThan(0f));
            Assert.That(ScreenRect.Full.Contains(seen), Is.True);
            Assert.That(seen.MaxX - seen.MinX, Is.LessThan(0.5f));
        }

        [TestCase(50f, 0f, 10f)]    // far off to the side
        [TestCase(0f, 0f, -10f)]    // behind the camera
        [TestCase(0f, 0f, 200f)]    // past the far plane
        public void ABoxOutOfViewIsNotSeen(float x, float y, float z) =>
            Assert.That(_view.TryNarrow(Box(x, y, z), ScreenRect.Full, out _), Is.False);

        [Test]
        public void ABoxAroundTheCameraIsSeenAndNarrowsNothing()
        {
            var within = new ScreenRect(-0.2f, -0.2f, 0.3f, 0.4f);

            Assert.That(_view.TryNarrow(Box(0f, 0f, 0f, 2f), within, out ScreenRect seen), Is.True);

            Assert.That(seen.MinX, Is.EqualTo(within.MinX));
            Assert.That(seen.MaxY, Is.EqualTo(within.MaxY));
        }

        [Test]
        public void ABoxOutsideThePartStillOpenIsNotSeen()
        {
            // Straight ahead lands mid-screen; only the far right of the screen is open.
            var rightEdge = new ScreenRect(0.8f, -1f, 1f, 1f);

            Assert.That(_view.TryNarrow(Box(0f, 0f, 10f), rightEdge, out _), Is.False);
        }
    }
}
