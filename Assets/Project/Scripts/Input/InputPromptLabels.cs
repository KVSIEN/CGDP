using System.Collections.Generic;
using UnityEngine.InputSystem;

namespace CGD.Input
{
    // On-screen names for the controls an action is bound to: short ones for key hints in the
    // HUD ("E", "LMB", "Shift", "RT"), full ones for the settings menu. Controller buttons are
    // named for the family of the pad in use (A on Xbox is Cross on PlayStation and B on Switch),
    // since one Input System path ("<Gamepad>/buttonSouth") covers them all.
    public static class InputPromptLabels
    {
        public const string Unbound = "—";

        private const string GamepadPrefix = "<Gamepad>/";

        private static readonly Dictionary<string, string> Abbreviations = new()
        {
            { "Left Button",   "LMB" },
            { "Right Button",  "RMB" },
            { "Middle Button", "MMB" },
            { "Left Shift",    "Shift" },
            { "Right Shift",   "Shift" },
            { "Left Ctrl",     "Ctrl" },
            { "Right Ctrl",    "Ctrl" },
            { "Left Alt",      "Alt" },
            { "Right Alt",     "Alt" },
            { "Escape",        "Esc" },
            { "Backquote",     "`" },
        };

        // Control (the path after "<Gamepad>/") → name, per family. Controls missing here
        // (stick directions) fall back to the Input System's readable name.
        private static readonly Dictionary<string, string> Xbox = new()
        {
            { "buttonSouth", "A" }, { "buttonEast", "B" }, { "buttonWest", "X" }, { "buttonNorth", "Y" },
            { "leftShoulder", "LB" }, { "rightShoulder", "RB" }, { "leftTrigger", "LT" }, { "rightTrigger", "RT" },
            { "leftStickPress", "LS" }, { "rightStickPress", "RS" }, { "start", "Menu" }, { "select", "View" },
        };

        private static readonly Dictionary<string, string> PlayStation = new()
        {
            { "buttonSouth", "Cross" }, { "buttonEast", "Circle" }, { "buttonWest", "Square" }, { "buttonNorth", "Triangle" },
            { "leftShoulder", "L1" }, { "rightShoulder", "R1" }, { "leftTrigger", "L2" }, { "rightTrigger", "R2" },
            { "leftStickPress", "L3" }, { "rightStickPress", "R3" }, { "start", "Options" }, { "select", "Create" },
        };

        // Switch's face buttons are labelled by position the other way round: south is B.
        private static readonly Dictionary<string, string> Nintendo = new()
        {
            { "buttonSouth", "B" }, { "buttonEast", "A" }, { "buttonWest", "Y" }, { "buttonNorth", "X" },
            { "leftShoulder", "L" }, { "rightShoulder", "R" }, { "leftTrigger", "ZL" }, { "rightTrigger", "ZR" },
            { "leftStickPress", "LS" }, { "rightStickPress", "RS" }, { "start", "+" }, { "select", "−" },
        };

        // The same on every pad.
        private static readonly Dictionary<string, string> DPad = new()
        {
            { "dpad/up", "D-Pad Up" }, { "dpad/down", "D-Pad Down" }, { "dpad/left", "D-Pad Left" }, { "dpad/right", "D-Pad Right" },
        };

        // `path` is an Input System control path such as "<Keyboard>/e" or "<Gamepad>/buttonSouth".
        public static string Short(string path, GamepadFamily gamepad = GamepadFamily.Xbox)
        {
            if (string.IsNullOrEmpty(path)) return Unbound;
            if (TryGamepadName(path, gamepad, out string name)) return name;

            string readable = InputControlPath.ToHumanReadableString(
                path, InputControlPath.HumanReadableStringOptions.OmitDevice);
            return Abbreviate(readable);
        }

        // The name the settings menu lists: "Space [Keyboard]" (or just "Space" with omitDevice),
        // and a controller button by its family's name.
        public static string Full(string path, GamepadFamily gamepad, bool omitDevice)
        {
            if (string.IsNullOrEmpty(path)) return Unbound;
            if (TryGamepadName(path, gamepad, out string name)) return name;

            return omitDevice
                ? InputControlPath.ToHumanReadableString(path, InputControlPath.HumanReadableStringOptions.OmitDevice)
                : InputControlPath.ToHumanReadableString(path);
        }

        public static string Abbreviate(string readable)
        {
            if (string.IsNullOrEmpty(readable)) return Unbound;
            if (Abbreviations.TryGetValue(readable, out string shortName)) return shortName;
            if (readable.StartsWith("Scroll"))
                return readable.EndsWith("Up") ? "Wheel Up" : readable.EndsWith("Down") ? "Wheel Down" : "Wheel";
            return readable;
        }

        // Rebinding generalises a pressed control to the "<Gamepad>" layout, so that prefix covers
        // every controller path the tables hold.
        private static bool TryGamepadName(string path, GamepadFamily gamepad, out string name)
        {
            name = null;
            if (!path.StartsWith(GamepadPrefix)) return false;

            string control = path.Substring(GamepadPrefix.Length);
            if (DPad.TryGetValue(control, out name)) return true;
            if (NamesOf(gamepad).TryGetValue(control, out name)) return true;

            name = InputControlPath.ToHumanReadableString(path, InputControlPath.HumanReadableStringOptions.OmitDevice);
            return true;
        }

        private static Dictionary<string, string> NamesOf(GamepadFamily gamepad) => gamepad switch
        {
            GamepadFamily.PlayStation => PlayStation,
            GamepadFamily.Nintendo    => Nintendo,
            _                         => Xbox,
        };
    }
}
