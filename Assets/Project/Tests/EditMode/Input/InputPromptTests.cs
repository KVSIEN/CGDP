using NUnit.Framework;
using UnityEngine;
using CGD.Input;

namespace CGD.Tests
{
    public class InputPromptTests
    {
        private InputBindingSettings _settings;

        [SetUp]
        public void SetUp()
        {
            _settings = ScriptableObject.CreateInstance<InputBindingSettings>();
            _settings.ResetToDefaults();
        }

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(_settings);

        [TestCase("Left Button", "LMB")]
        [TestCase("Right Button", "RMB")]
        [TestCase("Left Shift", "Shift")]
        [TestCase("Right Ctrl", "Ctrl")]
        [TestCase("Escape", "Esc")]
        [TestCase("Scroll/Down", "Wheel Down")]
        [TestCase("Scroll/Up", "Wheel Up")]
        [TestCase("E", "E")]
        [TestCase("", InputPromptLabels.Unbound)]
        public void AbbreviatesLongControlNames(string readable, string expected) =>
            Assert.AreEqual(expected, InputPromptLabels.Abbreviate(readable));

        [Test]
        public void UnboundPathIsTheUnboundMark() =>
            Assert.AreEqual(InputPromptLabels.Unbound, InputPromptLabels.Short(""));

        [Test]
        public void DefaultBindingsShowTheirKeys()
        {
            Assert.AreEqual("E", _settings.PromptFor(GameAction.Interact));
            Assert.AreEqual("C", _settings.PromptFor(GameAction.Dodge));
            Assert.AreEqual("RMB", _settings.PromptFor(GameAction.AimDownSights));
        }

        [Test]
        public void AnActionWithNoBindingShowsTheUnboundMark() =>
            Assert.AreEqual(InputPromptLabels.Unbound, _settings.PromptFor(GameAction.LastWeapon));

        [Test]
        public void TheSecondaryBindingShowsWhenThePrimaryIsEmpty()
        {
            for (int i = 0; i < _settings.Bindings.Count; i++)
            {
                if (_settings.Bindings[i].Action != GameAction.Reload) continue;
                ActionBinding binding = _settings.Bindings[i];
                binding.PrimaryPath   = "";
                binding.SecondaryPath = "<Keyboard>/g";
                _settings.Bindings[i] = binding;
            }

            Assert.AreEqual("G", _settings.PromptFor(GameAction.Reload));
        }

        [TestCase(GamepadFamily.Xbox,        "A")]
        [TestCase(GamepadFamily.PlayStation, "Cross")]
        [TestCase(GamepadFamily.Nintendo,    "B")]
        public void ControllerButtonsUseTheirFamilysNames(GamepadFamily family, string expected) =>
            Assert.AreEqual(expected, InputPromptLabels.Short("<Gamepad>/buttonSouth", family));

        [Test]
        public void TheDPadReadsTheSameOnEveryController()
        {
            Assert.AreEqual("D-Pad Up", InputPromptLabels.Short("<Gamepad>/dpad/up", GamepadFamily.Xbox));
            Assert.AreEqual("D-Pad Up", InputPromptLabels.Full("<Gamepad>/dpad/up", GamepadFamily.PlayStation, omitDevice: false));
        }

        [Test]
        public void PromptsForTheControllerShowItsBinding()
        {
            Assert.AreEqual("Y",  _settings.PromptFor(GameAction.Interact, InputScheme.Gamepad));
            Assert.AreEqual("LT", _settings.PromptFor(GameAction.AimDownSights, InputScheme.Gamepad));
            Assert.AreEqual("E",  _settings.PromptFor(GameAction.Interact, InputScheme.KeyboardMouse));
        }

        [Test]
        public void AnActionWithNoControllerBindingShowsTheUnboundMarkOnTheController() =>
            Assert.AreEqual(InputPromptLabels.Unbound, _settings.PromptFor(GameAction.Map, InputScheme.Gamepad));

        [Test]
        public void SwitchingDeviceRedrawsPromptsOnce()
        {
            int raised = 0;
            _settings.Changed += () => raised++;

            _settings.SetActiveDevice(InputScheme.Gamepad, GamepadFamily.PlayStation);
            _settings.SetActiveDevice(InputScheme.Gamepad, GamepadFamily.PlayStation);

            Assert.AreEqual(1, raised);
            Assert.AreEqual("Triangle", _settings.PromptFor(GameAction.Interact));
        }

        [Test]
        public void FaceButtonsCarryTheirPadsColour()
        {
            Assert.IsTrue(InputPromptLabels.ColorOf("<Gamepad>/buttonNorth", GamepadFamily.Xbox).HasValue);
            Assert.AreNotEqual(InputPromptLabels.ColorOf("<Gamepad>/buttonNorth", GamepadFamily.Xbox),
                               InputPromptLabels.ColorOf("<Gamepad>/buttonNorth", GamepadFamily.PlayStation));
            Assert.IsNull(InputPromptLabels.ColorOf("<Gamepad>/buttonNorth", GamepadFamily.Nintendo));
            Assert.IsNull(InputPromptLabels.ColorOf("<Gamepad>/rightTrigger", GamepadFamily.Xbox));
            Assert.IsNull(InputPromptLabels.ColorOf("<Keyboard>/e", GamepadFamily.Xbox));
        }

        [Test]
        public void RichPromptsTintOnlyControllerFaceButtons()
        {
            Assert.AreEqual("E", _settings.RichPromptFor(GameAction.Interact));

            _settings.SetActiveDevice(InputScheme.Gamepad, GamepadFamily.PlayStation);
            string rich = _settings.RichPromptFor(GameAction.Interact);
            StringAssert.StartsWith("<color=#", rich);
            StringAssert.Contains(">Triangle</color>", rich);
            Assert.AreEqual("R2", _settings.RichPromptFor(GameAction.Attack));
        }

        [Test]
        public void BoundIsPerDevice()
        {
            Assert.IsTrue(_settings.IsBound(GameAction.Weapon1));
            _settings.SetActiveDevice(InputScheme.Gamepad, GamepadFamily.Xbox);
            Assert.IsFalse(_settings.IsBound(GameAction.Weapon1));
            Assert.IsTrue(_settings.IsBound(GameAction.Jump));
        }

        [Test]
        public void ChangedIsRaisedByNotifyChanged()
        {
            int raised = 0;
            _settings.Changed += () => raised++;
            _settings.NotifyChanged();
            Assert.AreEqual(1, raised);
        }
    }
}
