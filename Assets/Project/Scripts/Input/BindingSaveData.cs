using System;

namespace CGD.Input
{
    // What a BindingTable writes to PlayerPrefs: actions by name, so reordering or adding to an
    // action enum never moves a saved control onto another action.
    // version 0 (missing) is the save from before controller bindings: it has no gamepad fields,
    // so loading it keeps the asset's controller defaults instead of clearing them.
    [Serializable]
    internal sealed class BindingSaveData
    {
        public const int CurrentVersion = 2;

        public int version;
        public Entry[] entries;

        public bool HasGamepad => version >= 2;

        [Serializable]
        public sealed class Entry
        {
            public string action, primaryPath, secondaryPath, mode, gamepadPath, gamepadMode;
        }
    }
}
