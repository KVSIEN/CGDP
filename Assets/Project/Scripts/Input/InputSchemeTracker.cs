namespace CGD.Input
{
    // Which device the player is on: the scheme of the last device that did something
    // meaningful (a press, a stick pushed past a deadzone, the mouse moved a few pixels).
    // Reports can arrive from Input System callbacks mid-update; the owner applies a change at
    // one point in its frame through ConsumeChange, so everything reacts in the same frame.
    public sealed class InputSchemeTracker
    {
        private bool _changed;

        public InputSchemeTracker(InputScheme initial) => Current = initial;

        public InputScheme   Current { get; private set; }
        // The family of the controller used last, kept while on keyboard and mouse.
        public GamepadFamily Gamepad { get; private set; }

        public void ReportKeyboardMouse() => Apply(InputScheme.KeyboardMouse, Gamepad);

        public void ReportGamepad(GamepadFamily family) => Apply(InputScheme.Gamepad, family);

        // True once after the scheme or the controller family changed.
        public bool ConsumeChange()
        {
            bool changed = _changed;
            _changed = false;
            return changed;
        }

        private void Apply(InputScheme scheme, GamepadFamily family)
        {
            if (scheme == Current && family == Gamepad) return;
            Current  = scheme;
            Gamepad  = family;
            _changed = true;
        }
    }
}
