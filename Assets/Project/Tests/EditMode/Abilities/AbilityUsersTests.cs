using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using CGD.Abilities;
using CGD.Combat;
using CGD.Items;
using CGD.Perks;

namespace CGD.Tests
{
    public class AbilityUsersTests
    {
        private readonly List<Object> _made = new();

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

        private TimelineAbility TimelineOf(params IActionEvent[] events)
        {
            var timeline = Make<ActionTimeline>();
            timeline.Events = events;
            var ability = Make<TimelineAbility>();
            ability.Timeline = timeline;
            return ability;
        }

        [Test]
        public void AnAbilityWorksForEveryoneUnlessItSaysOtherwise()
        {
            Assert.That(Make<TestAbility>().Users, Is.EqualTo(AbilityUsers.Anyone));
        }

        [Test]
        public void UsableByAsksForEveryoneNamed()
        {
            TestAbility ability = Make<TestAbility>();
            ability.WhoCanUse = AbilityUsers.Player;

            Assert.That(ability.UsableBy(AbilityUsers.Player), Is.True);
            Assert.That(ability.UsableBy(AbilityUsers.Enemy), Is.False);
            Assert.That(ability.UsableBy(AbilityUsers.Anyone), Is.False);
        }

        [Test]
        public void AbilitiesThatNeedAnEnemysPartsAreTheirs()
        {
            Assert.That(Make<AmbushAbility>().Users, Is.EqualTo(AbilityUsers.Enemy));
            Assert.That(Make<IntangibleAbility>().Users, Is.EqualTo(AbilityUsers.Enemy));
            Assert.That(Make<PhaseShiftAbility>().Users, Is.EqualTo(AbilityUsers.Enemy));
            Assert.That(Make<SummonAbility>().Users, Is.EqualTo(AbilityUsers.Enemy));
            Assert.That(Make<SmokeDashAbility>().Users, Is.EqualTo(AbilityUsers.Enemy));
        }

        [Test]
        public void ATimelineWithoutRestrictedEventsWorksForEveryone()
        {
            Assert.That(TimelineOf().Users, Is.EqualTo(AbilityUsers.Anyone));
        }

        [Test]
        public void ATimelineTakesTheMostRestrictedOfItsEvents()
        {
            Assert.That(TimelineOf(new RelocateEvent()).Users, Is.EqualTo(AbilityUsers.Enemy));
            Assert.That(TimelineOf(new ReflectEvent()).Users, Is.EqualTo(AbilityUsers.Player));
            Assert.That(TimelineOf(new RelocateEvent(), new ReflectEvent()).Users, Is.EqualTo(AbilityUsers.None));
        }

        [Test]
        public void AnAbilityAimedAtAnEnemysTargetIsTheEnemys()
        {
            TimelineAbility ability = TimelineOf();
            ability.NeedsAimPoint = true;

            Assert.That(ability.Users, Is.EqualTo(AbilityUsers.Enemy));
        }

        [Test]
        public void AnAbilityPerkOnlyFitsAnAbilityThePlayerCanCast()
        {
            var perk = Make<AbilityPerk>();
            var serialized = new SerializedObject(perk);
            serialized.FindProperty("_fits").intValue = (int)PerkFits.Armor;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            ItemInstance armor = Make<ArmorDefinition>().CreateInstance();

            Assert.That(perk.Fits(armor), Is.False, "no ability");

            TestAbility ability = Make<TestAbility>();
            serialized.FindProperty("_ability").objectReferenceValue = ability;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            Assert.That(perk.Fits(armor), Is.True);

            ability.WhoCanUse = AbilityUsers.Enemy;
            Assert.That(perk.Fits(armor), Is.False, "an enemy's ability never rolls on gear");
        }
    }
}
