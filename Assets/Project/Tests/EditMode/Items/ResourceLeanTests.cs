using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using CGD.Core;
using CGD.Items;

namespace CGD.Tests
{
    // A faction's ground finds its High material 60% of the time, its Medium 30% and its Low 10%,
    // without changing how often resources turn up at all, and favours its own reality's
    // resources within a material.
    public class ResourceLeanTests
    {
        private readonly List<Object> _created = new();

        private static readonly ResourceLean Tech =
            new(TraitPriority.High, TraitPriority.Medium, TraitPriority.Low, Reality.Tech, 2f);

        [TearDown]
        public void DestroyCreated()
        {
            foreach (Object o in _created) Object.DestroyImmediate(o);
            _created.Clear();
        }

        private ResourceDefinition Resource(ResourceMaterial material, Reality reality = Reality.Neutral)
        {
            var resource = ScriptableObject.CreateInstance<ResourceDefinition>();
            _created.Add(resource);
            var serialized = new SerializedObject(resource);
            serialized.FindProperty("_material").enumValueIndex = (int)material;
            serialized.FindProperty("_reality").enumValueIndex  = (int)reality;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            return resource;
        }

        [Test]
        public void MaterialsSplitSixtyThirtyTen()
        {
            var items   = new ItemDefinition[] { Resource(ResourceMaterial.Metal), Resource(ResourceMaterial.Chemical), Resource(ResourceMaterial.Organic) };
            var weights = new[] { 1f, 1f, 1f };

            Tech.Apply(items, weights);

            Assert.That(weights[0], Is.EqualTo(1.8f).Within(1e-4f));
            Assert.That(weights[1], Is.EqualTo(0.9f).Within(1e-4f));
            Assert.That(weights[2], Is.EqualTo(0.3f).Within(1e-4f));
        }

        [Test]
        public void ResourcesKeepTheirTotalAndEverythingElseItsWeight()
        {
            var items   = new ItemDefinition[] { Resource(ResourceMaterial.Metal), null, Resource(ResourceMaterial.Organic), Resource(ResourceMaterial.Other) };
            var weights = new[] { 1f, 5f, 3f, 2f };

            Tech.Apply(items, weights);

            Assert.That(weights[0] + weights[2], Is.EqualTo(4f).Within(1e-4f));
            Assert.That(weights[1], Is.EqualTo(5f), "a table or prefab entry keeps its weight");
            Assert.That(weights[3], Is.EqualTo(2f), "a resource of no material keeps its weight");
        }

        [Test]
        public void AMissingMaterialsShareGoesToTheOthers()
        {
            var items   = new ItemDefinition[] { Resource(ResourceMaterial.Metal), Resource(ResourceMaterial.Organic) };
            var weights = new[] { 1f, 1f };

            Tech.Apply(items, weights);

            Assert.That(weights[0] / weights[1], Is.EqualTo(6f).Within(1e-3f), "60 against 10");
        }

        [Test]
        public void OwnRealityIsFavouredWithinItsMaterialOnly()
        {
            var items = new ItemDefinition[]
            {
                Resource(ResourceMaterial.Metal, Reality.Tech), Resource(ResourceMaterial.Metal),
                Resource(ResourceMaterial.Organic, Reality.Bio),
            };
            var weights = new[] { 1f, 1f, 1f };

            Tech.Apply(items, weights);

            Assert.That(weights[0] / weights[1], Is.EqualTo(2f).Within(1e-3f), "its own metal twice as likely");
            Assert.That((weights[0] + weights[1]) / weights[2], Is.EqualTo(6f).Within(1e-3f), "the material split holds");
        }

        [Test]
        public void AllMediumChangesNothing()
        {
            var even    = new ResourceLean(TraitPriority.Medium, TraitPriority.Medium, TraitPriority.Medium);
            var items   = new ItemDefinition[] { Resource(ResourceMaterial.Metal), Resource(ResourceMaterial.Chemical), Resource(ResourceMaterial.Organic) };
            var weights = new[] { 3f, 2f, 0.5f };

            even.Apply(items, weights);

            Assert.That(weights, Is.EqualTo(new[] { 3f, 2f, 0.5f }).Within(1e-4f));
        }
    }
}
