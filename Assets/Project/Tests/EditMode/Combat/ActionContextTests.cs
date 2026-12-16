using NUnit.Framework;
using UnityEngine;
using CGD.Combat;

namespace CGD.Tests
{
    // What a timeline remembers having struck, and the conditions events gate themselves on.
    public class ActionContextTests
    {
        private GameObject _target;

        [TearDown]
        public void TearDown()
        {
            if (_target != null) Object.DestroyImmediate(_target);
        }

        [Test]
        public void RecordHit_NotesTheTargetOnce_AndMarksAHit()
        {
            var ctx = new ActionContext();
            ctx.Clear(1);
            IDamageable target = Target();

            ctx.RecordHit(target);
            ctx.RecordHit(target);

            Assert.That(ctx.HitAnything, Is.True);
            Assert.That(ctx.Struck, Is.EquivalentTo(new[] { target }));
        }

        [Test]
        public void Struck_IsIndependentOfDedup()
        {
            var ctx = new ActionContext();
            ctx.Clear(2);
            IDamageable target = Target();

            // A per-event-dedup hit never enters the shared set, yet a later event must still see it.
            ctx.EventHits[1].Add(target);
            ctx.RecordHit(target);

            Assert.That(ctx.SharedHits, Is.Empty);
            Assert.That(ctx.Struck, Does.Contain(target));
        }

        [Test]
        public void Clear_ForgetsEverything()
        {
            var ctx = new ActionContext();
            ctx.Clear(1);
            ctx.RecordHit(Target());

            ctx.Clear(1);

            Assert.That(ctx.HitAnything, Is.False);
            Assert.That(ctx.Struck, Is.Empty);
        }

        [TestCase(ActionCondition.Always,  false, true)]
        [TestCase(ActionCondition.Always,  true,  true)]
        [TestCase(ActionCondition.IfHit,   false, false)]
        [TestCase(ActionCondition.IfHit,   true,  true)]
        [TestCase(ActionCondition.IfNoHit, false, true)]
        [TestCase(ActionCondition.IfNoHit, true,  false)]
        public void Condition_JudgesWhatWasStruck(ActionCondition condition, bool hit, bool expected)
        {
            var ctx = new ActionContext { HitAnything = hit };
            Assert.That(condition.IsMet(ctx), Is.EqualTo(expected));
        }

        private IDamageable Target()
        {
            _target = new GameObject("Target");
            return _target.AddComponent<Destructible>();
        }
    }
}
