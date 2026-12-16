using NUnit.Framework;
using UnityEngine;
using CGD.Level;

namespace CGD.Tests
{
    // When RoomCuller repeats its portal walk (ViewChangeGate).
    public class ViewChangeGateTests
    {
        private ViewChangeGate _gate;

        [SetUp]
        public void Make() => _gate = new ViewChangeGate(0.1f, 1f, 0.5f);

        private bool Look(Vector3 position, float yaw = 0f, float fov = 70f, int room = 0) =>
            _gate.HasChanged(position, Quaternion.Euler(0f, yaw, 0f), fov, room);

        [Test]
        public void The_first_view_counts_as_changed()
        {
            Assert.IsTrue(Look(Vector3.zero));
        }

        [Test]
        public void A_view_that_barely_moved_is_not_a_change()
        {
            Look(Vector3.zero);

            Assert.IsFalse(Look(new Vector3(0.05f, 0f, 0f), yaw: 0.5f, fov: 70.2f));
        }

        [Test]
        public void Small_moves_do_not_add_up_against_the_last_checked_view()
        {
            Look(Vector3.zero);
            Look(new Vector3(0.06f, 0f, 0f));

            Assert.IsTrue(Look(new Vector3(0.12f, 0f, 0f)));
        }

        [TestCase(0.5f, 0f, 70f, 0)]   // moved
        [TestCase(0f, 5f, 70f, 0)]     // turned
        [TestCase(0f, 0f, 80f, 0)]     // zoomed
        [TestCase(0f, 0f, 70f, 3)]     // the player changed room
        public void Any_real_change_is_a_change(float x, float yaw, float fov, int room)
        {
            Look(Vector3.zero);

            Assert.IsTrue(Look(new Vector3(x, 0f, 0f), yaw, fov, room));
        }

        [Test]
        public void Invalidate_makes_the_next_view_a_change()
        {
            Look(Vector3.zero);
            _gate.Invalidate();

            Assert.IsTrue(Look(Vector3.zero));
        }
    }
}
