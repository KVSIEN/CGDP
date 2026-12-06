using NUnit.Framework;
using UnityEditor;
using CGD.Core;
using CGD.Factions;
using CGD.Items;
using CGD.Loot;

namespace CGD.Tests
{
    // The shipped factions follow the 60-30-10 rule for resources: each finds one material often,
    // one now and then and one rarely, and each material is High for exactly one faction.
    public class FactionResourceAssetTests
    {
        private static FactionDefinition Faction(string name)
        {
            string path = $"Assets/Project/Data/Factions/{name}Faction.asset";
            var faction = AssetDatabase.LoadAssetAtPath<FactionDefinition>(path);
            Assert.IsNotNull(faction, $"Missing {path}");
            return faction;
        }

        [TestCase("Tech", Reality.Tech, ConceptShare.High,   ConceptShare.Medium, ConceptShare.Low)]
        [TestCase("Bio",  Reality.Bio,  ConceptShare.Medium, ConceptShare.Low,    ConceptShare.High)]
        [TestCase("Void", Reality.Void, ConceptShare.Low,    ConceptShare.High,   ConceptShare.Medium)]
        public void EachFactionHasItsMaterials(string name, Reality reality, float metal, float chemical, float organic)
        {
            FactionDefinition faction = Faction(name);
            ResourceLean lean = faction.ResourceLean;

            Assert.AreEqual(reality, faction.Reality);
            Assert.AreEqual(metal,    lean.ShareOf(ResourceMaterial.Metal),    1e-4f, $"{name} metal");
            Assert.AreEqual(chemical, lean.ShareOf(ResourceMaterial.Chemical), 1e-4f, $"{name} chemical");
            Assert.AreEqual(organic,  lean.ShareOf(ResourceMaterial.Organic),  1e-4f, $"{name} organic");
        }

        // A crate's resources can only lean toward a material the pool holds.
        [Test]
        public void TheResourcePoolHoldsEveryMaterial()
        {
            const string path = "Assets/Project/Data/Loot/Pools/ResourcesPool.asset";
            var pool = AssetDatabase.LoadAssetAtPath<LootTable>(path);
            Assert.IsNotNull(pool, $"Missing {path}");

            var serialized = new SerializedObject(pool).FindProperty("_pool");
            bool metal = false, chemical = false, organic = false;
            for (int i = 0; i < serialized.arraySize; i++)
            {
                if (serialized.GetArrayElementAtIndex(i).FindPropertyRelative("Item").objectReferenceValue is not ResourceDefinition resource) continue;
                metal    |= resource.Material == ResourceMaterial.Metal;
                chemical |= resource.Material == ResourceMaterial.Chemical;
                organic  |= resource.Material == ResourceMaterial.Organic;
            }
            Assert.IsTrue(metal && chemical && organic, "ResourcesPool needs a metal, a chemical and an organic resource");
        }
    }
}
