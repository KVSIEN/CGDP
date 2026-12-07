using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using CGD.Player;

namespace CGD.Tests
{
    // Which shapes count as a corner to peek: a wall edge does; a flat wall ahead, a wall run
    // alongside and a loose body in front don't; a body standing just round the corner doesn't
    // hide the open side; and the room beside the eye counts loose bodies as well.
    // The eye looks along +z (yaw 0), so +x is its right.
    public class CornerProbeTests
    {
        // Far from anything a scene might hold, so only these objects are queried.
        private static readonly Vector3 Eye = new(0f, 3000f, 0f);

        private readonly List<GameObject> _made = new();
        private CornerProbe _probe;

        [SetUp]
        public void SetUp()
        {
            Transform self = Make(PrimitiveType.Capsule, Eye + Vector3.down * 0.6f, new Vector3(1f, 1f, 1f)).transform;
            _probe = new CornerProbe(new CornerPeekTuning(), new SelfIgnoringRaycast(self, ~0));
        }

        [TearDown]
        public void TearDown()
        {
            foreach (GameObject go in _made) Object.DestroyImmediate(go);
            _made.Clear();
        }

        [Test]
        public void AWallEdgeAheadWithOpenSpaceToTheRight_IsACornerOnTheRight()
        {
            WallEndingAt(edgeX: 0.2f);

            CornerSample sample = Sample();

            Assert.That(sample.IsCorner(1), Is.True);
            Assert.That(sample.IsCorner(-1), Is.False);
        }

        [Test]
        public void AWallEdgeJustLeftOfTheCrosshair_StillCounts()
        {
            // The crosshair already clears the edge; the wall is a few degrees to its left.
            WallEndingAt(edgeX: -0.08f);

            Assert.That(Sample().IsCorner(1), Is.True);
        }

        [Test]
        public void AFlatWallAhead_IsNoCorner()
        {
            Box(new Vector3(0f, 0f, 1.75f), new Vector3(8f, 3f, 0.5f));

            CornerSample sample = Sample();

            Assert.That(sample.IsCorner(1), Is.False);
            Assert.That(sample.IsCorner(-1), Is.False);
        }

        [Test]
        public void AWallRunAlongsideWhileAimingIntoIt_IsNoCorner()
        {
            Box(new Vector3(-0.7f, 0f, 9f), new Vector3(0.2f, 3f, 22f));

            CornerSample sample = Sample(yaw: -20f);

            Assert.That(sample.IsCorner(1), Is.False);
            Assert.That(sample.IsCorner(-1), Is.False);
        }

        [Test]
        public void OpenSpace_IsNoCorner()
        {
            CornerSample sample = Sample();

            Assert.That(sample.IsCorner(1), Is.False);
            Assert.That(sample.IsCorner(-1), Is.False);
        }

        [Test]
        public void ALooseBodyInFront_IsNoCorner()
        {
            GameObject body = Box(new Vector3(-1.4f, 0f, 1.75f), new Vector3(3.2f, 3f, 0.5f));
            Loose(body);

            Assert.That(Sample().IsCorner(1), Is.False);
        }

        [Test]
        public void ALooseBodyStandingInFrontOfAWallEdge_DoesNotHideTheCorner()
        {
            WallEndingAt(edgeX: 0.2f);
            Loose(Box(new Vector3(0f, 0f, 0.9f), new Vector3(0.6f, 1.8f, 0.6f)));

            Assert.That(Sample().IsCorner(1), Is.True);
        }

        [Test]
        public void ALooseBodyJustRoundTheCorner_DoesNotHideTheOpenSide()
        {
            WallEndingAt(edgeX: 0.2f);
            Loose(Box(new Vector3(0.45f, 0f, 2.6f), new Vector3(0.6f, 1.8f, 0.6f)));

            Assert.That(Sample().IsCorner(1), Is.True);
        }

        [Test]
        public void ALooseBodyRightBesideTheEye_CountsAgainstTheRoom()
        {
            WallEndingAt(edgeX: 0.2f);
            Loose(Box(new Vector3(0.6f, 0f, 0f), new Vector3(0.4f, 1.8f, 0.4f)));

            CornerSample sample = Sample();

            Assert.That(sample.Gap(1), Is.EqualTo(0.4f).Within(0.01f));
            Assert.That(sample.IsCorner(1), Is.False, "too little room to lean right");
        }

        [Test]
        public void NotLookingForCorners_StillMeasuresTheRoom()
        {
            WallEndingAt(edgeX: 0.2f);
            Box(new Vector3(0.6f, 0f, 0f), new Vector3(0.4f, 1.8f, 0.4f));

            CornerSample sample = Sample(lookForCorners: false);

            Assert.That(sample.IsCorner(1), Is.False);
            Assert.That(sample.Gap(1), Is.EqualTo(0.4f).Within(0.01f));
            Assert.That(sample.Gap(-1), Is.EqualTo(Mathf.Infinity));
        }

        private CornerSample Sample(float yaw = 0f, bool lookForCorners = true)
        {
            Physics.SyncTransforms();
            return _probe.Sample(Eye, yaw, lookForCorners);
        }

        // A wall 1.5 m ahead running from far left to edgeX.
        private void WallEndingAt(float edgeX)
        {
            const float leftEnd = -3f;
            float width = edgeX - leftEnd;
            Box(new Vector3(leftEnd + width * 0.5f, 0f, 1.75f), new Vector3(width, 3f, 0.5f));
        }

        private GameObject Box(Vector3 offset, Vector3 size) => Make(PrimitiveType.Cube, Eye + offset, size);

        private static void Loose(GameObject go)
        {
            var body = go.AddComponent<Rigidbody>();
            body.useGravity = false;
        }

        private GameObject Make(PrimitiveType type, Vector3 position, Vector3 scale)
        {
            GameObject go = GameObject.CreatePrimitive(type);
            go.transform.position   = position;
            go.transform.localScale = scale;
            _made.Add(go);
            return go;
        }
    }
}
