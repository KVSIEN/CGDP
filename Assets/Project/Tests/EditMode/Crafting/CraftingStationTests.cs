using NUnit.Framework;
using UnityEngine;
using CGD.Crafting;
using CGD.Items;

namespace CGD.Tests
{
    public class CraftingStationTests
    {
        private GameObject      _bench;
        private CraftingStation _station;

        [SetUp]
        public void CreateBench()
        {
            _bench   = new GameObject("Bench", typeof(BoxCollider));
            _station = _bench.AddComponent<CraftingStation>();
        }

        [TearDown]
        public void Clean() => Object.DestroyImmediate(_bench);

        [TestCase(1, ItemTier.Uncommon,  ItemTier.Rare)]
        [TestCase(2, ItemTier.Epic,      ItemTier.Legendary)]
        public void ABenchWorksUpToItsRoomsTier(int roomTier, ItemTier highest, ItemTier tooHigh)
        {
            _station.SetRoomTier(roomTier);

            Assert.IsTrue(_station.WorksWith(Recipe(ItemTier.Common)));
            Assert.IsTrue(_station.WorksWith(Recipe(highest)));
            Assert.IsFalse(_station.WorksWith(Recipe(tooHigh)));
        }

        [Test]
        public void ATier3BenchWorksWithEveryTier()
        {
            _station.SetRoomTier(3);

            Assert.IsTrue(_station.WorksWith(Recipe(ItemTier.Legendary)));
            Assert.AreEqual("Tier 3 Workbench", _station.Label);
        }

        [Test]
        public void ABenchPlacedByHandIsAHubBench()
        {
            Assert.AreEqual(ItemTier.Uncommon, _station.MaxTier);
            Assert.AreEqual("Hub Workbench", _station.Label);
        }

        private static RecipeDefinition Recipe(ItemTier tier)
        {
            var recipe = ScriptableObject.CreateInstance<RecipeDefinition>();
            typeof(RecipeDefinition).GetField("_tier", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
                                    .SetValue(recipe, tier);
            return recipe;
        }
    }
}
