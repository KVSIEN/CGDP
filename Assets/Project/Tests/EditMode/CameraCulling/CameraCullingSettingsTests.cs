using NUnit.Framework;
using UnityEngine;
using CGD.CameraCulling;

namespace CGD.Tests
{
    // Which layer gets which view distance (CameraCullingSettings.WriteLayerDistances).
    public class CameraCullingSettingsTests
    {
        private CameraCullingSettings _settings;

        [TearDown]
        public void Destroy() => Object.DestroyImmediate(_settings);

        private void Use(string layerDistancesJson)
        {
            _settings = ScriptableObject.CreateInstance<CameraCullingSettings>();
            JsonUtility.FromJsonOverwrite("{\"_layerDistances\":" + layerDistancesJson + "}", _settings);
        }

        [Test]
        public void Unlisted_layers_have_no_limit()
        {
            Use("[{\"Layer\":3,\"Distance\":40}]");
            var distances = new float[CameraCullingSettings.LayerCount];
            distances[5] = 99f;

            _settings.WriteLayerDistances(distances);

            Assert.AreEqual(40f, distances[3]);
            Assert.AreEqual(0f, distances[5]);
        }

        [Test]
        public void Layers_out_of_range_and_negative_distances_are_ignored()
        {
            Use("[{\"Layer\":40,\"Distance\":10},{\"Layer\":2,\"Distance\":-5}]");
            var distances = new float[CameraCullingSettings.LayerCount];

            Assert.DoesNotThrow(() => _settings.WriteLayerDistances(distances));
            Assert.AreEqual(0f, distances[2]);
        }
    }
}
