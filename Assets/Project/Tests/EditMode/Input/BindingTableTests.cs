using NUnit.Framework;
using UnityEngine;
using CGD.DevTools;
using CGD.Input;

namespace CGD.Tests
{
    // The behaviour BindingTable gives both binding tables: shared-control checks, slot writes,
    // per-device modes, which devices a slot takes and which rows may be rebound. Saving is left out: it writes the real PlayerPrefs.
    public class BindingTableTests
    {
        private InputBindingSettings   _player;
        private SpectatorInputSettings _spectator;

        [SetUp]
        public void SetUp()
        {
            _player = ScriptableObject.CreateInstance<InputBindingSettings>();
            _player.ResetToDefaults();
            _spectator = ScriptableObject.CreateInstance<SpectatorInputSettings>();
            _spectator.ResetToDefaults();
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(_player);
            Object.DestroyImmediate(_spectator);
        }

        [Test]
        public void AControlIsNotSharedWithItsOwnSlot() =>
            Assert.AreEqual(string.Empty, _player.SharedWith(GameAction.Jump, BindingSlot.Primary, "<Keyboard>/space"));

        [Test]
        public void AControlUsedElsewhereNamesTheOtherAction() =>
            Assert.AreEqual("Interact", _player.SharedWith(GameAction.Jump, BindingSlot.Primary, "<Keyboard>/e"));

        [Test]
        public void TheOtherSlotOfTheSameActionCountsAsShared() =>
            Assert.AreEqual("Jump", _player.SharedWith(GameAction.Jump, BindingSlot.Secondary, "<Keyboard>/space"));

        [Test]
        public void SpectatorSharingUsesReadableNames()
        {
            string shared = _spectator.SharedWith(SpectatorAction.Pause, BindingSlot.Primary, "<Keyboard>/w");
            Assert.AreEqual(SpectatorActionLabels.Of(SpectatorAction.MoveForward), shared);
        }

        [Test]
        public void SetPathWritesOnlyThatSlot()
        {
            int index = _player.IndexOf(GameAction.Reload);
            _player.SetPath(index, BindingSlot.Secondary, "<Keyboard>/g");

            Assert.AreEqual("<Keyboard>/r", _player.PathAt(index, BindingSlot.Primary));
            Assert.AreEqual("<Keyboard>/g", _player.PathAt(index, BindingSlot.Secondary));
            Assert.AreEqual("<Gamepad>/buttonWest", _player.PathAt(index, BindingSlot.Gamepad));
        }

        [Test]
        public void SetModeKeepsThePaths()
        {
            int index = _player.IndexOf(GameAction.Crouch);
            _player.SetMode(index, InputScheme.KeyboardMouse, InputActionMode.Held);

            Assert.IsTrue(_player.TryGet(GameAction.Crouch, out ActionBinding binding));
            Assert.AreEqual(InputActionMode.Held, binding.Mode);
            Assert.AreEqual("<Keyboard>/leftCtrl", binding.PrimaryPath);
        }

        [Test]
        public void KeyboardAndControllerModesAreSeparate()
        {
            int index = _player.IndexOf(GameAction.Sprint);
            _player.SetMode(index, InputScheme.Gamepad, InputActionMode.Held);

            Assert.IsTrue(_player.TryGet(GameAction.Sprint, out ActionBinding binding));
            Assert.AreEqual(InputActionMode.Held, binding.ModeOf(InputScheme.Gamepad));
            Assert.AreEqual(InputActionMode.Held, binding.ModeOf(InputScheme.KeyboardMouse));

            _player.SetMode(index, InputScheme.KeyboardMouse, InputActionMode.Toggle);
            _player.TryGet(GameAction.Sprint, out binding);
            Assert.AreEqual(InputActionMode.Toggle, binding.Mode);
            Assert.AreEqual(InputActionMode.Held,   binding.GamepadMode);
        }

        [Test]
        public void ControllerDefaultsSitAlongsideTheKeys()
        {
            Assert.IsTrue(_player.TryGet(GameAction.Jump, out ActionBinding jump));
            Assert.AreEqual("<Keyboard>/space",      jump.PrimaryPath);
            Assert.AreEqual("<Gamepad>/buttonSouth", jump.GamepadPath);

            Assert.IsTrue(_player.TryGet(GameAction.Sprint, out ActionBinding sprint));
            Assert.AreEqual(InputActionMode.Held,   sprint.Mode);
            Assert.AreEqual(InputActionMode.Toggle, sprint.GamepadMode);
        }

        [Test]
        public void AControllerButtonIsSharedOnlyWithOtherControllerSlots()
        {
            Assert.AreEqual(string.Empty, _player.SharedWith(GameAction.Jump, BindingSlot.Gamepad, "<Gamepad>/buttonSouth"));
            Assert.AreEqual("Jump",       _player.SharedWith(GameAction.Dodge, BindingSlot.Gamepad, "<Gamepad>/buttonSouth"));
        }

        [Test]
        public void SlotsOnlyTakeTheirOwnDevices()
        {
            CollectionAssert.AreEqual(new[] { "<Gamepad>" }, _player.DevicesFor(BindingSlot.Gamepad));
            CollectionAssert.Contains(_player.DevicesFor(BindingSlot.Primary), "<Keyboard>");
            CollectionAssert.Contains(_player.DevicesFor(BindingSlot.Secondary), "<Mouse>");
            Assert.IsNull(_spectator.DevicesFor(BindingSlot.Primary));
        }

        [Test]
        public void TheSpectatorTableHasNoControllerColumn()
        {
            Assert.IsFalse(_spectator.HasSlot(BindingSlot.Gamepad));
            Assert.AreEqual(string.Empty, _spectator.PathAt(0, BindingSlot.Gamepad));
        }

        [Test]
        public void OnlyTheMenuRowsAreFixed()
        {
            Assert.IsFalse(_spectator.IsRebindable(SpectatorAction.Settings));
            Assert.IsTrue(_spectator.IsRebindable(SpectatorAction.Pause));
            Assert.IsFalse(_player.IsRebindable(GameAction.Pause));
            Assert.IsTrue(_player.IsRebindable(GameAction.Jump));
        }
    }
}
