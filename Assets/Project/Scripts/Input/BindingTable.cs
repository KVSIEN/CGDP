using System;
using System.Collections.Generic;
using UnityEngine;

namespace CGD.Input
{
    // A rebindable control table: every TAction has a control per BindingSlot (Input System paths
    // such as "<Keyboard>/g", "<Mouse>/leftButton", "<Gamepad>/buttonSouth"; empty = unbound).
    // Holds what every table shares — lookups, prompts, shared-control checks and PlayerPrefs
    // storage under the table's own key — so a table only declares its slots and its defaults.
    // Used by the player's InputBindingSettings (keyboard pair + controller) and the spectator's
    // SpectatorInputSettings (two free slots); rebinding goes through BindingRebinder.
    public abstract class BindingTable<TAction> : ScriptableObject where TAction : struct, Enum
    {
        // Raised after the bindings were loaded, rebound or reset, or the prompts switched device,
        // so key hints can redraw. Listeners unsubscribe in OnDisable.
        public event Action Changed;

        public void NotifyChanged() => Changed?.Invoke();

        public abstract int Count { get; }
        public abstract TAction ActionAt(int index);
        public abstract string PathAt(int index, BindingSlot slot);
        public abstract void SetPath(int index, BindingSlot slot, string path);
        public abstract void ResetToDefaults();

        // The slots this table has, in the order they're listed and saved.
        public virtual IReadOnlyList<BindingSlot> Slots => BindingSlots.KeyboardMouse;

        // Device layouts a slot may be rebound to ("<Keyboard>", "<Gamepad>"); null = any device.
        public virtual IReadOnlyList<string> DevicesFor(BindingSlot slot) => null;

        // Which device's controls prompts show, and with which controller's button names.
        public virtual InputScheme   PromptScheme  => InputScheme.KeyboardMouse;
        public virtual GamepadFamily PromptGamepad => GamepadFamily.Xbox;

        // PlayerPrefs key the rebound controls are saved under; each table has its own.
        protected abstract string SaveKey { get; }

        // False for a row the player may not change (it stays on its default).
        public virtual bool IsRebindable(TAction action) => true;

        // Name an action is called by in messages ("Space is also bound to Jump").
        public virtual string LabelOf(TAction action) => action.ToString();

        // How the action fires on a scheme's controls, for tables whose rows have a mode
        // (null = none); saved by name.
        protected virtual string ModeAt(int index, InputScheme scheme) => null;
        protected virtual void SetMode(int index, InputScheme scheme, string mode) { }

        public int IndexOf(TAction action)
        {
            for (int i = 0; i < Count; i++)
                if (EqualityComparer<TAction>.Default.Equals(ActionAt(i), action)) return i;
            return -1;
        }

        // The short name of the control shown for an action on the device prompts currently follow.
        public string PromptFor(TAction action) => PromptFor(action, PromptScheme);

        public string PromptFor(TAction action, InputScheme scheme) =>
            InputPromptLabels.Short(PromptPathOf(action, scheme), PromptGamepad);

        // The same as TMP rich text: a controller's face button in its colour.
        public string RichPromptFor(TAction action) =>
            InputPromptLabels.Rich(PromptPathOf(action, PromptScheme), PromptGamepad);

        // The colour of the control shown for an action (a controller face button), or null.
        public Color? PromptColorOf(TAction action) =>
            InputPromptLabels.ColorOf(PromptPathOf(action, PromptScheme), PromptGamepad);

        public bool IsBound(TAction action) => !string.IsNullOrEmpty(PromptPathOf(action, PromptScheme));

        // The control a prompt shows. On a keyboard: the primary binding, else the secondary one.
        // On a controller: the controller binding, else (a table with no controller column) the keyboard's.
        private string PromptPathOf(TAction action, InputScheme scheme)
        {
            int index = IndexOf(action);
            if (index < 0) return string.Empty;

            return scheme == InputScheme.Gamepad && HasSlot(BindingSlot.Gamepad)
                ? PathAt(index, BindingSlot.Gamepad)
                : FirstBound(PathAt(index, BindingSlot.Primary), PathAt(index, BindingSlot.Secondary));
        }

        private static string FirstBound(string a, string b) => string.IsNullOrEmpty(a) ? b : a;

        public bool HasSlot(BindingSlot slot)
        {
            IReadOnlyList<BindingSlot> slots = Slots;
            for (int i = 0; i < slots.Count; i++)
                if (slots[i] == slot) return true;
            return false;
        }

        // Comma-separated actions that use this control in a slot other than the one given (so a
        // slot is never shared with itself); empty when the control is unshared.
        public string SharedWith(TAction action, BindingSlot slot, string path)
        {
            if (string.IsNullOrEmpty(path)) return string.Empty;

            var names = new List<string>();
            IReadOnlyList<BindingSlot> slots = Slots;
            for (int i = 0; i < Count; i++)
            {
                bool sameAction = EqualityComparer<TAction>.Default.Equals(ActionAt(i), action);
                for (int s = 0; s < slots.Count; s++)
                {
                    if (sameAction && slots[s] == slot) continue;
                    if (PathAt(i, slots[s]) != path) continue;
                    names.Add(LabelOf(ActionAt(i)));
                    break;
                }
            }
            return string.Join(", ", names);
        }

        public void Save()
        {
            var data = new BindingSaveData
            {
                version = BindingSaveData.CurrentVersion,
                entries = new BindingSaveData.Entry[Count],
            };
            for (int i = 0; i < Count; i++)
            {
                data.entries[i] = new BindingSaveData.Entry
                {
                    action        = ActionAt(i).ToString(),
                    primaryPath   = PathAt(i, BindingSlot.Primary),
                    secondaryPath = PathAt(i, BindingSlot.Secondary),
                    mode          = ModeAt(i, InputScheme.KeyboardMouse),
                    gamepadPath   = HasSlot(BindingSlot.Gamepad) ? PathAt(i, BindingSlot.Gamepad) : null,
                    gamepadMode   = HasSlot(BindingSlot.Gamepad) ? ModeAt(i, InputScheme.Gamepad) : null,
                };
            }
            PlayerPrefs.SetString(SaveKey, JsonUtility.ToJson(data));
            PlayerPrefs.Save();
        }

        // Applies saved controls over the asset's (in memory only). False if none were saved.
        public bool LoadSaved()
        {
            if (!PlayerPrefs.HasKey(SaveKey)) return false;
            var data = JsonUtility.FromJson<BindingSaveData>(PlayerPrefs.GetString(SaveKey));
            if (data?.entries == null) return false;

            bool gamepad = data.HasGamepad && HasSlot(BindingSlot.Gamepad);
            foreach (BindingSaveData.Entry entry in data.entries)
            {
                if (!Enum.TryParse(entry.action, out TAction action)) continue;
                int index = IndexOf(action);
                if (index < 0 || !IsRebindable(action)) continue;

                SetPath(index, BindingSlot.Primary,   entry.primaryPath);
                SetPath(index, BindingSlot.Secondary, entry.secondaryPath);
                if (!string.IsNullOrEmpty(entry.mode)) SetMode(index, InputScheme.KeyboardMouse, entry.mode);
                if (!gamepad) continue;

                SetPath(index, BindingSlot.Gamepad, entry.gamepadPath);
                if (!string.IsNullOrEmpty(entry.gamepadMode)) SetMode(index, InputScheme.Gamepad, entry.gamepadMode);
            }
            return true;
        }

        [ContextMenu("Clear Saved Bindings (PlayerPrefs)")]
        public void DeleteSaved() => PlayerPrefs.DeleteKey(SaveKey);
    }
}
