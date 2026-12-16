using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using CGD.Combat;

namespace CGD.Tests
{
    // A shot's line walks what it meets nearest first, however crowded the line is, and
    // measures every distance from where the shot began.
    public class ShotTraceTests
    {
        private readonly List<GameObject> _made = new();

        [TearDown]
        public void TearDown()
        {
            foreach (GameObject go in _made) Object.DestroyImmediate(go);
            _made.Clear();
        }

        private GameObject Wall(float z)
        {
            GameObject wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            wall.transform.position   = new Vector3(0f, 0f, z);
            wall.transform.localScale = new Vector3(2f, 2f, 0.1f);
            _made.Add(wall);
            return wall;
        }

        [Test]
        public void TheNearestHitWinsOnALineCrowdedPastAnyHitBuffer()
        {
            var walls = new List<GameObject>();
            for (int i = 0; i < 60; i++) walls.Add(Wall(10f + i * 2f));
            Physics.SyncTransforms();

            Assert.IsTrue(ShotRay.Cast(Vector3.zero, Vector3.forward, out RaycastHit hit, 500f, ~0));
            Assert.AreEqual(walls[0], hit.collider.gameObject);
            Assert.AreEqual(9.95f, hit.distance, 0.01f);
        }

        [Test]
        public void ATraceVisitsEveryHitInOrderWithDistancesFromTheOrigin()
        {
            var walls = new List<GameObject> { Wall(5f), Wall(9f), Wall(14f) };
            Physics.SyncTransforms();

            var trace = new ShotTrace(Vector3.zero, Vector3.forward, 50f, ~0);
            float[] expected = { 4.95f, 8.95f, 13.95f };
            for (int i = 0; i < walls.Count; i++)
            {
                Assert.IsTrue(trace.Next(out RaycastHit hit), $"hit {i}");
                Assert.AreEqual(walls[i], hit.collider.gameObject);
                Assert.AreEqual(expected[i], hit.distance, 0.01f);
            }
            Assert.IsFalse(trace.Next(out _));
        }

        [Test]
        public void NothingBeyondTheRangeIsHit()
        {
            Wall(30f);
            Physics.SyncTransforms();
            Assert.IsFalse(ShotRay.Cast(Vector3.zero, Vector3.forward, out _, 20f, ~0));
        }

        [Test]
        public void AHitPastABarrierKeepsItsDistanceFromTheOrigin()
        {
            GameObject barrier = Wall(3f);
            barrier.AddComponent<ShieldBarrier>();
            GameObject target = Wall(8f);
            Physics.SyncTransforms();

            Assert.IsTrue(ShotRay.Cast(Vector3.zero, Vector3.forward, out RaycastHit hit, 50f, ~0));
            Assert.AreEqual(target, hit.collider.gameObject);
            Assert.AreEqual(7.95f, hit.distance, 0.01f);
        }
    }
}
