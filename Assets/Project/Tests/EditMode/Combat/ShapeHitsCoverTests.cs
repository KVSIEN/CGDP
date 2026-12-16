using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using CGD.Combat;

namespace CGD.Tests
{
    // A timeline's hit shapes with a cover mask never strike a body wholly behind scenery — the same
    // rule blasts use — and without one reach through walls as they always did.
    public class ShapeHitsCoverTests
    {
        // Far from anything a scene might hold, so only these objects are queried.
        private static readonly Vector3 Origin = new(0f, 1000f, 0f);
        private static readonly LayerMask Cover = 1;

        private readonly List<GameObject> _made = new();
        private readonly ShapeHits _shapes = new();

        [TearDown]
        public void TearDown()
        {
            foreach (GameObject go in _made) Object.DestroyImmediate(go);
            _made.Clear();
        }

        [Test]
        public void CastInTheOpen_Hits()
        {
            Destructible target = Body(new Vector3(0f, 0f, 3f));
            Assert.That(Cast(Cover), Does.Contain(target));
        }

        [Test]
        public void CastBehindAWall_IsSpared()
        {
            Wall(new Vector3(0f, 0f, 1.5f), new Vector3(6f, 4f, 0.3f));
            Body(new Vector3(0f, 0f, 3f));
            Assert.That(Cast(Cover), Is.Empty);
        }

        [Test]
        public void CastWithoutCover_ReachesThroughWalls()
        {
            Wall(new Vector3(0f, 0f, 1.5f), new Vector3(6f, 4f, 0.3f));
            Destructible target = Body(new Vector3(0f, 0f, 3f));
            Assert.That(Cast(default), Does.Contain(target));
        }

        [Test]
        public void SphereBehindAWall_IsSpared()
        {
            Wall(new Vector3(0f, 0f, 1.5f), new Vector3(6f, 4f, 0.3f));
            Body(new Vector3(0f, 0f, 3f));
            Physics.SyncTransforms();

            _shapes.Clear();
            _shapes.Cover = Cover;
            _shapes.Sphere(Origin + new Vector3(0f, 0f, 3f), 1.5f, Origin, ~0, null);
            Assert.That(_shapes.Hits, Is.Empty);
        }

        [Test]
        public void AnotherBody_IsNoCover()
        {
            Destructible front = Body(new Vector3(0f, 0f, 1.5f));
            Destructible back  = Body(new Vector3(0f, 0f, 3f));
            Assert.That(Cast(Cover), Is.EquivalentTo(new IDamageable[] { front, back }));
        }

        [Test]
        public void ARunOfBodies_IsNotCutOff()
        {
            // More colliders in one sweep than the old default capacity of 16.
            var bodies = new List<IDamageable>();
            for (int i = 0; i < 24; i++) bodies.Add(Body(new Vector3(0f, 0f, 1f + i * 0.9f)));
            Physics.SyncTransforms();

            _shapes.Clear();
            _shapes.Cast(Origin, Vector3.forward, 0.1f, 30f, ~0, null);
            Assert.That(_shapes.Hits.Count, Is.EqualTo(bodies.Count));
        }

        private List<IDamageable> Cast(LayerMask cover)
        {
            Physics.SyncTransforms();
            _shapes.Clear();
            _shapes.Cover = cover;
            _shapes.Cast(Origin, Vector3.forward, 0.1f, 8f, ~0, null);

            var targets = new List<IDamageable>();
            foreach (ShapeHit hit in _shapes.Hits) targets.Add(hit.Target);
            return targets;
        }

        private Destructible Body(Vector3 offset) =>
            Make(PrimitiveType.Capsule, offset, Vector3.one).AddComponent<Destructible>();

        private void Wall(Vector3 offset, Vector3 size) => Make(PrimitiveType.Cube, offset, size);

        private GameObject Make(PrimitiveType type, Vector3 offset, Vector3 scale)
        {
            GameObject go = GameObject.CreatePrimitive(type);
            go.transform.position   = Origin + offset;
            go.transform.localScale = scale;
            _made.Add(go);
            return go;
        }
    }
}
