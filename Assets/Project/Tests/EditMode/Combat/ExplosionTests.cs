using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using CGD.Combat;

namespace CGD.Tests
{
    // The one explosion grenades, payloads, traps and kamikazes set off: who it reaches and how
    // hard each is hit.
    public class ExplosionTests
    {
        // Far from anything a scene might hold, so only these objects are queried.
        private static readonly Vector3 Origin = new(0f, 2000f, 0f);
        private const float Radius = 6f;

        private readonly List<GameObject> _made = new();

        [TearDown]
        public void TearDown()
        {
            foreach (GameObject go in _made) Object.DestroyImmediate(go);
            _made.Clear();
        }

        [Test]
        public void WithoutFalloff_EveryoneInsideTakesTheFullHit()
        {
            Target near = Body(new Vector3(0f, 0f, 1.5f));
            Target far  = Body(new Vector3(0f, 0f, 5f));
            Explosion.Detonate(Request(20f));

            Assert.That(near.Taken, Is.EqualTo(new[] { 20f }));
            Assert.That(far.Taken,  Is.EqualTo(new[] { 20f }));
        }

        [Test]
        public void Falloff_HitsTheFarOneLessThanTheNearOne()
        {
            Target near = Body(new Vector3(0f, 0f, 1.5f));
            Target far  = Body(new Vector3(0f, 0f, 5f));
            ExplosionRequest blast = Request(20f);
            blast.EdgeFalloff = 1f;
            Explosion.Detonate(blast);

            Assert.That(near.Taken[0], Is.GreaterThan(far.Taken[0]));
            Assert.That(far.Taken[0],  Is.GreaterThan(0f).And.LessThan(20f));
        }

        [Test]
        public void OutsideTheRadius_IsNotHit()
        {
            Target outside = Body(new Vector3(0f, 0f, Radius + 2f));
            Explosion.Detonate(Request(20f));
            Assert.That(outside.Taken, Is.Empty);
        }

        [Test]
        public void TheSparedTargetAndTheIgnoredBody_AreLeftAlone()
        {
            Target spared  = Body(new Vector3(0f, 0f, 2f));
            Target ignored = Body(new Vector3(0f, 0f, -2f));
            Target other   = Body(new Vector3(2f, 0f, 0f));
            ExplosionRequest blast = Request(20f);
            blast.Spared = spared;
            blast.Ignore = ignored.transform;
            Explosion.Detonate(blast);

            Assert.That(spared.Taken,  Is.Empty);
            Assert.That(ignored.Taken, Is.Empty);
            Assert.That(other.Taken,   Has.Count.EqualTo(1));
        }

        [Test]
        public void AHarmlessHit_IsSkippedOnlyWhenAsked()
        {
            Target target = Body(new Vector3(0f, 0f, 2f));
            Explosion.Detonate(Request(0f));
            Assert.That(target.Taken, Has.Count.EqualTo(1));

            ExplosionRequest skipping = Request(0f);
            skipping.SkipHarmless = true;
            Explosion.Detonate(skipping);
            Assert.That(target.Taken, Has.Count.EqualTo(1));
        }

        private static ExplosionRequest Request(float damage) => new()
        {
            Centre  = Origin,
            Radius  = Radius,
            Damage  = new DamageInfo(damage),
            HitMask = ~0,
        };

        private Target Body(Vector3 offset)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            go.transform.position = Origin + offset;
            _made.Add(go);
            Physics.SyncTransforms();
            return go.AddComponent<Target>();
        }

        // Records every hit it takes.
        private class Target : MonoBehaviour, IDamageable
        {
            public readonly List<float> Taken = new();

            public float Armor => 0f;
            public float ArmorReductionPercent => 0f;
            public void SetArmorReduction(object source, float fraction) { }
            public float MaxHealth => 100f;
            public void TakeDamage(DamageInfo info) => Taken.Add(info.RawDamage);
        }
    }
}
