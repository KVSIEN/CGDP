using UnityEngine.InputSystem;

namespace CGD.Input
{
    // Feeds an InputSchemeTracker from Input System devices: keyboards and mice are one scheme,
    // gamepads the other, sorted into the family whose button names prompts use. Devices that
    // are neither (touch, pens, flight sticks) are ignored. Sticks report every frame they're
    // pushed, so the last pad's family is cached instead of looked up again.
    public sealed class InputDeviceClassifier
    {
        private readonly InputSchemeTracker _tracker;
        private int           _lastGamepadId = InputDevice.InvalidDeviceId;
        private GamepadFamily _lastFamily;

        public InputDeviceClassifier(InputSchemeTracker tracker) => _tracker = tracker;

        public void Report(InputDevice device)
        {
            switch (device)
            {
                case Gamepad:
                    _tracker.ReportGamepad(FamilyOf(device));
                    break;
                case Keyboard:
                case Mouse:
                    _tracker.ReportKeyboardMouse();
                    break;
            }
        }

        private GamepadFamily FamilyOf(InputDevice device)
        {
            if (device.deviceId == _lastGamepadId) return _lastFamily;
            _lastGamepadId = device.deviceId;
            _lastFamily    = LayoutFamily(device.layout);
            return _lastFamily;
        }

        // By layout name rather than device class, so it needs no platform-specific assemblies:
        // DualSense derives from the DualShock layout; the Switch Pro layout only exists where
        // the platform supports it, and an unknown layout simply doesn't match.
        private static GamepadFamily LayoutFamily(string layout)
        {
            if (InputSystem.IsFirstLayoutBasedOnSecond(layout, "DualShockGamepad")) return GamepadFamily.PlayStation;
            if (InputSystem.IsFirstLayoutBasedOnSecond(layout, "SwitchProControllerHID")) return GamepadFamily.Nintendo;
            return GamepadFamily.Xbox;
        }
    }
}
