using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using CGD.Core;
using CGD.Level;

namespace CGD.Tests
{
    // What hangs in a faction's air (AmbientEffectsProfile, AmbientEmitterMesh): as many particles
    // as the floor, the layer's share and the room's strength give, capped per layer, emitted only
    // over the room's own floor, inside the layer's band of height and under the ceiling.
    public class AmbientEffectsTests
    {
        private const float TileSize = 3f;

        private static List<Vector3> Floor(int width, int depth, float height = 0f)
        {
            var floors = new List<Vector3>();
            for (int z = 0; z < depth; z++)
                for (int x = 0; x < width; x++) floors.Add(new Vector3(x * TileSize, height, z * TileSize));
            return floors;
        }

        private static Mesh Build(List<Vector3> floors, float lowest, float highest, float? ceiling) =>
            AmbientEmitterMesh.Build(floors, TileSize, lowest, highest, ceiling, new RandomStream(new Seed(1)));

        [Test]
        public void TheEmitterCoversEachTileInSlicesThroughTheBand()
        {
            Mesh mesh = Build(Floor(4, 3), 0.5f, 3.5f, null);
            // 3 m of band at 1.5 m between slices: two squares over each of 12 tiles.
            Assert.AreEqual(12 * 2 * 4, mesh.vertexCount);
            Assert.That(mesh.bounds.min.y, Is.EqualTo(1.25f).Within(0.001f));
            Assert.That(mesh.bounds.max.y, Is.EqualTo(2.75f).Within(0.001f));
            Object.DestroyImmediate(mesh);
        }

        [Test]
        public void TheSpreadKeepsParticlesInTheirBand()
        {
            // One thin slice of mist 0.2 to 0.6 m up: its middle at 0.4, spread 0.2 either way.
            Assert.That(AmbientEmitterMesh.Spread(0.2f, 0.6f), Is.EqualTo(0.2f).Within(0.001f));
            // Two slices through 3 m: each 1.5 m, spread 0.75 either way.
            Assert.That(AmbientEmitterMesh.Spread(0.5f, 3.5f), Is.EqualTo(0.75f).Within(0.001f));
        }

        [Test]
        public void NothingStartsAboveTheCeilingOrWhereTheBandDoesNotFit()
        {
            Mesh mesh = Build(Floor(2, 2), 0.5f, 6f, 4f);
            Assert.LessOrEqual(mesh.bounds.max.y, 4f);
            Object.DestroyImmediate(mesh);

            // Leaves start 3 m up: a 2.5 m room has no room for them.
            Assert.IsNull(Build(Floor(2, 2), 3f, 6f, 2.5f));
        }

        [Test]
        public void EachTileEmitsFromItsOwnFloor()
        {
            var floors = Floor(1, 1, 0f);
            floors.AddRange(Floor(1, 1, 2f));
            Mesh mesh = Build(floors, 0.5f, 1f, null);
            Assert.That(mesh.bounds.min.y, Is.EqualTo(0.75f).Within(0.001f));
            Assert.That(mesh.bounds.max.y, Is.EqualTo(2.75f).Within(0.001f));
            Object.DestroyImmediate(mesh);
        }

        [Test]
        public void TheCountFollowsTheShareStrengthAndCap()
        {
            var profile = ScriptableObject.CreateInstance<AmbientEffectsProfile>();
            var layer = new AmbientEffectLayer();
            // Default density 40 per 100 m², layer share 0.6, cap 1500.
            Assert.AreEqual(240, profile.CountFor(layer, 1000f, 1f));
            Assert.AreEqual(120, profile.CountFor(layer, 1000f, 0.5f));
            Assert.AreEqual(1500, profile.CountFor(layer, 100000f, 1f));
            Assert.AreEqual(0, profile.CountFor(null, 1000f, 1f));
            Object.DestroyImmediate(profile);
        }
    }
}
