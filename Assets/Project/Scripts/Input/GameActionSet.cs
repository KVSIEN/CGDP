using System;
using UnityEngine.InputSystem;

namespace CGD.Input
{
    // Every GameAction as one InputAction per scheme ("lane"): the keyboard-and-mouse lane holds
    // the primary and secondary controls, the gamepad lane the controller one. Both lanes are
    // always enabled, so either device works the moment it's touched with nothing to switch, and
    // each lane fires in its own mode (Hold on Shift, Toggle on L3). A toggle is shared by the
    // lanes: crouch toggled on the keyboard is switched off from the pad, never stuck on.
    internal sealed class GameActionSet : IDisposable
    {
        private const float DoubleClickWindow = 0.3f;

        private static readonly int ActionCount = Enum.GetValues(typeof(GameAction)).Length;
        private static readonly int SchemeCount = Enum.GetValues(typeof(InputScheme)).Length;

        private struct Lane
        {
            public InputAction     Action;
            public InputActionMode Mode;
            public float           LastPressTime;
            public bool            AwaitingSecondPress;
        }

        // [scheme][action]
        private readonly Lane[][] _lanes;
        private readonly bool[]   _toggles = new bool[ActionCount];
        private readonly bool[]   _results = new bool[ActionCount];

        public GameActionSet()
        {
            _lanes = new Lane[SchemeCount][];
            for (int s = 0; s < SchemeCount; s++) _lanes[s] = new Lane[ActionCount];
        }

        public void Build(InputBindingSettings bindings)
        {
            foreach (ActionBinding binding in bindings.Bindings)
            {
                int i = (int)binding.Action;
                string name = binding.Action.ToString();

                // Binding index 0 is always the primary slot, 1 always the secondary — added even
                // when empty (as an unbound placeholder) so PerformInteractiveRebinding has a stable
                // index to target regardless of whether the slot is currently set.
                var keyboard = new InputAction(name, InputActionType.Button);
                AddSlot(keyboard, binding.PrimaryPath);
                AddSlot(keyboard, binding.SecondaryPath);

                var gamepad = new InputAction(name + " (Gamepad)", InputActionType.Button);
                AddSlot(gamepad, binding.GamepadPath);

                SetLane(InputScheme.KeyboardMouse, i, keyboard, binding.Mode);
                SetLane(InputScheme.Gamepad,       i, gamepad,  binding.GamepadMode);
            }
        }

        private static void AddSlot(InputAction action, string path) =>
            action.AddBinding(string.IsNullOrEmpty(path) ? null : path);

        private void SetLane(InputScheme scheme, int action, InputAction inputAction, InputActionMode mode)
        {
            _lanes[(int)scheme][action] = new Lane { Action = inputAction, Mode = mode };
            inputAction.Enable();
        }

        public void Enable()  => ForEachAction(a => a.Enable());
        public void Disable() => ForEachAction(a => a.Disable());

        public void Dispose()
        {
            ForEachAction(a =>
            {
                a.Disable();
                a.Dispose();
            });
            for (int s = 0; s < SchemeCount; s++) Array.Clear(_lanes[s], 0, ActionCount);
        }

        private void ForEachAction(Action<InputAction> act)
        {
            for (int s = 0; s < SchemeCount; s++)
            {
                Lane[] lanes = _lanes[s];
                for (int i = 0; i < ActionCount; i++)
                    if (lanes[i].Action != null) act(lanes[i].Action);
            }
        }

        // Samples every action once for this frame (`now` is unscaled time, for double presses).
        public void Evaluate(float now)
        {
            for (int i = 0; i < ActionCount; i++)
                _results[i] = EvaluateAction(i, now);
        }

        public void ClearResults() => Array.Clear(_results, 0, _results.Length);

        private bool EvaluateAction(int i, float now)
        {
            bool result = false;
            bool toggled = false;

            for (int s = 0; s < SchemeCount; s++)
            {
                ref Lane lane = ref _lanes[s][i];
                if (lane.Action == null) continue;

                switch (lane.Mode)
                {
                    case InputActionMode.Pressed:
                        result |= lane.Action.WasPressedThisFrame();
                        break;
                    case InputActionMode.Held:
                        result |= lane.Action.IsPressed();
                        break;
                    case InputActionMode.Toggle:
                        toggled = true;
                        if (lane.Action.WasPressedThisFrame()) _toggles[i] = !_toggles[i];
                        break;
                    case InputActionMode.DoubleClick:
                        result |= EvaluateDoubleClick(ref lane, now);
                        break;
                }
            }

            return result || (toggled && _toggles[i]);
        }

        private static bool EvaluateDoubleClick(ref Lane lane, float now)
        {
            if (!lane.Action.WasPressedThisFrame()) return false;

            if (lane.AwaitingSecondPress && now - lane.LastPressTime <= DoubleClickWindow)
            {
                lane.AwaitingSecondPress = false;
                return true;
            }

            lane.LastPressTime       = now;
            lane.AwaitingSecondPress = true;
            return false;
        }

        public bool Result(GameAction action) => _results[(int)action];

        public bool IsHeld(GameAction action)
        {
            for (int s = 0; s < SchemeCount; s++)
                if (_lanes[s][(int)action].Action?.IsPressed() ?? false) return true;
            return false;
        }

        public bool WasPressed(GameAction action)
        {
            for (int s = 0; s < SchemeCount; s++)
                if (_lanes[s][(int)action].Action?.WasPressedThisFrame() ?? false) return true;
            return false;
        }

        public void SetMode(GameAction action, InputScheme scheme, InputActionMode mode)
        {
            int i = (int)action;
            _lanes[(int)scheme][i].Mode = mode;
            _toggles[i] = false;
        }

        // Switches a toggled action off, as of this frame. Held and pressed actions follow the
        // control, so it leaves an action with no toggled lane be.
        public void ClearToggle(GameAction action)
        {
            int i = (int)action;
            if (!HasToggleLane(i)) return;
            _toggles[i] = false;
            _results[i] = false;
        }

        private bool HasToggleLane(int action)
        {
            for (int s = 0; s < SchemeCount; s++)
                if (_lanes[s][action].Action != null && _lanes[s][action].Mode == InputActionMode.Toggle) return true;
            return false;
        }

        public RebindTarget RebindTargetOf(GameAction action, BindingSlot slot)
        {
            InputScheme scheme = slot.SchemeOf();
            int index = slot == BindingSlot.Secondary ? 1 : 0;
            return new RebindTarget(_lanes[(int)scheme][(int)action].Action, index);
        }
    }
}
