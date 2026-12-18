using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using CGD.Abilities;
using CGD.Stats;

namespace CGD.Tests
{
    public class AbilityCasterTests
    {
        private GameObject _owner;
        private AbilityContext _context;
        private AbilityCaster _caster;
        private bool _canAct;
        private readonly List<Ability> _started = new();
        private readonly List<Ability> _used = new();
        private TestAbility _ability;
        private readonly object _slot = new();
        private readonly object _tome = new();

        [SetUp]
        public void SetUp()
        {
            _owner = new GameObject("Caster");
            _context = new AbilityContext { Stats = _owner.AddComponent<CharacterStats>() };
            _canAct = true;
            _caster = new AbilityCaster(_context, meters: null, canAct: () => _canAct);
            _caster.Started += _started.Add;
            _caster.Used    += _used.Add;

            _ability = NewAbility();
        }

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(_owner);

        private static TestAbility NewAbility(float cooldown = 4f, float castTime = 0f)
        {
            var ability = ScriptableObject.CreateInstance<TestAbility>();
            ability.Cooldown = cooldown;
            ability.CastTime = castTime;
            return ability;
        }

        private void Tick(float seconds) => _caster.Tick(seconds, now: 0f);

        [Test]
        public void AnInstantAbilityGoesOffAtOnce()
        {
            Assert.That(_caster.TryBegin(_ability, _slot), Is.True);

            Assert.That(_ability.Executions, Is.EqualTo(1));
            Assert.That(_caster.IsCasting, Is.False);
            Assert.That(_started, Is.EqualTo(new[] { _ability }));
            Assert.That(_used, Is.EqualTo(new[] { _ability }));
        }

        [Test]
        public void UsingItSpendsTheChargeUntilItRecharges()
        {
            _caster.TryBegin(_ability, _slot);

            Assert.That(_caster.StateOf(_ability).HasCharge, Is.False);
            Assert.That(_caster.TryBegin(_ability, _slot), Is.False);

            Tick(4f);
            Assert.That(_caster.TryBegin(_ability, _slot), Is.True);
            Assert.That(_ability.Executions, Is.EqualTo(2));
        }

        [Test]
        public void ASecondSourceSharesTheCooldown()
        {
            _caster.TryBegin(_ability, _slot);

            Assert.That(_caster.TryBegin(_ability, _tome), Is.False, "the same ability from a tome is on cooldown too");
            Assert.That(_caster.StateOf(_ability), Is.SameAs(_caster.StateOf(_ability)));
        }

        [Test]
        public void EachAbilityHasItsOwnCooldown()
        {
            TestAbility other = NewAbility();
            _caster.TryBegin(_ability, _slot);

            Assert.That(_caster.TryBegin(other, _slot), Is.True);
            Object.DestroyImmediate(other);
        }

        [Test]
        public void NoAbilityHasNoState()
        {
            Assert.That(_caster.StateOf(null), Is.Null);
            Assert.That(_caster.CanStart(null), Is.False);
            Assert.That(_caster.CanAfford(null), Is.False);
        }

        [Test]
        public void AnAbilityThatWouldDoNothingKeepsItsCharge()
        {
            _ability.Executable = false;

            Assert.That(_caster.TryBegin(_ability, _slot), Is.False);

            Assert.That(_caster.StateOf(_ability).HasCharge, Is.True);
            Assert.That(_started, Is.Empty);
        }

        [Test]
        public void NothingStartsWhileThePlayerCannotAct()
        {
            _canAct = false;

            Assert.That(_caster.TryBegin(_ability, _slot), Is.False);
            Assert.That(_ability.Executions, Is.EqualTo(0));
        }

        [Test]
        public void ACastingAbilityGoesOffWhenItsTimeIsUp()
        {
            _ability.CastTime = 1f;

            Assert.That(_caster.TryBegin(_ability, _slot), Is.True);
            Assert.That(_caster.IsCasting, Is.True);
            Assert.That(_ability.Executions, Is.EqualTo(0));
            Assert.That(_started, Is.EqualTo(new[] { _ability }));

            Tick(0.5f);
            Assert.That(_caster.CastProgress, Is.EqualTo(0.5f).Within(0.0001f));
            Assert.That(_ability.Executions, Is.EqualTo(0));

            Tick(0.5f);
            Assert.That(_ability.Executions, Is.EqualTo(1));
            Assert.That(_caster.IsCasting, Is.False);
            Assert.That(_used, Is.EqualTo(new[] { _ability }));
        }

        [Test]
        public void ChargeIsOnlySpentWhenACastGoesOff()
        {
            _ability.CastTime = 1f;
            _caster.TryBegin(_ability, _slot);

            Assert.That(_caster.StateOf(_ability).HasCharge, Is.True);
            Tick(1f);
            Assert.That(_caster.StateOf(_ability).HasCharge, Is.False);
        }

        [Test]
        public void OnlyOneCastRunsAtATime()
        {
            _ability.CastTime = 1f;
            TestAbility other = NewAbility();
            _caster.TryBegin(_ability, _slot);

            Assert.That(_caster.TryBegin(other, _tome), Is.False);
            Object.DestroyImmediate(other);
        }

        [Test]
        public void ACastIsLostWhenThePlayerCanNoLongerAct()
        {
            _ability.CastTime = 1f;
            _caster.TryBegin(_ability, _slot);

            _canAct = false;
            Tick(2f);

            Assert.That(_caster.IsCasting, Is.False);
            Assert.That(_ability.Executions, Is.EqualTo(0));
            Assert.That(_caster.StateOf(_ability).HasCharge, Is.True);
        }

        [Test]
        public void ACastThatBecomesPointlessFizzlesAndKeepsItsCharge()
        {
            _ability.CastTime = 1f;
            _caster.TryBegin(_ability, _slot);

            _ability.Executable = false;
            Tick(1f);

            Assert.That(_ability.Executions, Is.EqualTo(0));
            Assert.That(_caster.StateOf(_ability).HasCharge, Is.True);
        }

        [Test]
        public void OnlyTheSourceThatBeganACastCanCancelIt()
        {
            _ability.CastTime = 1f;
            _caster.TryBegin(_ability, _slot);

            _caster.Cancel(_tome);
            Assert.That(_caster.IsCasting, Is.True);
            Assert.That(_caster.CastSource, Is.SameAs(_slot));

            _caster.Cancel(_slot);
            Assert.That(_caster.IsCasting, Is.False);
        }

        [Test]
        public void CancelWithoutASourceDropsAnyCast()
        {
            _ability.CastTime = 1f;
            _caster.TryBegin(_ability, _slot);

            _caster.Cancel();

            Assert.That(_caster.IsCasting, Is.False);
            Assert.That(_caster.CastProgress, Is.EqualTo(0f));
        }

        [Test]
        public void PotencyScalesThePowerOfTheCast()
        {
            _caster.TryBegin(_ability, _tome, potency: 1.5f);

            Assert.That(_ability.PowerSeen, Is.EqualTo(1.5f).Within(0.0001f));
        }

        [Test]
        public void PotencyAppliesToACastThatTakesTime()
        {
            _ability.CastTime = 1f;
            _caster.TryBegin(_ability, _tome, potency: 2f);
            Tick(1f);

            Assert.That(_ability.PowerSeen, Is.EqualTo(2f).Within(0.0001f));
        }

        [Test]
        public void ResetRefillsEverythingAndStopsTheCast()
        {
            TestAbility slow = NewAbility(castTime: 1f);
            _caster.TryBegin(_ability, _slot);
            _caster.TryBegin(slow, _slot);

            _caster.Reset();

            Assert.That(_caster.IsCasting, Is.False);
            Assert.That(_caster.StateOf(_ability).HasCharge, Is.True);
            Object.DestroyImmediate(slow);
        }

        [Test]
        public void CombatActionsFillEveryAbilitysSurge()
        {
            _ability.ChargeSource = ChargeSource.Surge;
            _ability.Surge = new SurgeSettings { GainPerAction = 0.5f, DrainPerSecond = 0f };
            TestAbility cooldownOnly = NewAbility();

            Assert.That(_caster.StateOf(_ability).HasCharge, Is.False);
            _caster.StateOf(cooldownOnly);

            _caster.OnCombatAction(0f);
            _caster.OnCombatAction(0f);

            Assert.That(_caster.StateOf(_ability).HasCharge, Is.True);
            Assert.That(_caster.TryBegin(_ability, _slot), Is.True);
            Object.DestroyImmediate(cooldownOnly);
        }

        [Test]
        public void TickRechargesEveryAbilityOnce()
        {
            TestAbility other = NewAbility(cooldown: 2f);
            _caster.TryBegin(_ability, _slot);
            _caster.TryBegin(other, _slot);

            Tick(2f);

            Assert.That(_caster.StateOf(_ability).HasCharge, Is.False);
            Assert.That(_caster.StateOf(other).HasCharge, Is.True);
            Object.DestroyImmediate(other);
        }
    }
}
