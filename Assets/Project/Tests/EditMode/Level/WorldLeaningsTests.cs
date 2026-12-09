using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using CGD.Core;
using CGD.Level;

namespace CGD.Tests
{
    // Rework step 11: each world leans as itself (WorldForm › Leanings), by the 60-30-10 rule
    // among the realities' worlds of its rank, and a room built as one leans its way.
    public class WorldLeaningsTests
    {
        private const string SettingsPath = "Assets/Project/Data/Level/DefaultLevelBuildSettings.asset";

        private static List<FactionDesign> Designs()
        {
            var settings = AssetDatabase.LoadAssetAtPath<LevelBuildSettings>(SettingsPath);
            Assert.IsNotNull(settings, $"Missing {SettingsPath}");
            var designs = new List<FactionDesign>(settings.FactionDesigns);
            Assert.AreEqual(3, designs.Count);
            return designs;
        }

        private static readonly (string name, System.Func<FactionLeanings, TraitPriority> read)[] Concepts =
        {
            ("high ground", l => l.HighGround), ("fortification", l => l.Fortification), ("loops", l => l.Loops),
            ("dead ends", l => l.DeadEnds), ("light", l => l.Light), ("ground cover", l => l.GroundCover),
        };

        // Among the first forms, and among the second, each concept is High in one, Medium in one, Low in one.
        [TestCase(0)]
        [TestCase(1)]
        public void EachRankOfWorldsSharesEveryConceptSixtyThirtyTen(int rank)
        {
            var worlds = new List<WorldForm>();
            foreach (FactionDesign design in Designs()) worlds.Add(design.Forms[rank].Form);
            foreach (WorldForm world in worlds) Assert.IsNotNull(world.Leanings, $"{world.name} leans as itself");

            foreach ((string name, var read) in Concepts)
            {
                var levels = new HashSet<TraitPriority>();
                foreach (WorldForm world in worlds) levels.Add(read(world.Leanings));
                Assert.AreEqual(3, levels.Count, $"rank {rank}: {name} is High, Medium and Low once each");
            }
        }

        [Test]
        public void EachWorldsApproachIsOneHighOneMediumOneLow()
        {
            foreach (FactionDesign design in Designs())
                foreach (FormPreference preference in design.Forms)
                {
                    FactionLeanings leanings = preference.Form.Leanings;
                    var levels = new HashSet<TraitPriority> { leanings.Fortification, leanings.Loops, leanings.DeadEnds };
                    Assert.AreEqual(3, levels.Count, $"{preference.Form.name}: fortification, loops and dead ends");
                }
        }

        // TECH is the most vertical; BIO's height comes from its land and its depths, not raised floor.
        [Test]
        public void EachWorldKeepsItsRealitysHighGround()
        {
            foreach (FactionDesign design in Designs())
            {
                TraitPriority expected = design.Leanings.HighGround;
                foreach (FormPreference preference in design.Forms)
                    Assert.AreEqual(expected, preference.Form.Leanings.HighGround, $"{preference.Form.name} keeps its reality's high ground");
            }
        }

        [Test]
        public void ARoomBuiltAsAWorldLeansAsTheWorld()
        {
            FactionDesign design = Designs()[0];
            WorldForm world = design.Forms[1].Form;
            var plain = new FactionStyle(design);
            var built = new FactionStyle(design, 1f, world);
            Assert.AreSame(design.Leanings, plain.Leanings);
            Assert.AreSame(world.Leanings, built.Leanings);
            Assert.AreEqual(ConceptShare.Of(world.Leanings.DeadEnds), built.DeadEndShare, 1e-5f);

            var own = ScriptableObject.CreateInstance<WorldForm>();
            try
            {
                Assert.IsNull(own.Leanings, "a world without leanings of its own leans as its faction");
                Assert.AreSame(design.Leanings, new FactionStyle(design, 1f, own).Leanings);
                Assert.IsNull(new FactionStyle(null, 1f, world).Leanings, "no design, no leanings");
            }
            finally
            {
                Object.DestroyImmediate(own);
            }
        }
    }
}
