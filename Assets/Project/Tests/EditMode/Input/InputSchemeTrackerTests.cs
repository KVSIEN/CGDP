using NUnit.Framework;
using CGD.Input;

namespace CGD.Tests
{
    public class InputSchemeTrackerTests
    {
        [Test]
        public void StartsOnTheGivenSchemeWithNothingToReport()
        {
            var tracker = new InputSchemeTracker(InputScheme.KeyboardMouse);
            Assert.AreEqual(InputScheme.KeyboardMouse, tracker.Current);
            Assert.IsFalse(tracker.ConsumeChange());
        }

        [Test]
        public void APadPressSwitchesToTheControllerOnce()
        {
            var tracker = new InputSchemeTracker(InputScheme.KeyboardMouse);
            tracker.ReportGamepad(GamepadFamily.Xbox);
            tracker.ReportGamepad(GamepadFamily.Xbox);

            Assert.AreEqual(InputScheme.Gamepad, tracker.Current);
            Assert.IsTrue(tracker.ConsumeChange());
            Assert.IsFalse(tracker.ConsumeChange());
        }

        [Test]
        public void ADifferentControllerFamilyCountsAsAChange()
        {
            var tracker = new InputSchemeTracker(InputScheme.Gamepad);
            tracker.ReportGamepad(GamepadFamily.PlayStation);

            Assert.IsTrue(tracker.ConsumeChange());
            Assert.AreEqual(GamepadFamily.PlayStation, tracker.Gamepad);
        }

        [Test]
        public void TheKeyboardKeepsTheLastControllerFamily()
        {
            var tracker = new InputSchemeTracker(InputScheme.Gamepad);
            tracker.ReportGamepad(GamepadFamily.Nintendo);
            tracker.ReportKeyboardMouse();

            Assert.AreEqual(InputScheme.KeyboardMouse, tracker.Current);
            Assert.AreEqual(GamepadFamily.Nintendo, tracker.Gamepad);
        }
    }
}
