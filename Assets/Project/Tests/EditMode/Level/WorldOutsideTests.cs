using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using CGD.Core;
using CGD.Level;
using static CGD.Tests.RoomTestKit;

namespace CGD.Tests
{
    // A world's outside composed of layers (LayeredStructureRule) and shopfronts that host the
    // room's place (PavilionStructureRule as an IPlaceHost): TECH's city plaza.
    public class WorldOutsideTests
    {
        private readonly List<Object> _made = new();

        [TearDown]
        public void DestroyMade()
        {
            foreach (Object made in _made) Object.DestroyImmediate(made);
            _made.Clear();
        }

        private static void Set(object target, string name, object value)
        {
            FieldInfo field = null;
            for (System.Type type = target.GetType(); field == null && type != null; type = type.BaseType)
                field = type.GetField(name, BindingFlags.NonPublic | BindingFlags.Instance);
            field.SetValue(target, value);
        }

        private static RandomStream Stream(int seed) => new(new Seed((ulong)seed));

        private T Make<T>() where T : ScriptableObject
        {
            var made = ScriptableObject.CreateInstance<T>();
            _made.Add(made);
            return made;
        }

        // Shopfronts of `shop` along the walls.
        private PavilionStructureRule Shopfronts(RoomFunction shop)
        {
            var rule = Make<PavilionStructureRule>();
            Set(rule, "_kinds", new[] { new PavilionKind { Function = shop, Name = "Shop", MinSize = new Vector2Int(2, 2), MaxSize = new Vector2Int(3, 3) } });
            Set(rule, "_count", new IntRange(2, 2));
            Set(rule, "_tilesEach", 40);
            Set(rule, "_againstWall", true);
            return rule;
        }

        private static int SpacesOf(RoomStructure structure, RoomFunction function)
        {
            int count = 0;
            foreach (StructureSpace space in structure.Spaces)
                if (space.Function == function) count++;
            return count;
        }

        [Test]
        public void TheRoomsPlaceIsTheFirstShopfront()
        {
            var shop = Make<RoomFunction>();
            var bar = Make<RoomFunction>();
            PavilionStructureRule shopfronts = Shopfronts(shop);
            for (int seed = 1; seed <= 10; seed++)
            {
                RoomStructure plaza = Room(24, 24, new Vector2Int(0, 12));
                shopfronts.Apply(plaza, Stream(seed), new HostedPlace(bar, null));
                Assert.AreEqual(1, SpacesOf(plaza, bar), $"seed {seed}: the room's place has a shopfront of its own");
                Assert.Greater(SpacesOf(plaza, shop), 0, $"seed {seed}: the other shopfronts are the rule's own");
                foreach (StructureSpace space in plaza.Spaces) Assert.IsTrue(space.Annex, "a shopfront is an annex of the plaza");
            }
        }

        [Test]
        public void WithoutAPlacePavilionsAreTheirOwn()
        {
            var shop = Make<RoomFunction>();
            RoomStructure plaza = Room(24, 24, new Vector2Int(0, 12));
            Shopfronts(shop).Apply(plaza, Stream(3));
            Assert.AreEqual(plaza.Spaces.Count, SpacesOf(plaza, shop));
        }

        [Test]
        public void LayersApplyInOrderAndOnlyTheFirstHostGetsThePlace()
        {
            var shop = Make<RoomFunction>();
            var other = Make<RoomFunction>();
            var bar = Make<RoomFunction>();
            var layered = Make<LayeredStructureRule>();
            Set(layered, "_layers", new RoomStructureRule[] { Shopfronts(shop), Shopfronts(other) });
            for (int seed = 1; seed <= 10; seed++)
            {
                RoomStructure plaza = Room(30, 30, new Vector2Int(0, 15));
                layered.Apply(plaza, Stream(seed), new HostedPlace(bar, null));
                Assert.AreEqual(1, SpacesOf(plaza, bar), $"seed {seed}: one site for the place");
                Assert.Greater(SpacesOf(plaza, other), 0, $"seed {seed}: the second layer still builds its own");
            }
        }

        [Test]
        public void TechsCityHasAPlazaThatHostsItsPlace()
        {
            var form = AssetDatabase.LoadAssetAtPath<WorldForm>("Assets/Project/Data/Level/Worlds/TechCityWorldForm.asset");
            Assert.IsNotNull(form);
            Assert.IsTrue(form.HasOutdoors);
            Assert.IsInstanceOf<IPlaceHost>(form.Outside, "the plaza gives the room's place a site");
        }

        [Test]
        public void EveryWorldsOutsideCanHostItsPlace()
        {
            foreach (string guid in AssetDatabase.FindAssets("t:WorldForm", new[] { "Assets/Project/Data/Level/Worlds" }))
            {
                var form = AssetDatabase.LoadAssetAtPath<WorldForm>(AssetDatabase.GUIDToAssetPath(guid));
                if (form.Outside != null) Assert.IsInstanceOf<IPlaceHost>(form.Outside, form.name);
            }
        }
    }
}
