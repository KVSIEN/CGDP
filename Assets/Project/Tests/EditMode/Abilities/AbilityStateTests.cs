using NUnit.Framework;
using UnityEngine;
using CGD.Abilities;
using CGD.Items;
using CGD.Stats;

namespace CGD.Tests
{
    public class AbilityStateTests
    {
        private TestAbility _ability;
        private GameObject _owner;
        private CharacterStats _stats;

        [SetUp]
        public void SetUp()
        {
            _ability = ScriptableObject.CreateInstance<TestAbility>();
            _ability.Cooldown = 4f;
            _owner = new GameObject("Stats");
            _stats = _owner.AddComponent<CharacterStats>();
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(_ability);
            Object.DestroyImmediate(_owner);
        }

        [Test]
        public void ItStartsFullAndReady()
        {
            _ability.MaxCharges = 3;
            var state = new AbilityState(_ability);

            Assert.That(state.Charges, Is.EqualTo(3));
            Assert.That(state.HasCharge, Is.True);
            Assert.That(state.ReadyRatio, Is.EqualTo(1f));
        }

        [Test]
        public void SpendingTheOnlyChargeStartsTheRecharge()
        {
            var state = new AbilityState(_ability);
            state.Spend(cooldown: 4f);

            Assert.That(state.Charges, Is.EqualTo(0));
            Assert.That(state.ReadyRatio, Is.EqualTo(0f));

            state.Tick(2f, now: 2f, cooldown: 4f);
            Assert.That(state.ReadyRatio, Is.EqualTo(0.5f).Within(0.0001f));

            state.Tick(2f, now: 4f, cooldown: 4f);
            Assert.That(state.Charges, Is.EqualTo(1));
        }

        [Test]
        public void SpentChargesRechargeOneAfterAnother()
        {
            _ability.MaxCharges = 2;
            var state = new AbilityState(_ability);
            state.Spend(4f);
            state.Spend(4f);
            Assert.That(state.Charges, Is.EqualTo(0));

            state.Tick(4f, 4f, 4f);
            Assert.That(state.Charges, Is.EqualTo(1));
            Assert.That(state.ReadyRatio, Is.EqualTo(1f), "ready while it has a charge");

            state.Tick(4f, 8f, 4f);
            Assert.That(state.Charges, Is.EqualTo(2));
        }

        [Test]
        public void SpendingFromAPartlyChargedAbilityKeepsTheRechargeRunning()
        {
            _ability.MaxCharges = 2;
            var state = new AbilityState(_ability);
            state.Spend(4f);
            state.Tick(3f, 3f, 4f);

            state.Spend(4f);
            state.Tick(1f, 4f, 4f);

            Assert.That(state.Charges, Is.EqualTo(1), "the recharge begun by the first use finished");
        }

        [Test]
        public void ItNeverHoldsMoreThanItsMaximum()
        {
            var state = new AbilityState(_ability);
            state.Tick(100f, 100f, 4f);

            Assert.That(state.Charges, Is.EqualTo(1));
        }

        [Test]
        public void ResetRefillsEveryCharge()
        {
            _ability.MaxCharges = 2;
            var state = new AbilityState(_ability);
            state.Spend(4f);
            state.Spend(4f);

            state.Reset();

            Assert.That(state.Charges, Is.EqualTo(2));
            Assert.That(state.ReadyRatio, Is.EqualTo(1f));
        }

        [Test]
        public void CooldownReductionShortensTheRecharge()
        {
            _stats.Add(ItemStat.CooldownReduction, StatModifierOp.Additive, 0.25f, this);

            Assert.That(AbilityState.CooldownOf(_ability, _stats), Is.EqualTo(3f).Within(0.0001f));
        }

        [Test]
        public void AFasterCastStatShortensTheCastTime()
        {
            _ability.CastTime = 2f;
            _stats.Add(ItemStat.CastTime, StatModifierOp.Multiplicative, -0.5f, this);

            Assert.That(AbilityState.CastTimeOf(_ability, _stats), Is.EqualTo(1f).Within(0.0001f));
        }

        [Test]
        public void ACostlessAbilityIsAlwaysAffordable()
        {
            Assert.That(new AbilityState(_ability).CanAfford(null), Is.True);
        }

        [Test]
        public void ASurgeCostNeedsTheGaugeToHaveFilled()
        {
            _ability.Surge = new SurgeSettings { GainPerAction = 0.1f, DrainPerSecond = 0f };
            _ability.SurgeCost = 0.3f;
            var state = new AbilityState(_ability);
            Assert.That(state.CanAfford(null), Is.False);

            for (int i = 0; i < 3; i++) state.OnCombatAction(now: 0f);

            Assert.That(state.CanAfford(null), Is.True);
            Assert.That(state.TryPay(null, out float spent), Is.True);
            Assert.That(spent, Is.EqualTo(0.3f));
            Assert.That(state.Surge, Is.EqualTo(0f).Within(0.0001f));
        }

        [Test]
        public void PayingFailsWithoutTheSurge()
        {
            _ability.Surge = new SurgeSettings { GainPerAction = 0.1f };
            _ability.SurgeCost = 0.5f;
            var state = new AbilityState(_ability);

            Assert.That(state.TryPay(null, out _), Is.False);
        }

        [Test]
        public void AScalingAbilitySpendsEverythingUpToItsMaximum()
        {
            _ability.Surge = new SurgeSettings { GainPerAction = 0.5f, DrainPerSecond = 0f };
            _ability.SurgeCost = 0.2f;
            _ability.Scaling = new ResourceScaling { MaxSpend = 0.8f, MaxPower = 3f };
            var state = new AbilityState(_ability);
            state.OnCombatAction(0f);
            state.OnCombatAction(0f);

            Assert.That(state.TryPay(null, out float spent), Is.True);
            Assert.That(spent, Is.EqualTo(0.8f).Within(0.0001f));

            var ctx = new AbilityContext { Stats = _stats };
            state.Prepare(ctx, spent);
            Assert.That(ctx.Power, Is.EqualTo(3f).Within(0.0001f));
        }

        [Test]
        public void AbilityPowerFromTheCasterScalesTheCast()
        {
            _stats.Add(ItemStat.AbilityPower, StatModifierOp.Multiplicative, 0.5f, this);
            var ctx = new AbilityContext { Stats = _stats };

            new AbilityState(_ability).Prepare(ctx, surgeSpent: 0f);

            Assert.That(ctx.Power, Is.EqualTo(1.5f).Within(0.0001f));
        }

        [Test]
        public void ASurgeChargedAbilityStartsEmptyAndEarnsChargesFromFighting()
        {
            _ability.ChargeSource = ChargeSource.Surge;
            _ability.Surge = new SurgeSettings { GainPerAction = 0.5f, DrainPerSecond = 0f };
            var state = new AbilityState(_ability);
            Assert.That(state.Charges, Is.EqualTo(0));

            state.OnCombatAction(0f);
            Assert.That(state.Charges, Is.EqualTo(0));
            state.OnCombatAction(0f);
            Assert.That(state.Charges, Is.EqualTo(1));
            Assert.That(state.Surge, Is.EqualTo(0f).Within(0.0001f), "a full gauge empties into the charge");
        }

        [Test]
        public void ASurgeChargedAbilityIgnoresTheCooldown()
        {
            _ability.ChargeSource = ChargeSource.Surge;
            _ability.Surge = new SurgeSettings { GainPerAction = 0.5f };
            var state = new AbilityState(_ability);

            state.Tick(100f, 100f, 4f);

            Assert.That(state.Charges, Is.EqualTo(0));
        }
    }
}
