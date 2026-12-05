using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using CGD.Core;
using CGD.Expedition;
using CGD.Items;

namespace CGD.Tests
{
    public class RunStarterKitTests
    {
        private ResourceDefinition _scrap;
        private ResourceDefinition _rounds;
        private ArmorDefinition    _vest;
        private RunStarterKit      _kit;

        [SetUp]
        public void CreateKit()
        {
            _scrap  = ScriptableObject.CreateInstance<ResourceDefinition>();
            _rounds = ScriptableObject.CreateInstance<ResourceDefinition>();
            _vest   = ScriptableObject.CreateInstance<ArmorDefinition>();
            _kit    = ScriptableObject.CreateInstance<RunStarterKit>();
            SetField(_kit, "_gear", new GearDefinition[] { _vest });
            SetField(_kit, "_gearCount", new IntRange(1, 1));
            SetField(_kit, "_supplies", new List<StarterSupply>
            {
                new() { Item = _rounds, Count = new IntRange(20, 40), Part = StarterKitPart.Weapon },
                new() { Item = _scrap,  Count = new IntRange(2, 5),   Part = StarterKitPart.Supplies },
            });
        }

        [TearDown]
        public void Clean()
        {
            Object.DestroyImmediate(_kit);
            Object.DestroyImmediate(_scrap);
            Object.DestroyImmediate(_rounds);
            Object.DestroyImmediate(_vest);
        }

        [Test]
        public void EachLineWaitsInItsOwnPart()
        {
            StarterKitRoll roll = _kit.Roll(new Seed(42));

            Assert.That(roll.Part(StarterKitPart.Weapon).CountOf(_rounds), Is.InRange(20, 40));
            Assert.AreEqual(0, roll.Part(StarterKitPart.Weapon).CountOf(_scrap));
            Assert.That(roll.Part(StarterKitPart.Supplies).CountOf(_scrap), Is.InRange(2, 5));
            Assert.AreEqual(0, roll.Part(StarterKitPart.Supplies).CountOf(_rounds));
            Assert.AreEqual(1, roll.Part(StarterKitPart.Gear).Items.Count);
            Assert.AreSame(_vest, roll.Part(StarterKitPart.Gear).Items[0].Definition);
        }

        [Test]
        public void TheSameSeedRollsTheSameKit()
        {
            StarterKitRoll first  = _kit.Roll(new Seed(7));
            StarterKitRoll second = _kit.Roll(new Seed(7));

            Assert.AreEqual(first.Part(StarterKitPart.Weapon).CountOf(_rounds), second.Part(StarterKitPart.Weapon).CountOf(_rounds));
            Assert.AreEqual(first.Part(StarterKitPart.Supplies).CountOf(_scrap), second.Part(StarterKitPart.Supplies).CountOf(_scrap));
            Assert.AreEqual(first.Part(StarterKitPart.Gear).Items[0].Seed, second.Part(StarterKitPart.Gear).Items[0].Seed);
        }

        [Test]
        public void APartWithNothingInItIsEmpty()
        {
            SetField(_kit, "_supplies", new List<StarterSupply>());
            StarterKitRoll roll = _kit.Roll(new Seed(3));

            Assert.IsTrue(roll.IsEmpty(StarterKitPart.Weapon));
            Assert.IsTrue(roll.IsEmpty(StarterKitPart.Supplies));
            Assert.IsFalse(roll.IsEmpty(StarterKitPart.Gear));
        }

        private static void SetField(object target, string field, object value) =>
            target.GetType().GetField(field, BindingFlags.Instance | BindingFlags.NonPublic).SetValue(target, value);
    }
}
