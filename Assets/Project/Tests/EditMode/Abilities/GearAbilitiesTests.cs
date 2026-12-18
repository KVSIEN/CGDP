using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using CGD.Abilities;
using CGD.Items;
using CGD.Perks;

namespace CGD.Tests
{
    public class GearAbilitiesTests
    {
        private readonly List<Object> _made = new();
        private TestAbility _own;
        private TestAbility _dash;
        private TestAbility _heal;
        private AbilitySlots _slots;
        private GearAbilities _grants;
        private ArmorDefinition _armor;

        [SetUp]
        public void SetUp()
        {
            _own   = Make<TestAbility>();
            _dash  = Make<TestAbility>();
            _heal  = Make<TestAbility>();
            _armor = Make<ArmorDefinition>();
            _slots  = new AbilitySlots(4, new Ability[] { _own });
            _grants = new GearAbilities(_slots, new Ability[] { _own });
        }

        [TearDown]
        public void TearDown()
        {
            foreach (Object made in _made) Object.DestroyImmediate(made);
        }

        private T Make<T>() where T : ScriptableObject
        {
            var made = ScriptableObject.CreateInstance<T>();
            _made.Add(made);
            return made;
        }

        // A piece of gear carrying a perk for each ability.
        private ItemInstance Gear(params Ability[] abilities)
        {
            var perks = new List<GearPerk>();
            foreach (Ability ability in abilities)
            {
                var perk = Make<AbilityPerk>();
                var serialized = new SerializedObject(perk);
                serialized.FindProperty("_ability").objectReferenceValue = ability;
                serialized.ApplyModifiedPropertiesWithoutUndo();
                perks.Add(perk);
            }

            ItemInstance item = _armor.CreateInstance();
            item.SetPerks(perks);
            return item;
        }

        [Test]
        public void GearWithoutAbilitiesGrantsNothing()
        {
            _grants.Refresh(new[] { _armor.CreateInstance() });

            Assert.That(_grants.Granted, Is.Empty);
        }

        [Test]
        public void ANewAbilityGoesIntoTheFirstFreeSlot()
        {
            _grants.Refresh(new[] { Gear(_dash) });

            Assert.That(_grants.Granted, Is.EqualTo(new[] { _dash }));
            Assert.That(_slots[0], Is.SameAs(_own));
            Assert.That(_slots[1], Is.SameAs(_dash));
        }

        [Test]
        public void ItNeverPushesAnotherAbilityOut()
        {
            var full = new AbilitySlots(2, new Ability[] { _own, _heal });
            var grants = new GearAbilities(full, new Ability[] { _own, _heal });

            grants.Refresh(new[] { Gear(_dash) });

            Assert.That(grants.Granted, Is.EqualTo(new[] { _dash }), "still granted, to be slotted by choice");
            Assert.That(full[0], Is.SameAs(_own));
            Assert.That(full[1], Is.SameAs(_heal));
        }

        [Test]
        public void TakingTheGearOffTakesItsAbilitiesBack()
        {
            ItemInstance gear = Gear(_dash, _heal);
            _grants.Refresh(new[] { gear });

            _grants.Refresh(new ItemInstance[0]);

            Assert.That(_grants.Granted, Is.Empty);
            Assert.That(_slots[0], Is.SameAs(_own));
            Assert.That(_slots[1], Is.Null);
            Assert.That(_slots[2], Is.Null);
        }

        [Test]
        public void ItClearsWhereverThePlayerMovedTheAbility()
        {
            ItemInstance gear = Gear(_dash);
            _grants.Refresh(new[] { gear });
            _slots.Clear(1);
            _slots.Assign(3, _dash);

            _grants.Refresh(new ItemInstance[0]);

            Assert.That(_slots[3], Is.Null);
        }

        [Test]
        public void ThePlayersOwnAbilitiesStayWhateverTheGearDoes()
        {
            ItemInstance gear = Gear(_own);
            _grants.Refresh(new[] { gear });
            Assert.That(_grants.Granted, Is.EqualTo(new[] { _own }));

            _grants.Refresh(new ItemInstance[0]);

            Assert.That(_slots[0], Is.SameAs(_own));
        }

        [Test]
        public void AnAbilityTwoPiecesGrantIsGrantedOnceAndStaysUntilBothAreOff()
        {
            ItemInstance a = Gear(_dash);
            ItemInstance b = Gear(_dash);

            _grants.Refresh(new[] { a, b });
            Assert.That(_grants.Granted, Is.EqualTo(new[] { _dash }));

            _grants.Refresh(new[] { b });
            Assert.That(_slots[1], Is.SameAs(_dash));

            _grants.Refresh(new ItemInstance[0]);
            Assert.That(_slots[1], Is.Null);
        }

        [Test]
        public void AnAbilityThePlayerClearedIsNotPutBackWhileTheGearStaysOn()
        {
            ItemInstance gear = Gear(_dash);
            _grants.Refresh(new[] { gear });
            _slots.Clear(1);

            _grants.Refresh(new[] { gear, _armor.CreateInstance() });

            Assert.That(_slots[1], Is.Null);
            Assert.That(_grants.Granted, Is.EqualTo(new[] { _dash }));
        }

        [Test]
        public void AnAbilityAlreadySlottedIsNotSlottedTwice()
        {
            _slots.Assign(2, _dash);

            _grants.Refresh(new[] { Gear(_dash) });

            Assert.That(_slots[1], Is.Null);
            Assert.That(_slots[2], Is.SameAs(_dash));
        }

        [Test]
        public void AbilitiesThePlayerCannotCastAreNotGranted()
        {
            _dash.WhoCanUse = AbilityUsers.Enemy;

            _grants.Refresh(new[] { Gear(_dash, _heal) });

            Assert.That(_grants.Granted, Is.EqualTo(new[] { _heal }));
        }

        [Test]
        public void ItSaysWhenWhatIsGrantedChanges()
        {
            int changes = 0;
            _grants.Changed += () => changes++;
            ItemInstance gear = Gear(_dash);

            _grants.Refresh(new[] { gear });
            _grants.Refresh(new[] { gear });
            _grants.Refresh(new ItemInstance[0]);

            Assert.That(changes, Is.EqualTo(2), "once on, once off; nothing for an unchanged refresh");
        }

        [Test]
        public void AvailableIsTheOwnAbilitiesThenTheGearsOnce()
        {
            Assert.That(_grants.Available, Is.EqualTo(new[] { _own }));

            _grants.Refresh(new[] { Gear(_dash, _own, _heal) });
            Assert.That(_grants.Available, Is.EqualTo(new[] { _own, _dash, _heal }));
            Assert.That(_grants.IsOwn(_own), Is.True);
            Assert.That(_grants.IsOwn(_dash), Is.False);

            _grants.Refresh(new ItemInstance[0]);
            Assert.That(_grants.Available, Is.EqualTo(new[] { _own }));
        }
    }
}
