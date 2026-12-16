using System;
using NUnit.Framework;
using CGD.Items;

namespace CGD.Tests
{
    public class ItemStatTraitsTests
    {
        [Test]
        public void ArraysIndexedByStatFitEveryStat()
        {
            foreach (ItemStat stat in Enum.GetValues(typeof(ItemStat)))
                Assert.That((int)stat, Is.LessThan(ItemStatTraits.Count), $"{stat} is past the end of a StatBlock");
        }

        [Test]
        public void TheLastStatCanBeStoredAndRead()
        {
            var block = new StatBlock();
            block.Add(ItemStat.ClimbSpeed, 0.5f);
            Assert.That(block[ItemStat.ClimbSpeed], Is.EqualTo(0.5f));
        }
    }
}
