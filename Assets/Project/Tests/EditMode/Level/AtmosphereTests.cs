using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using CGD.Level;

namespace CGD.Tests
{
    // How a world's atmosphere (AtmosphereProfile) lays over the scene's and is blended into, and
    // that the shipped forms carry the atmosphere the GDD gives them.
    public class AtmosphereTests
    {
        private const string WorldsFolder = "Assets/Project/Data/Level/Worlds";

        private readonly List<Object> _made = new();

        [TearDown]
        public void DestroyMade()
        {
            foreach (Object made in _made) Object.DestroyImmediate(made);
            _made.Clear();
        }

        private static void SetField(object target, string name, object value) =>
            target.GetType().GetField(name, BindingFlags.NonPublic | BindingFlags.Instance).SetValue(target, value);

        private AtmosphereProfile Profile(bool fog, float start, float end, float ambient, float sun)
        {
            var profile = ScriptableObject.CreateInstance<AtmosphereProfile>();
            _made.Add(profile);
            SetField(profile, "_fog", fog);
            SetField(profile, "_fogColor", Color.blue);
            SetField(profile, "_fogStart", start);
            SetField(profile, "_fogEnd", end);
            SetField(profile, "_ambient", ambient);
            SetField(profile, "_sun", sun);
            return profile;
        }

        private static readonly AtmosphereState ClearScene = new(Color.grey, AtmosphereState.NoFogDistance, AtmosphereState.NoFogDistance, 1f, 2f, Color.white);

        [Test]
        public void AProfilesStrengthsAreSharesOfTheScenes()
        {
            AtmosphereState state = AtmosphereState.Of(Profile(true, 3f, 35f, 0.25f, 0.5f), ClearScene);
            Assert.AreEqual(0.25f, state.Ambient, 1e-5f);
            Assert.AreEqual(1f, state.Sun, 1e-5f);
            Assert.IsTrue(state.HasFog);
            Assert.AreEqual(3f, state.FogStart);
            Assert.AreEqual(35f, state.FogEnd);
            Assert.AreEqual(Color.blue, state.FogColor);
        }

        [Test]
        public void AProfileWithoutFogKeepsTheScenesFog()
        {
            var foggyScene = new AtmosphereState(Color.red, 10f, 80f, 1f, 1f, Color.white);
            AtmosphereState state = AtmosphereState.Of(Profile(false, 3f, 35f, 1f, 1f), foggyScene);
            Assert.AreEqual(10f, state.FogStart);
            Assert.AreEqual(80f, state.FogEnd);
            Assert.AreEqual(Color.red, state.FogColor);
        }

        [Test]
        public void NoProfileIsTheSceneItself()
        {
            Assert.IsTrue(AtmosphereState.Of(null, ClearScene).Approximately(ClearScene));
        }

        [Test]
        public void FogDrawsInFromAfarInItsOwnColour()
        {
            AtmosphereState foggy = AtmosphereState.Of(Profile(true, 3f, 35f, 1f, 1f), ClearScene);
            AtmosphereState halfway = AtmosphereState.Lerp(ClearScene, foggy, 0.5f);
            Assert.IsTrue(halfway.HasFog);
            Assert.Greater(halfway.FogEnd, foggy.FogEnd, "still further off than the world's own fog");
            Assert.AreEqual(Color.blue, halfway.FogColor, "the incoming fog's colour, not a blend with no fog's");
            Assert.IsTrue(AtmosphereState.Lerp(ClearScene, foggy, 1f).Approximately(foggy));
            Assert.IsTrue(AtmosphereState.Lerp(ClearScene, foggy, 0f).Approximately(ClearScene));
        }

        // --- The shipped forms ---------------------------------------------------------------

        private static List<WorldForm> Forms()
        {
            var forms = new List<WorldForm>();
            foreach (string guid in AssetDatabase.FindAssets("t:WorldForm", new[] { WorldsFolder }))
                forms.Add(AssetDatabase.LoadAssetAtPath<WorldForm>(AssetDatabase.GUIDToAssetPath(guid)));
            Assert.AreEqual(6, forms.Count, "two forms for each of the three realities");
            return forms;
        }

        [Test]
        public void EveryFormHasAnAtmosphere()
        {
            foreach (WorldForm form in Forms()) Assert.IsNotNull(form.Atmosphere, form.name);
        }

        [Test]
        public void VoidsWorldsAreRoofedFoggyAndLitByTheirProps()
        {
            foreach (WorldForm form in Forms())
            {
                if (!form.name.StartsWith("Void")) continue;
                Assert.IsTrue(form.Roofed, $"{form.name}: no sun reaches in");
                Assert.IsTrue(form.Atmosphere.Fog, $"{form.name}: icy mist");
                Assert.IsTrue(form.Atmosphere.LitByProps, $"{form.name}: lamps, candles and fires are the light");
                Assert.IsNotNull(form.Dressing, $"{form.name}: places its light sources");
            }
        }
    }
}
