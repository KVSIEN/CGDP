using System.Collections.Generic;
using CGD.Core;
using CGD.Level;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace CGD.Tests
{
    // Scattered elements (ScatterElement): a cluster has as many elements as it rolls, each the
    // length it rolls and standing on the cluster's ground, the same every time from the same
    // stream; the width runs as the shape asks; a mix picks by weight; a patch fills its rectangle
    // evenly without leaving it; and the wind turns rather than shrinking as it blends.
    public class ScatterTests
    {
        private const float Slack = 1e-4f;

        private readonly List<Object> _made = new();

        [TearDown]
        public void TearDown()
        {
            foreach (Object made in _made) Object.DestroyImmediate(made);
            _made.Clear();
        }

        // --- One cluster ---------------------------------------------------------------------

        [Test]
        public void AClusterHasItsCountOfStripsEachThreeVerticesARow()
        {
            ScatterElement element = Element(count: 5, segments: 4);
            var data = new ScatterMeshData();
            ScatterClusterBuilder.AddCluster(data, element, Stream(1), Vector3.zero, 0f, 1f);

            Assert.AreEqual(5 * 3 * (4 + 1), data.VertexCount, "three vertices a row, a row a segment and one at the tip");
            Assert.AreEqual(5 * 4 * 4, data.TriangleCount, "four triangles a segment");
        }

        [Test]
        public void StraightElementsStandTheirLengthUpFromTheGround()
        {
            ScatterElement element = Element(count: 1, segments: 3, length: 0.8f, bend: 0f, tilt: 0f, spread: 0f);
            var data = new ScatterMeshData();
            ScatterClusterBuilder.AddCluster(data, element, Stream(2), new Vector3(1f, 2f, 3f), 0f, 1.5f);

            Mesh mesh = Track(data.ToMesh("test"));
            Vector3[] vertices = mesh.vertices;
            float lowest = float.MaxValue, highest = float.MinValue;
            foreach (Vector3 vertex in vertices)
            {
                lowest = Mathf.Min(lowest, vertex.y);
                highest = Mathf.Max(highest, vertex.y);
            }
            Assert.AreEqual(2f, lowest, Slack, "the foot on the cluster's ground");
            Assert.AreEqual(2f + 0.8f * 1.5f, highest, Slack, "its length, times the cluster's scale");
            Assert.AreEqual(1f, vertices[vertices.Length - 2].x, Slack, "the tip straight over the foot");
            Assert.AreEqual(3f, vertices[vertices.Length - 2].z, Slack);
        }

        [Test]
        public void FullClumpBringsTheTipsTogether()
        {
            ScatterElement element = Element(count: 6, segments: 2, tilt: 30f, spread: 0.2f, clump: 1f, tipWidth: 0f);
            var data = new ScatterMeshData();
            ScatterClusterBuilder.AddCluster(data, element, Stream(3), Vector3.zero, 0f, 1f);

            Vector3[] vertices = Track(data.ToMesh("test")).vertices;
            for (int strip = 0; strip < 6; strip++)
            {
                Vector3 tip = vertices[strip * 9 + 7];
                Assert.AreEqual(0f, new Vector2(tip.x, tip.z).magnitude, Slack, $"strip {strip}'s tip over the middle");
            }
        }

        [Test]
        public void TheSameStreamBuildsTheSameCluster()
        {
            ScatterElement element = Element(count: 7, segments: 4);
            Mesh a = Build(element, 9), b = Build(element, 9);
            CollectionAssert.AreEqual(a.vertices, b.vertices);
            CollectionAssert.AreEqual(a.colors, b.colors);
        }

        [Test]
        public void TheWidthRunsFromFootToWidestToTip()
        {
            ScatterElement blade = Element(widest: 0f, footWidth: 1f, tipWidth: 0f);
            Assert.AreEqual(1f, ScatterClusterBuilder.WidthAt(blade, 0f), Slack, "a blade is widest at its foot");
            Assert.AreEqual(0.5f, ScatterClusterBuilder.WidthAt(blade, 0.5f), Slack);
            Assert.AreEqual(0f, ScatterClusterBuilder.WidthAt(blade, 1f), Slack, "and comes to a point");

            ScatterElement leaf = Element(widest: 0.4f, footWidth: 0.2f, tipWidth: 0.1f);
            Assert.AreEqual(0.2f, ScatterClusterBuilder.WidthAt(leaf, 0f), Slack, "a leaf's stalk");
            Assert.AreEqual(1f, ScatterClusterBuilder.WidthAt(leaf, 0.4f), Slack, "its widest point");
            Assert.AreEqual(0.1f, ScatterClusterBuilder.WidthAt(leaf, 1f), Slack, "its tip");
            Assert.Less(ScatterClusterBuilder.WidthAt(leaf, 0.7f), 1f);
        }

        [Test]
        public void TheFootStaysStillInTheWind()
        {
            ScatterElement element = Element(count: 1, segments: 2);
            Mesh mesh = Build(element, 4);
            var colors = mesh.colors;
            Assert.AreEqual(0f, colors[0].a, Slack, "the foot doesn't sway");
            Assert.Greater(colors[colors.Length - 1].a, 0f, "the tip does");
        }

        // --- Mixes and patches ---------------------------------------------------------------

        [Test]
        public void AMixPicksByWeight()
        {
            ScatterElement grass = Element(), clover = Element();
            var mix = new List<ScatterMix> { new(grass, 3f), new(null, 5f), new(clover, 1f) };

            Assert.AreSame(grass, ScatterMix.Pick(mix, 0f));
            Assert.AreSame(grass, ScatterMix.Pick(mix, 0.74f));
            Assert.AreSame(clover, ScatterMix.Pick(mix, 0.76f), "an empty entry weighs nothing");
            Assert.AreSame(clover, ScatterMix.Pick(mix, 1f));
            Assert.IsNull(ScatterMix.Pick(new List<ScatterMix> { new(grass, 0f) }, 0.5f));
        }

        [Test]
        public void APatchIsFilledEvenlyInsideItsEdges()
        {
            var size = new Vector2(4f, 2f);
            List<Vector2> points = ScatterPatchLayout.Points(size, 4f, 0.25f, Stream(5));

            Assert.AreEqual(Mathf.RoundToInt(3.5f * 2f) * Mathf.RoundToInt(1.5f * 2f), points.Count, "a point a cell, cells half a metre");
            foreach (Vector2 point in points)
            {
                Assert.LessOrEqual(Mathf.Abs(point.x), 1.75f + Slack, "kept in from the edges");
                Assert.LessOrEqual(Mathf.Abs(point.y), 0.75f + Slack);
            }
        }

        // --- Wind ----------------------------------------------------------------------------

        [Test]
        public void TheWindTurnsAcrossAsItBlends()
        {
            var still = new WindStrength(0f, 0f, 0f, 0f);
            var east = new WindState(Vector2.right, still, 8f);
            var north = new WindState(Vector2.up, new WindStrength(0.4f, 0.2f, 6f, 1f), 4f);
            WindState half = WindState.Lerp(east, north, 0.5f);

            Assert.AreEqual(1f, half.Direction.magnitude, Slack, "still a direction halfway");
            Assert.AreEqual(Mathf.Sqrt(0.5f), half.Direction.x, 1e-3f);
            Assert.AreEqual(Mathf.Sqrt(0.5f), half.Direction.y, 1e-3f);
            Assert.AreEqual(0.2f, half.Strength.Lean, Slack);
            Assert.AreEqual(6f, half.GustSize, Slack);
        }

        // --- Helpers -------------------------------------------------------------------------

        private static RandomStream Stream(int seed) => new(new Seed((ulong)seed));

        private Mesh Build(ScatterElement element, int seed)
        {
            var data = new ScatterMeshData();
            ScatterClusterBuilder.AddCluster(data, element, Stream(seed), Vector3.zero, 0f, 1f);
            return Track(data.ToMesh("test"));
        }

        private T Track<T>(T made) where T : Object
        {
            _made.Add(made);
            return made;
        }

        // A blade with fixed values (ranges collapsed to one), so tests can say where it goes.
        private ScatterElement Element(int count = 5, int segments = 4, float length = 1f, float bend = 20f, float tilt = 10f,
                                       float spread = 0.1f, float clump = 0f, float widest = 0f, float footWidth = 1f,
                                       float tipWidth = 0f)
        {
            var element = Track(ScriptableObject.CreateInstance<ScatterElement>());
            element.name = "Test";
            var serialized = new SerializedObject(element);
            serialized.FindProperty("_segments").intValue = segments;
            SetRange(serialized, "_length", length);
            SetRange(serialized, "_bend", bend);
            SetRange(serialized, "_tilt", tilt);
            SetRange(serialized, "_curl", 0f);
            serialized.FindProperty("_count").FindPropertyRelative("Min").intValue = count;
            serialized.FindProperty("_count").FindPropertyRelative("Max").intValue = count;
            serialized.FindProperty("_spread").floatValue = spread;
            serialized.FindProperty("_clump").floatValue = clump;
            serialized.FindProperty("_widest").floatValue = widest;
            serialized.FindProperty("_footWidth").floatValue = footWidth;
            serialized.FindProperty("_tipWidth").floatValue = tipWidth;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            return element;
        }

        private static void SetRange(SerializedObject serialized, string field, float value)
        {
            serialized.FindProperty(field).FindPropertyRelative("Min").floatValue = value;
            serialized.FindProperty(field).FindPropertyRelative("Max").floatValue = value;
        }
    }
}
