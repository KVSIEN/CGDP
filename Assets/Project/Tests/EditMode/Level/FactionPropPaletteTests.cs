using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using CGD.Level;

namespace CGD.Tests
{
    // Each faction draws the shared prop swatches in its own colours (FactionPropPalette).
    public class FactionPropPaletteTests
    {
        private static FactionPropPalette PaletteOf(string faction) =>
            AssetDatabase.LoadAssetAtPath<FactionDesign>($"Assets/Project/Data/Level/Designs/{faction}FactionDesign.asset")?.PropPalette;

        [TestCase("Tech")]
        [TestCase("Bio")]
        [TestCase("Void")]
        public void EveryFactionHasAPaletteOfCompleteSwaps(string faction)
        {
            FactionPropPalette palette = PaletteOf(faction);
            Assert.IsNotNull(palette, $"{faction}FactionDesign has no prop palette");
            Assert.IsNotEmpty(palette.Swaps);

            var seen = new HashSet<Material>();
            foreach (FactionPropPalette.Swap swap in palette.Swaps)
            {
                Assert.IsNotNull(swap.From, $"{faction}: a swap has no swatch to replace");
                Assert.IsNotNull(swap.To, $"{faction}: {swap.From.name} has no replacement");
                Assert.AreNotEqual(swap.From, swap.To, $"{faction}: {swap.From.name} is swapped for itself");
                Assert.IsTrue(seen.Add(swap.From), $"{faction}: {swap.From.name} is swapped twice");
            }
        }

        [Test]
        public void ApplySwapsListedSwatchesAndKeepsTheRest()
        {
            var from = new Material(Shader.Find("Hidden/InternalErrorShader"));
            var to = new Material(from);
            var other = new Material(from);
            var palette = ScriptableObject.CreateInstance<FactionPropPalette>();
            var swaps = new SerializedObject(palette).FindProperty("_swaps");
            swaps.arraySize = 1;
            swaps.GetArrayElementAtIndex(0).FindPropertyRelative("From").objectReferenceValue = from;
            swaps.GetArrayElementAtIndex(0).FindPropertyRelative("To").objectReferenceValue = to;
            swaps.serializedObject.ApplyModifiedPropertiesWithoutUndo();

            GameObject prop = GameObject.CreatePrimitive(PrimitiveType.Cube);
            try
            {
                prop.GetComponent<MeshRenderer>().sharedMaterials = new[] { from, other };
                palette.Apply(prop);
                Assert.AreEqual(new[] { to, other }, prop.GetComponent<MeshRenderer>().sharedMaterials);
            }
            finally
            {
                Object.DestroyImmediate(prop);
                Object.DestroyImmediate(palette);
                Object.DestroyImmediate(from);
                Object.DestroyImmediate(to);
                Object.DestroyImmediate(other);
            }
        }
    }
}
