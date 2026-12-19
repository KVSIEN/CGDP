namespace CGD.Input
{
    // The device family the player is using right now. Both are always live (a press on either
    // works at once); the active one only decides what the game shows: key or button prompts,
    // the menu cursor, gamepad menu focus and rumble.
    public enum InputScheme { KeyboardMouse, Gamepad }
}
