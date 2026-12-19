using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Utilities;
using CGD.Core;

namespace CGD.Input
{
    // Samples every player action once per frame, before anything reads it: movement,
    // dodge, abilities, weapons and the camera all see the same frame's input, whatever
    // order Unity runs their Updates in.
    // Keyboard-and-mouse and controller are live side by side (GameActionSet), so picking up a
    // pad mid-game needs no switch. What the player touched last becomes the active scheme,
    // published to the binding settings (prompts, menu focus) and the cursor.
    [DefaultExecutionOrder(-1000)]
    public class PlayerInputHandler : MonoBehaviour
    {
        // How far a stick must be pushed, or the mouse moved in a frame (pixels), before it
        // counts as the player switching to that device: resting sticks drift and desks get bumped.
        private const float StickSwitchThreshold = 0.5f;
        private const float MouseSwitchThreshold = 4f;

        [SerializeField] private InputBindingSettings _bindings;

        public Vector2 MoveInput { get; private set; }
        public Vector2 LookInput { get; private set; }
        public bool IsGamepadLook { get; private set; }

        // Set while a selection wheel is open: the camera stops turning (LookInput reads
        // zero) and the wheel steers with WheelLook instead.
        public bool LookBlocked { get; set; }
        public Vector2 WheelLook { get; private set; }

        // The device the player last used. SchemeChanged is raised in Update, before gameplay reads input.
        public InputScheme ActiveScheme => _scheme.Current;
        public event Action<InputScheme> SchemeChanged;

        // The controller in use was unplugged or lost (raised in Update): the pause menu opens on it.
        public event Action GamepadDisconnected;

        // Move/Look are built here alongside every other GameAction instead of coming from a
        // separate .inputactions asset, so all player-facing input lives in one place.
        private InputAction _moveAction;
        private InputAction _lookAction;
        // The controller's back button in menus (B / Circle): fixed, like the UI's own Cancel.
        private InputAction _menuBackAction;

        private readonly GameActionSet         _actions = new();
        private readonly InputSchemeTracker    _scheme  = new(InputScheme.KeyboardMouse);
        private InputDeviceClassifier          _classifier;
        private IDisposable                    _anyButtonListener;
        private bool                           _gamepadLost;

        public bool InputEnabled { get; set; } = true;

        // InputEnabled as it was when this frame was sampled. Raw reads need both: a menu that
        // closes mid-frame must not hand its closing press (B, Escape) to gameplay that frame.
        private bool _enabledThisFrame = true;
        private bool Live => InputEnabled && _enabledThisFrame;

        // True while the player is typing into a text field (the dev console). Overlay hotkeys
        // that bypass InputEnabled (inventory, map, weapon slots...) are muted so typing "i"
        // doesn't open the inventory. Stays true for the frame it ends, so the key that ended
        // the entry (Escape) isn't also read as a hotkey by code that runs later that frame.
        public bool TextEntryActive => _textEntryActive || _textEntryEndFrame == Time.frameCount;

        private bool _textEntryActive;
        private int  _textEntryEndFrame = -1;

        public void SetTextEntry(bool active)
        {
            if (_textEntryActive && !active) _textEntryEndFrame = Time.frameCount;
            _textEntryActive = active;
        }

        private void Awake()
        {
            _classifier = new InputDeviceClassifier(_scheme);
            BuildFixedActions();
            _bindings.LoadSaved();
            _actions.Build(_bindings);
            PublishScheme();
            _bindings.NotifyChanged();
        }

        private void BuildFixedActions()
        {
            _moveAction = new InputAction("Move", InputActionType.Value, expectedControlType: "Vector2");
            _moveAction.AddCompositeBinding("2DVector")
                .With("Up", "<Keyboard>/w")
                .With("Up", "<Keyboard>/upArrow")
                .With("Down", "<Keyboard>/s")
                .With("Down", "<Keyboard>/downArrow")
                .With("Left", "<Keyboard>/a")
                .With("Left", "<Keyboard>/leftArrow")
                .With("Right", "<Keyboard>/d")
                .With("Right", "<Keyboard>/rightArrow");
            _moveAction.AddBinding("<Gamepad>/leftStick");

            _lookAction = new InputAction("Look", InputActionType.Value, expectedControlType: "Vector2");
            _lookAction.AddBinding("<Pointer>/delta");
            _lookAction.AddBinding("<Gamepad>/rightStick");

            _menuBackAction = new InputAction("Menu Back", InputActionType.Button, "<Gamepad>/buttonEast");

            _moveAction.Enable();
            _lookAction.Enable();
            _menuBackAction.Enable();
        }

        // Mirrors OnDisable: every action comes back, not just the axes.
        private void OnEnable()
        {
            _moveAction?.Enable();
            _lookAction?.Enable();
            _menuBackAction?.Enable();
            _actions.Enable();

            // Any button on any device, sticks and triggers past their press point included:
            // the one event that tells a press from a resting pad's noise.
            _anyButtonListener = InputSystem.onAnyButtonPress.Call(OnAnyButton);
            InputSystem.onDeviceChange += OnDeviceChange;
        }

        private void OnDisable()
        {
            _moveAction?.Disable();
            _lookAction?.Disable();
            _menuBackAction?.Disable();
            _actions.Disable();

            _anyButtonListener?.Dispose();
            _anyButtonListener = null;
            InputSystem.onDeviceChange -= OnDeviceChange;
        }

        private void OnDestroy()
        {
            _moveAction?.Dispose();
            _lookAction?.Dispose();
            _menuBackAction?.Dispose();
            _actions.Dispose();
        }

        private void OnAnyButton(InputControl control) => _classifier.Report(control.device);

        private void OnDeviceChange(InputDevice device, InputDeviceChange change)
        {
            if (device is not Gamepad) return;
            if (change != InputDeviceChange.Removed && change != InputDeviceChange.Disconnected) return;
            if (_scheme.Current != InputScheme.Gamepad) return;

            _gamepadLost = true;
            // With no pad left, prompts go back to the keyboard straight away.
            if (Gamepad.all.Count == 0) _scheme.ReportKeyboardMouse();
        }

        private void Update()
        {
            // Device switches are tracked in menus too: the cursor and the menu focus follow them.
            ReportAnalogUse();
            if (_scheme.ConsumeChange()) PublishScheme();
            if (_gamepadLost)
            {
                _gamepadLost = false;
                GamepadDisconnected?.Invoke();
            }

            _enabledThisFrame = InputEnabled;
            if (!InputEnabled)
            {
                MoveInput     = Vector2.zero;
                LookInput     = Vector2.zero;
                WheelLook     = Vector2.zero;
                IsGamepadLook = false;
                _actions.ClearResults();
                return;
            }

            MoveInput = _moveAction.ReadValue<Vector2>();
            WheelLook = _lookAction.ReadValue<Vector2>();
            LookInput = LookBlocked ? Vector2.zero : WheelLook;
            IsGamepadLook = _lookAction.activeControl?.device is Gamepad;

            _actions.Evaluate(Time.unscaledTime);
        }

        // Presses are reported by OnAnyButton; sticks and the mouse are polled here.
        private void ReportAnalogUse()
        {
            InputControl move = _moveAction.activeControl;
            if (move != null && _moveAction.ReadValue<Vector2>().sqrMagnitude > StickSwitchThreshold * StickSwitchThreshold)
                _classifier.Report(move.device);

            InputControl look = _lookAction.activeControl;
            if (look == null) return;

            float threshold = look.device is Gamepad ? StickSwitchThreshold : MouseSwitchThreshold;
            if (_lookAction.ReadValue<Vector2>().sqrMagnitude > threshold * threshold)
                _classifier.Report(look.device);
        }

        private void PublishScheme()
        {
            InputScheme scheme = _scheme.Current;
            _bindings.SetActiveDevice(scheme, _scheme.Gamepad);
            // A pad player never needs the pointer; it comes back the moment the mouse moves.
            CursorLock.SetPointerHidden(scheme == InputScheme.Gamepad);
            SchemeChanged?.Invoke(scheme);
        }

        // Mode-aware result — use this for most gameplay checks
        public bool GetAction(GameAction action) => _actions.Result(action);

        // Raw held state regardless of mode — use for sustained checks (e.g. low-jump gravity)
        public bool IsHeld(GameAction action) => Live && _actions.IsHeld(action);

        // Raw press this frame regardless of mode
        public bool WasPressed(GameAction action) => Live && _actions.WasPressed(action);

        // Bypasses InputEnabled — use only for overlay toggles (inventory, pause) that must work while input is locked
        // (still muted during text entry, except the console toggle itself)
        public bool WasPressedRaw(GameAction action) =>
            (!TextEntryActive || action == GameAction.Console) && _actions.WasPressed(action);

        // The controller's back button this frame, for closing menus (muted during text entry).
        public bool WasMenuBackPressed => !TextEntryActive && _menuBackAction.WasPressedThisFrame();

        // The InputAction and binding index behind a slot, for the settings menu to drive
        // InputActionRebindingExtensions.PerformInteractiveRebinding directly.
        public RebindTarget GetRebindTarget(GameAction action, BindingSlot slot) => _actions.RebindTargetOf(action, slot);

        public void SetMode(GameAction action, InputScheme scheme, InputActionMode mode) => _actions.SetMode(action, scheme, mode);

        // Switches a toggled action off from gameplay (sprinting stands you out of a toggled
        // crouch), as of this frame. Held and pressed actions follow the key, so it leaves them be.
        public void ClearToggle(GameAction action) => _actions.ClearToggle(action);

        public void RebuildActions()
        {
            _actions.Dispose();
            _actions.Build(_bindings);
            if (!isActiveAndEnabled) _actions.Disable();
            _bindings.NotifyChanged();
        }
    }
}
