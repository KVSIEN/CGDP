using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using CGD.Combat;

namespace CGD.Tests
{
    // How gameplay tags change the way a kind of status lands: only the kinds they name, immune if
    // any tag says so, multipliers multiplied, and a source's dose scaled to match.
    public class GameplayTagTests
    {
        private readonly List<Object> _made = new();

        [TearDown]
        public void TearDown()
        {
            foreach (Object made in _made) Object.DestroyImmediate(made);
            _made.Clear();
        }

        [Test]
        public void ATag_OnlyChangesTheKindsItNames()
        {
            GameplayTag flammable = Tag(new StatusAffinity { Element = StatusElement.Fire, Chance = 1.5f, Potency = 1.25f, Duration = 2f });

            StatusResponse fire  = flammable.Shape(StatusResponse.Neutral, StatusElement.Fire);
            StatusResponse frost = flammable.Shape(StatusResponse.Neutral, StatusElement.Frost);

            Assert.That(fire.Chance,   Is.EqualTo(1.5f));
            Assert.That(fire.Potency,  Is.EqualTo(1.25f));
            Assert.That(fire.Duration, Is.EqualTo(2f));
            Assert.That(frost.IsNeutral, Is.True);
        }

        [Test]
        public void SeveralTags_MultiplyAndAnyImmunityWins()
        {
            GameplayTag hardy   = Tag(new StatusAffinity { Element = StatusElement.Control, Chance = 0.5f, Duration = 0.5f });
            GameplayTag sluggish = Tag(new StatusAffinity { Element = StatusElement.Control, Duration = 3f });
            GameplayTag anchored = Tag(new StatusAffinity { Element = StatusElement.Control, Immune = true });

            StatusResponse both = sluggish.Shape(hardy.Shape(StatusResponse.Neutral, StatusElement.Control), StatusElement.Control);
            Assert.That(both.Chance,   Is.EqualTo(0.5f));
            Assert.That(both.Duration, Is.EqualTo(1.5f));
            Assert.That(both.Immune,   Is.False);

            Assert.That(anchored.Shape(both, StatusElement.Control).Immune, Is.True);
        }

        [Test]
        public void AResponse_ScalesTheSourcesDose_FromTheAssetsOwnDurationWhenTheSourceSetsNone()
        {
            var fire = ScriptableObject.CreateInstance<FireEffect>();
            fire.Duration = 4f;
            _made.Add(fire);

            var response = new StatusResponse(false, 1f, 1.5f, 2f);
            StatusDose dose = response.Scale(new StatusDose(0.8f), fire);

            Assert.That(dose.Potency, Is.EqualTo(1.2f).Within(1e-5f));
            Assert.That(dose.DurationOf(fire), Is.EqualTo(8f).Within(1e-5f));
        }

        [Test]
        public void ANeutralResponse_LeavesTheDoseAsItWas()
        {
            var fire = ScriptableObject.CreateInstance<FireEffect>();
            _made.Add(fire);

            StatusDose dose = StatusResponse.Neutral.Scale(new StatusDose(0.7f), fire);
            Assert.That(dose.Potency,  Is.EqualTo(0.7f));
            Assert.That(dose.Duration, Is.EqualTo(0f));
        }

        [Test]
        public void TheTagsComponent_CombinesItsOwnTagsWithThoseFromData()
        {
            var go = new GameObject("Tagged");
            _made.Add(go);
            GameplayTags tags = go.AddComponent<GameplayTags>();

            GameplayTag machine = Tag(new StatusAffinity { Element = StatusElement.Bleed, Immune = true });
            Assert.That(tags.ResponseTo(StatusElement.Bleed).Immune, Is.False);

            tags.SetFromData(new[] { machine });
            Assert.That(tags.Has(machine), Is.True);
            Assert.That(tags.ResponseTo(StatusElement.Bleed).Immune, Is.True);
            Assert.That(tags.ResponseTo(StatusElement.None).IsNeutral, Is.True);
        }

        // A status asset left at None is one no tag can ever respond to.
        [Test]
        public void EveryStatusEffectAsset_NamesItsKind()
        {
            var unnamed = new List<string>();
            foreach (string guid in AssetDatabase.FindAssets("t:StatusEffect", new[] { "Assets/Project" }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var effect = AssetDatabase.LoadAssetAtPath<StatusEffect>(path);
                if (effect != null && effect.Element == StatusElement.None) unnamed.Add(path);
            }
            Assert.That(unnamed, Is.Empty, "Set Element on these status effects");
        }

        private GameplayTag Tag(params StatusAffinity[] affinities)
        {
            var tag = ScriptableObject.CreateInstance<GameplayTag>();
            tag.Affinities = affinities;
            _made.Add(tag);
            return tag;
        }
    }
}
