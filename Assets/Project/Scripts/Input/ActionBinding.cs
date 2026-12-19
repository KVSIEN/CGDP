using System;

namespace CGD.Input
{
    // PrimaryPath/SecondaryPath (keyboard and mouse) and GamepadPath are Input System control
    // paths (e.g. "<Keyboard>/g", "<Mouse>/leftButton", "<Gamepad>/buttonSouth") — the same format
    // InputAction.AddBinding expects and InputActionRebindingExtensions.PerformInteractiveRebinding
    // resolves to directly, so no hand-rolled enum-to-path translation is needed anywhere.
    // Mode is how the keyboard and mouse controls fire, GamepadMode how the controller's does:
    // a held key and a clicked stick suit different modes (sprint is Hold on Shift, Toggle on L3).
    [Serializable]
    public struct ActionBinding
    {
        public GameAction Action;
        public string PrimaryPath;
        public string SecondaryPath;
        public InputActionMode Mode;
        public string GamepadPath;
        public InputActionMode GamepadMode;

        public readonly string PathOf(BindingSlot slot) => slot switch
        {
            BindingSlot.Primary   => PrimaryPath,
            BindingSlot.Secondary => SecondaryPath,
            _                     => GamepadPath,
        };

        public readonly InputActionMode ModeOf(InputScheme scheme) =>
            scheme == InputScheme.Gamepad ? GamepadMode : Mode;
    }
}
