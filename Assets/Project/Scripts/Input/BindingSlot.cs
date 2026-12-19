namespace CGD.Input
{
    // One of an action's rebindable controls. Primary and Secondary are the keyboard and mouse
    // pair; Gamepad is the controller control that works alongside them. A table that has no
    // controller column (the spectator's) only uses the first two.
    public enum BindingSlot { Primary, Secondary, Gamepad }

    public static class BindingSlots
    {
        public static readonly BindingSlot[] KeyboardMouse = { BindingSlot.Primary, BindingSlot.Secondary };
        public static readonly BindingSlot[] All           = { BindingSlot.Primary, BindingSlot.Secondary, BindingSlot.Gamepad };

        public static InputScheme SchemeOf(this BindingSlot slot) =>
            slot == BindingSlot.Gamepad ? InputScheme.Gamepad : InputScheme.KeyboardMouse;
    }
}
