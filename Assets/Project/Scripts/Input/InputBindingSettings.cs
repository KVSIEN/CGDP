using System;
using System.Collections.Generic;
using UnityEngine;
using CGD.Core;

namespace CGD.Input
{
    // The player's controls: per GameAction a keyboard-and-mouse pair and a controller control,
    // each with its own input mode. Also the channel for which device the player is on right
    // now (set by PlayerInputHandler): HUD key hints and the menus' gamepad focus only hold this
    // asset, so they follow a device switch without a reference to the player.
    [CreateAssetMenu(fileName = "InputBindingSettings", menuName = "CGD/Input/Input Binding Settings")]
    public class InputBindingSettings : BindingTable<GameAction>, IRestoredAfterPlayMode
    {
        private static readonly string[] KeyboardMouseDevices = { "<Keyboard>", "<Mouse>" };
        private static readonly string[] GamepadDevices       = { "<Gamepad>" };

        public List<ActionBinding> Bindings = new();

        [NonSerialized] private InputScheme   _activeScheme;
        [NonSerialized] private GamepadFamily _activeGamepad;

        protected override string SaveKey => "keybindings";

        public override IReadOnlyList<BindingSlot> Slots => BindingSlots.All;

        public override IReadOnlyList<string> DevicesFor(BindingSlot slot) =>
            slot == BindingSlot.Gamepad ? GamepadDevices : KeyboardMouseDevices;

        // The device the player last used, and which controller family it was.
        public InputScheme   ActiveScheme  => _activeScheme;
        public GamepadFamily ActiveGamepad => _activeGamepad;

        public override InputScheme   PromptScheme  => _activeScheme;
        public override GamepadFamily PromptGamepad => _activeGamepad;

        // Escape and Start always open the pause menu (and cancel a rebind), so Pause stays fixed.
        public override bool IsRebindable(GameAction action) => action != GameAction.Pause;

        public override int Count => Bindings.Count;

        public override GameAction ActionAt(int index) => Bindings[index].Action;

        public override string PathAt(int index, BindingSlot slot) => Bindings[index].PathOf(slot);

        public override void SetPath(int index, BindingSlot slot, string path)
        {
            ActionBinding binding = Bindings[index];
            switch (slot)
            {
                case BindingSlot.Primary:   binding.PrimaryPath   = path; break;
                case BindingSlot.Secondary: binding.SecondaryPath = path; break;
                case BindingSlot.Gamepad:   binding.GamepadPath   = path; break;
            }
            Bindings[index] = binding;
        }

        public void SetMode(int index, InputScheme scheme, InputActionMode mode)
        {
            ActionBinding binding = Bindings[index];
            if (scheme == InputScheme.Gamepad) binding.GamepadMode = mode;
            else                               binding.Mode        = mode;
            Bindings[index] = binding;
        }

        protected override string ModeAt(int index, InputScheme scheme) => Bindings[index].ModeOf(scheme).ToString();

        protected override void SetMode(int index, InputScheme scheme, string mode)
        {
            if (Enum.TryParse(mode, out InputActionMode parsed)) SetMode(index, scheme, parsed);
        }

        public bool TryGet(GameAction action, out ActionBinding binding)
        {
            int index = IndexOf(action);
            binding = index >= 0 ? Bindings[index] : default;
            return index >= 0;
        }

        // Called by PlayerInputHandler when the player switches device; prompts redraw.
        internal void SetActiveDevice(InputScheme scheme, GamepadFamily gamepad)
        {
            if (scheme == _activeScheme && gamepad == _activeGamepad) return;
            _activeScheme  = scheme;
            _activeGamepad = gamepad;
            NotifyChanged();
        }

        [ContextMenu("Reset to Defaults")]
        public override void ResetToDefaults()
        {
            // Keyboard plus left/right mouse and the scroll wheel: extra mouse buttons aren't on every mouse.
            // Controller: the usual third-person action layout. Actions without a free button stay
            // unbound there (weapon slots go through Next/Previous Weapon) and can be bound in the menu.
            const InputActionMode Press  = InputActionMode.Pressed;
            const InputActionMode Hold   = InputActionMode.Held;
            const InputActionMode Toggle = InputActionMode.Toggle;

            Bindings = new List<ActionBinding>
            {
                Bind(GameAction.Jump,              "<Keyboard>/space",     Press,  "<Gamepad>/buttonSouth",     Press),
                Bind(GameAction.Sprint,            "<Keyboard>/leftShift", Hold,   "<Gamepad>/leftStickPress",  Toggle),
                Bind(GameAction.Crouch,            "<Keyboard>/leftCtrl",  Toggle, "<Gamepad>/rightStickPress", Toggle),
                Bind(GameAction.Dodge,             "<Keyboard>/c",         Press,  "<Gamepad>/buttonEast",      Press),
                Bind(GameAction.Attack,            "<Mouse>/leftButton",   Hold,   "<Gamepad>/rightTrigger",    Hold),
                Bind(GameAction.Melee,             "<Keyboard>/v",         Hold,   "<Gamepad>/rightShoulder",   Hold),
                Bind(GameAction.AimDownSights,     "<Mouse>/rightButton",  Hold,   "<Gamepad>/leftTrigger",     Hold),
                Bind(GameAction.Reload,            "<Keyboard>/r",         Press,  "<Gamepad>/buttonWest",      Press),
                Bind(GameAction.Interact,          "<Keyboard>/e",         Press,  "<Gamepad>/buttonNorth",     Press),
                Bind(GameAction.Ability1,          "<Keyboard>/q",         Press,  "<Gamepad>/leftShoulder",    Press),
                Bind(GameAction.Ability2,          "<Keyboard>/f",         Press),
                Bind(GameAction.Ability3,          "<Keyboard>/g",         Press),
                Bind(GameAction.Ability4,          "<Keyboard>/x",         Press),
                Bind(GameAction.Pause,             "<Keyboard>/escape",    Press,  "<Gamepad>/start",           Press),
                Bind(GameAction.TogglePerspective, "<Keyboard>/f5",        Press),
                Bind(GameAction.Inventory,         "<Keyboard>/i",         Press,  "<Gamepad>/select",          Press),
                Bind(GameAction.Map,               "<Keyboard>/m",         Press),
                Bind(GameAction.ShoulderSwap,      "<Keyboard>/h",         Press),
                Bind(GameAction.Weapon1,           "<Keyboard>/1",         Press),
                Bind(GameAction.Weapon2,           "<Keyboard>/2",         Press),
                Bind(GameAction.Weapon3,           "<Keyboard>/3",         Press),
                Bind(GameAction.Weapon4,           "<Keyboard>/4",         Press),
                Bind(GameAction.LockOn,            "<Keyboard>/t",         Press,  "<Gamepad>/dpad/up",         Press),
                Bind(GameAction.Console,           "<Keyboard>/backquote", Press),
                Bind(GameAction.Character,         "<Keyboard>/tab",       Press),
                Bind(GameAction.Item1,             "<Keyboard>/5",         Press,  "<Gamepad>/dpad/down",       Press),
                Bind(GameAction.Item2,             "<Keyboard>/6",         Press),
                Bind(GameAction.Item3,             "<Keyboard>/7",         Press),
                Bind(GameAction.Item4,             "<Keyboard>/8",         Press),
                Bind(GameAction.WeaponMode,        "<Keyboard>/b",         Press),
                Bind(GameAction.NextWeapon,        "<Mouse>/scroll/down",  Press,  "<Gamepad>/dpad/right",      Press),
                Bind(GameAction.PreviousWeapon,    "<Mouse>/scroll/up",    Press,  "<Gamepad>/dpad/left",       Press),
                Bind(GameAction.LastWeapon,        "",                     Press),
            };
        }

        private static ActionBinding Bind(GameAction action, string key, InputActionMode mode,
                                          string gamepad = "", InputActionMode gamepadMode = InputActionMode.Pressed) =>
            new() { Action = action, PrimaryPath = key, SecondaryPath = "", Mode = mode, GamepadPath = gamepad, GamepadMode = gamepadMode };
    }
}
