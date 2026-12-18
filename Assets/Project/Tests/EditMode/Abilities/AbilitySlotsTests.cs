using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using CGD.Abilities;

namespace CGD.Tests
{
    public class AbilitySlotsTests
    {
        private TestAbility _a;
        private TestAbility _b;

        [SetUp]
        public void SetUp()
        {
            _a = ScriptableObject.CreateInstance<TestAbility>();
            _b = ScriptableObject.CreateInstance<TestAbility>();
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(_a);
            Object.DestroyImmediate(_b);
        }

        [Test]
        public void ItHasTheSlotsItWasMadeWithAndTheyStartEmpty()
        {
            var slots = new AbilitySlots(4);

            Assert.That(slots.Count, Is.EqualTo(4));
            Assert.That(slots[0], Is.Null);
            Assert.That(slots[3], Is.Null);
        }

        [Test]
        public void StartingAbilitiesFillTheFirstSlots()
        {
            var slots = new AbilitySlots(4, new Ability[] { _a, null, _b });

            Assert.That(slots[0], Is.SameAs(_a));
            Assert.That(slots[1], Is.Null);
            Assert.That(slots[2], Is.SameAs(_b));
            Assert.That(slots[3], Is.Null);
        }

        [Test]
        public void ExtraStartingAbilitiesAreDropped()
        {
            var slots = new AbilitySlots(1, new Ability[] { _a, _b });

            Assert.That(slots.Count, Is.EqualTo(1));
            Assert.That(slots[0], Is.SameAs(_a));
        }

        [Test]
        public void ItKeepsItsOwnCopyOfTheStartingAbilities()
        {
            var starting = new Ability[] { _a };
            var slots = new AbilitySlots(2, starting);

            starting[0] = _b;

            Assert.That(slots[0], Is.SameAs(_a));
        }

        [Test]
        public void AssigningReplacesWhatWasThereAndSaysWhichSlotChanged()
        {
            var slots = new AbilitySlots(4, new Ability[] { _a });
            var changed = new List<int>();
            slots.Changed += changed.Add;

            Assert.That(slots.Assign(0, _b), Is.True);

            Assert.That(slots[0], Is.SameAs(_b));
            Assert.That(changed, Is.EqualTo(new[] { 0 }));
        }

        [Test]
        public void AssigningWhatIsAlreadyThereChangesNothing()
        {
            var slots = new AbilitySlots(4, new Ability[] { _a });
            int changes = 0;
            slots.Changed += _ => changes++;

            Assert.That(slots.Assign(0, _a), Is.False);
            Assert.That(slots.Clear(1), Is.False, "already empty");
            Assert.That(changes, Is.EqualTo(0));
        }

        [Test]
        public void ClearingEmptiesTheSlot()
        {
            var slots = new AbilitySlots(4, new Ability[] { _a });
            var changed = new List<int>();
            slots.Changed += changed.Add;

            Assert.That(slots.Clear(0), Is.True);

            Assert.That(slots[0], Is.Null);
            Assert.That(changed, Is.EqualTo(new[] { 0 }));
        }

        [Test]
        public void ThereIsNoSuchSlotOutsideItsRange()
        {
            var slots = new AbilitySlots(4);

            Assert.That(slots.IsValid(-1), Is.False);
            Assert.That(slots.IsValid(4), Is.False);
            Assert.That(slots.Assign(-1, _a), Is.False);
            Assert.That(slots.Assign(4, _a), Is.False);
            Assert.That(slots.Clear(9), Is.False);
        }

        [Test]
        public void TheSameAbilityCanSitInSeveralSlots()
        {
            var slots = new AbilitySlots(4);

            Assert.That(slots.Assign(0, _a), Is.True);
            Assert.That(slots.Assign(2, _a), Is.True);

            Assert.That(slots[0], Is.SameAs(slots[2]));
        }

        [Test]
        public void AnAbilityThePlayerCannotCastIsNeverSlotted()
        {
            _a.WhoCanUse = AbilityUsers.Enemy;
            var slots = new AbilitySlots(4, new Ability[] { _a, _b });

            Assert.That(slots[0], Is.Null, "dropped from the starting loadout");
            Assert.That(slots[1], Is.SameAs(_b));
            Assert.That(slots.Assign(2, _a), Is.False);
            Assert.That(slots[2], Is.Null);
        }

        [Test]
        public void ItListsItsSlotsInOrder()
        {
            var slots = new AbilitySlots(3, new Ability[] { _a, null, _b });

            Assert.That(new List<Ability>(slots), Is.EqualTo(new Ability[] { _a, null, _b }));
        }
    }
}
