using NUnit.Framework;
using UnityEngine;
using CGD.Abilities;

namespace CGD.Tests
{
    // Burrow's relocation event: surfaces beside the target through the caster's relocator, or stops the timeline.
    public class BurrowAbilityTests
    {
        private sealed class FakeRelocator : IUnseenRelocator
        {
            public bool  Allows = true;
            public float AskedMax, AskedWithin;
            public int   Asked;

            public bool CanRelocateUnseen(float maxDistance) => true;
            public bool TryRelocateUnseen(float maxDistance) => true;

            public bool TryRelocateNearTarget(float maxDistance, float within)
            {
                Asked++;
                AskedMax    = maxDistance;
                AskedWithin = within;
                return Allows;
            }
        }

        private GameObject _caster;

        [SetUp]
        public void SetUp() => _caster = new GameObject("Caster");

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(_caster);

        private AbilityActionContext Playing(FakeRelocator relocator) =>
            new() { Caster = new AbilityContext { CasterTransform = _caster.transform, Relocator = relocator } };

        [Test]
        public void NeedsACasterThatCanRelocate()
        {
            var relocate = new RelocateEvent();
            Assert.IsFalse(relocate.IsMet(new AbilityContext { CasterTransform = _caster.transform }));
            Assert.IsTrue(relocate.IsMet(new AbilityContext { CasterTransform = _caster.transform, Relocator = new FakeRelocator() }));
        }

        [Test]
        public void SurfacesBesideTheTargetWithinItsReach()
        {
            var relocator = new FakeRelocator();
            AbilityActionContext ctx = Playing(relocator);
            new RelocateEvent().OnEnter(ctx);

            Assert.AreEqual(1, relocator.Asked);
            Assert.AreEqual(25f, relocator.AskedMax);
            Assert.AreEqual(2f, relocator.AskedWithin);
            Assert.IsFalse(ctx.Cancelled);
        }

        [Test]
        public void StopsTheTimelineWhenThereIsNowhereToSurface()
        {
            AbilityActionContext ctx = Playing(new FakeRelocator { Allows = false });
            new RelocateEvent().OnEnter(ctx);

            Assert.IsTrue(ctx.Cancelled);
        }
    }
}
