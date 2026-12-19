using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CGD.Input
{
    // On-screen names for the controls an action is bound to: short ones for key hints in the
    // HUD ("E", "LMB", "Shift", "RT"), full ones for the settings menu. Controller buttons are
    // named for the family of the pad in use (A on Xbox is Cross on PlayStation and B on Switch),
    // since one Input System path ("<Gamepad>/buttonSouth") covers them all. Face buttons also
    // carry their controller's colour (Xbox Y yellow, PlayStation Triangle green), so a hint
    // reads as a pad button at a glance and as that pad's button.
    // The UI's Submit is the south face button on every pad (Unity's default UI actions).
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

        private static readonly Dictionary<string, Color> XboxColors = new()
        {
            { "buttonSouth", new Color(0.42f, 0.75f, 0.27f) }, { "buttonEast", new Color(0.89f, 0.25f, 0.23f) },
            { "buttonWest",  new Color(0.18f, 0.55f, 0.92f) }, { "buttonNorth", new Color(0.95f, 0.76f, 0.18f) },
        };

        private static readonly Dictionary<string, Color> PlayStationColors = new()
        {
            { "buttonSouth", new Color(0.49f, 0.65f, 0.90f) }, { "buttonEast", new Color(0.90f, 0.39f, 0.42f) },
            { "buttonWest",  new Color(0.85f, 0.56f, 0.78f) }, { "buttonNorth", new Color(0.24f, 0.75f, 0.61f) },
        };

        public const string SubmitPath = "<Gamepad>/buttonSouth";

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

        // The colour a controller's face button is printed in, or null (keys, shoulders, the
        // D-pad, and Switch pads, whose face buttons are all one colour).
        public static Color? ColorOf(string path, GamepadFamily gamepad)
        {
            if (string.IsNullOrEmpty(path) || !path.StartsWith(GamepadPrefix)) return null;

            Dictionary<string, Color> colors = gamepad switch
            {
                GamepadFamily.Xbox        => XboxColors,
                GamepadFamily.PlayStation => PlayStationColors,
                _                         => null,
            };
            if (colors == null) return null;
            return colors.TryGetValue(path.Substring(GamepadPrefix.Length), out Color color) ? color : null;
        }

        // The short name as TMP rich text: tinted with its colour when it has one. Cached per
        // path and family: hints redraw on every rebind and device switch, and some every refresh.
        public static string Rich(string path, GamepadFamily gamepad)
        {
            Color? color = ColorOf(path, gamepad);
            if (!color.HasValue) return Short(path, gamepad);

            var key = (path, gamepad);
            if (RichCache.TryGetValue(key, out string rich)) return rich;
            rich = $"<color=#{ColorUtility.ToHtmlStringRGB(color.Value)}>{Short(path, gamepad)}</color>";
            RichCache[key] = rich;
            return rich;
        }

        private static readonly Dictionary<(string, GamepadFamily), string> RichCache = new();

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
