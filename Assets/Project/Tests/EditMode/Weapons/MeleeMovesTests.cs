using NUnit.Framework;
using UnityEngine;
using CGD.Weapons;

namespace CGD.Tests
{
    // How a press branches: heavy finishers by the light step they follow, and openers for what
    // the wielder is doing, which only ever open a combo.
    public class MeleeMovesTests
    {
        private MeleeWeaponData _data;
        private MeleeAttackStep _heavy;
        private MeleeAttackStep _afterSecond;
        private MeleeAttackStep _air, _dodge, _sprint;

        [SetUp]
        public void SetUp()
        {
            _data = ScriptableObject.CreateInstance<MeleeWeaponData>();
            _data.LightCombo  = new[] { new MeleeAttackStep(), new MeleeAttackStep(), new MeleeAttackStep() };
            _data.HeavyAttack = _heavy = new MeleeAttackStep();
            _afterSecond = new MeleeAttackStep();
            _data.HeavyFinishers = new[]
            {
                new OptionalMeleeAttack { Enabled = false },
                new OptionalMeleeAttack { Enabled = true, Step = _afterSecond },
            };
            _data.AirAttack    = new OptionalMeleeAttack { Enabled = true, Step = _air    = new MeleeAttackStep() };
            _data.DodgeAttack  = new OptionalMeleeAttack { Enabled = true, Step = _dodge  = new MeleeAttackStep() };
            _data.SprintAttack = new OptionalMeleeAttack { Enabled = true, Step = _sprint = new MeleeAttackStep() };
            _data.DodgeAttackWindow = 0.4f;
        }

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(_data);

        private MeleeMove Pick(ComboState combo, bool heavy) => Pick(combo, heavy, MeleeMoveContext.Standing);

        private MeleeMove Pick(ComboState combo, bool heavy, MeleeMoveContext context) =>
            MeleeMoves.Pick(_data, combo, 0f, heavy, context);

        private static ComboState After(int step, int count = 3)
        {
            var combo = new ComboState();
            combo.Begin(step, count);
            return combo;
        }

        [Test]
        public void HeavyAfterALightStepWithAFinisherIsThatFinisher()
        {
            MeleeMove move = Pick(After(1), heavy: true);
            Assert.AreSame(_afterSecond, move.Step);
            Assert.AreEqual(MeleeMove.FinisherIndexBase - 1, move.AnimationIndex);
            Assert.IsTrue(move.IsHeavy);
            Assert.AreEqual(-1, move.ComboStep);
        }

        [Test]
        public void HeavyAfterAStepWithoutOneIsTheHeavyAttack()
        {
            Assert.AreSame(_heavy, Pick(After(0), heavy: true).Step);   // entry 0 is off
            Assert.AreSame(_heavy, Pick(After(2), heavy: true).Step);   // past the list
            Assert.AreSame(_heavy, Pick(new ComboState(), heavy: true).Step);
        }

        [Test]
        public void MidComboALightPressIsTheNextStepWhateverTheWielderDoes()
        {
            var airborneJustDodged = new MeleeMoveContext(airborne: true, sprinting: true, sinceDodge: 0.1f);
            MeleeMove move = Pick(After(0), heavy: false, airborneJustDodged);
            Assert.AreSame(_data.LightCombo[1], move.Step);
            Assert.AreEqual(1, move.ComboStep);
        }

        [Test]
        public void OpenersStandInForTheFirstStep()
        {
            MeleeMove move = Pick(new ComboState(), heavy: false, new MeleeMoveContext(false, true, float.PositiveInfinity));
            Assert.AreSame(_sprint, move.Step);
            Assert.AreEqual(MeleeMove.SprintIndex, move.AnimationIndex);
            Assert.AreEqual(0, move.ComboStep);
            Assert.IsFalse(move.IsHeavy);
        }

        [Test]
        public void AirBeatsDodgeBeatsSprint()
        {
            var combo = new ComboState();
            Assert.AreSame(_air,    Pick(combo, false, new MeleeMoveContext(true,  true, 0.1f)).Step);
            Assert.AreSame(_dodge,  Pick(combo, false, new MeleeMoveContext(false, true, 0.1f)).Step);
            Assert.AreSame(_sprint, Pick(combo, false, new MeleeMoveContext(false, true, 1f)).Step);
        }

        [Test]
        public void TheDodgeAttackOnlyFollowsADodgeClosely()
        {
            Assert.AreSame(_data.LightCombo[0], Pick(new ComboState(), false, new MeleeMoveContext(false, false, 0.5f)).Step);
        }

        [Test]
        public void AnOpenerLeftOffIsTheFirstStep()
        {
            _data.AirAttack.Enabled = false;
            Assert.AreSame(_data.LightCombo[0], Pick(new ComboState(), false, new MeleeMoveContext(true, false, float.PositiveInfinity)).Step);
        }

        [Test]
        public void ComboRemembersTheLastStepOnlyWhileOpen()
        {
            var combo = After(2);
            Assert.AreEqual(2, combo.LastStepAt(0f));
            combo.Release(0f, 1f);
            Assert.AreEqual(-1, combo.LastStepAt(2f));
        }
    }
}
