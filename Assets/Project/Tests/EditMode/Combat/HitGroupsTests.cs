using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using CGD.Combat;

namespace CGD.Tests
{
    // Several volumes of one attack strike as one: a target takes only the highest-priority
    // hit its group offers on a tick, and each group hits a target once per timeline.
    public class HitGroupsTests
    {
        private sealed class Dummy : IDamageable
        {
            public readonly List<float> Taken = new();
            public float Armor => 0f;
            public float ArmorReductionPercent => 0f;
            public void SetArmorReduction(object source, float fraction) { }
            public float MaxHealth => 100f;
            public void TakeDamage(DamageInfo info) => Taken.Add(info.RawDamage);
        }

        private static OfferedHit Offer(IDamageable target, int group, int priority, float damage) =>
            new(group, priority, new ShapeHit(null, target, Vector3.zero, Vector3.zero),
                new DamageInfo(damage, 0f, DamageType.Physical, 1f, default, null), pointHit: false, reportImpact: false);

        [Test]
        public void HighestPriorityWins()
        {
            var groups = new HitGroups();
            var target = new Dummy();
            groups.Offer(Offer(target, 1, 0, 10f));
            groups.Offer(Offer(target, 1, 5, 30f));
            groups.Offer(Offer(target, 1, 2, 20f));

            IReadOnlyList<OfferedHit> winners = groups.TakeWinners();
            Assert.AreEqual(1, winners.Count);
            Assert.AreEqual(30f, winners[0].Info.RawDamage);
        }

        [Test]
        public void TheFirstOfferedWinsATie()
        {
            var groups = new HitGroups();
            var target = new Dummy();
            groups.Offer(Offer(target, 1, 3, 10f));
            groups.Offer(Offer(target, 1, 3, 30f));

            Assert.AreEqual(10f, groups.TakeWinners()[0].Info.RawDamage);
        }

        [Test]
        public void AGroupStrikesATargetOncePerTimeline()
        {
            var groups = new HitGroups();
            var target = new Dummy();
            groups.Offer(Offer(target, 1, 0, 10f));
            groups.TakeWinners();

            groups.Offer(Offer(target, 1, 9, 50f));
            Assert.IsFalse(groups.HasOffers);
            Assert.IsTrue(groups.HasStruck(1, target));
        }

        [Test]
        public void GroupsAndTargetsAreIndependent()
        {
            var groups = new HitGroups();
            var a = new Dummy();
            var b = new Dummy();
            groups.Offer(Offer(a, 1, 0, 10f));
            groups.Offer(Offer(a, 2, 0, 20f));
            groups.Offer(Offer(b, 1, 0, 30f));

            Assert.AreEqual(3, groups.TakeWinners().Count);
        }

        [Test]
        public void ClearForgetsWhoWasStruck()
        {
            var groups = new HitGroups();
            var target = new Dummy();
            groups.Offer(Offer(target, 1, 0, 10f));
            groups.TakeWinners();

            groups.Clear();
            Assert.IsFalse(groups.HasStruck(1, target));
        }

        [Test]
        public void TheContextLandsOnlyTheWinnerAndRecordsIt()
        {
            var ctx = new ActionContext();
            ctx.Clear(2);
            var target = new Dummy();
            ctx.Groups.Offer(Offer(target, 1, 0, 10f));
            ctx.Groups.Offer(Offer(target, 1, 1, 25f));

            ctx.ResolveGroupedHits();

            CollectionAssert.AreEqual(new[] { 25f }, target.Taken);
            Assert.IsTrue(ctx.HitAnything);
            Assert.That(ctx.Struck, Does.Contain(target));
        }
    }
}
