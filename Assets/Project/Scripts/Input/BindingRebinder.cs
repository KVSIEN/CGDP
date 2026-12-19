using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CGD.Input
{
    // The rebinding flow behind a binding menu (the player's keybinding page, the spectator's
    // settings): pick a slot, press the new control; tap Escape (or Start on a controller) to
    // leave the slot as it was, hold it to clear the slot. A slot only takes controls of its own
    // devices (the table's DevicesFor). A control another action already uses is allowed but
    // called out for a few seconds. Knows nothing about the UI: it raises Changed so the rows redraw.
    public sealed class BindingRebinder<TAction> where TAction : struct, Enum
    {
        private const float CancelHoldToClear      = 0.6f;
        private const float ConflictMessageSeconds = 3f;

        private readonly BindingTable<TAction>                    _table;
        private readonly Func<TAction, BindingSlot, RebindTarget> _targetOf;
        private readonly Action                                   _rebuild;

        private bool        _listening;
        private TAction     _action;
        private BindingSlot _slot;
        private int         _startFrame;
        private int         _finishedFrame = -1;
        private bool        _started;
        private InputActionRebindingExtensions.RebindingOperation _operation;
        private float _cancelHeld;
        private bool  _cancelHandled;
        private float _messageTimer;

        // targetOf: the live InputAction and binding index a slot drives.
        // rebuild: rebuilds every action from the table after it changed.
        public BindingRebinder(BindingTable<TAction> table, Func<TAction, BindingSlot, RebindTarget> targetOf, Action rebuild)
        {
            _table    = table;
            _targetOf = targetOf;
            _rebuild  = rebuild;
        }

        public bool   IsListening => _listening;
        // The slot being listened to (meaningful while IsListening).
        public BindingSlot ListeningSlot => _slot;
        public bool   HasMessage  => _messageTimer > 0f;
        // Transient warning shown when a rebind shares a control with another action.
        public string Message     { get; private set; }

        // Bindings or the listening slot changed: the rows need redrawing.
        public event Action Changed;

        public bool IsListeningTo(TAction action, BindingSlot slot) =>
            _listening && _slot == slot && EqualityComparer<TAction>.Default.Equals(_action, action);

        public bool IsShared(TAction action, BindingSlot slot, string path) =>
            _table.SharedWith(action, slot, path).Length > 0;

        public string Label(string path, bool omitDevice = false) =>
            InputPromptLabels.Full(path, _table.PromptGamepad, omitDevice);

        public void StartListening(TAction action, BindingSlot slot)
        {
            if (!_table.IsRebindable(action)) return;
            // The controller button that just finished a rebind is also the UI's Submit, which
            // would press the slot again this frame and start listening once more.
            if (_finishedFrame == Time.frameCount) return;
            Cancel();
            _listening    = true;
            _action       = action;
            _slot         = slot;
            _startFrame   = Time.frameCount;
            _started      = false;
            _messageTimer = 0f;
            Changed?.Invoke();
        }

        public void Tick(float unscaledDeltaTime)
        {
            // A frame late, so the click that chose the slot isn't taken as its new control.
            if (_listening && !_started && Time.frameCount > _startFrame)
            {
                _started = true;
                Begin(_action, _slot);
            }

            TickCancelButton(unscaledDeltaTime);
            if (_messageTimer > 0f) _messageTimer -= unscaledDeltaTime;
        }

        public void Cancel()
        {
            bool wasListening = _listening;
            bool wasRunning   = _started;
            _operation?.Cancel();
            _operation = null;
            _listening = false;
            _started   = false;
            if (wasRunning) _rebuild();   // re-enables the action and drops the half-done override
            if (wasListening) Changed?.Invoke();
        }

        public void ResetToDefaults()
        {
            Cancel();
            _table.ResetToDefaults();
            _table.DeleteSaved();
            _rebuild();
            Changed?.Invoke();
        }

        // Escape or a controller's Start: tap to cancel, hold to clear the slot.
        private static bool CancelButtonHeld() =>
            (Keyboard.current?.escapeKey.isPressed ?? false) || (Gamepad.current?.startButton.isPressed ?? false);

        private void TickCancelButton(float unscaledDeltaTime)
        {
            if (!_listening)
            {
                _cancelHeld    = 0f;
                _cancelHandled = false;
                return;
            }

            if (CancelButtonHeld())
            {
                if (_cancelHandled) return;
                _cancelHeld += unscaledDeltaTime;
                if (_cancelHeld < CancelHoldToClear) return;

                _cancelHandled = true;
                TAction     action = _action;
                BindingSlot slot   = _slot;
                Cancel();
                Write(action, slot, string.Empty);
                return;
            }

            if (_cancelHeld > 0f && !_cancelHandled) Cancel();
            _cancelHeld    = 0f;
            _cancelHandled = false;
        }

        private void Begin(TAction action, BindingSlot slot)
        {
            RebindTarget target = _targetOf(action, slot);
            if (target.Action == null)
            {
                Cancel();
                return;
            }

            // Unity won't rebind an enabled action; the rebuild brings it back afterwards.
            target.Action.Disable();
            int index = target.BindingIndex;
            var operation = target.Action.PerformInteractiveRebinding(index)
                .WithControlsExcluding("<Keyboard>/escape")
                .WithControlsExcluding("<Keyboard>/anyKey")   // would also match the Escape press used to cancel/clear
                .WithControlsExcluding("<Gamepad>/start")     // the controller's cancel/clear
                .WithControlsExcluding("<Pointer>/position")
                .WithControlsExcluding("<Pointer>/delta")
                .OnMatchWaitForAnother(0.05f)
                .OnComplete(op => Completed(action, slot, index, op))
                .OnCancel(op => op.Dispose());

            IReadOnlyList<string> devices = _table.DevicesFor(slot);
            if (devices != null)
                foreach (string device in devices) operation.WithControlsHavingToMatchPath(device);

            _operation = operation.Start();
        }

        private void Completed(TAction action, BindingSlot slot, int index, InputActionRebindingExtensions.RebindingOperation op)
        {
            string path = op.action.bindings[index].effectivePath;
            op.Dispose();
            _operation     = null;
            _started       = false;
            _listening     = false;
            _finishedFrame = Time.frameCount;

            // Sharing a control between actions is allowed; the warning stays up for a moment
            // and both slots stay highlighted until one of them is changed.
            string shared = _table.SharedWith(action, slot, path);
            Write(action, slot, path);
            if (shared.Length == 0) return;

            Message       = $"{Label(path)} is also bound to {shared}";
            _messageTimer = ConflictMessageSeconds;
        }

        private void Write(TAction action, BindingSlot slot, string path)
        {
            int index = _table.IndexOf(action);
            if (index < 0) return;

            _table.SetPath(index, slot, path);
            _rebuild();
            _table.Save();
            Changed?.Invoke();
        }
    }
}
