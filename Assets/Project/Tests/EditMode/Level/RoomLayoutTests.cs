using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
using CGD.Core;
using CGD.Editor;
using CGD.Factions;
using CGD.Level;
using CGD.Map;

namespace CGD.Tests
{
    // Every generated place has layouts: every layout comes round, a pinned one is built, and
    // whichever is built the place keeps what makes it that place — its Required pieces always
    // go down, its layout's set pieces too, and no floor is cut off.
    public class RoomLayoutTests
    {
        private const string SettingsPath = "Assets/Project/Data/Level/DefaultLevelBuildSettings.asset";
        private const int Seeds = 8;

        private static LevelBuildSettings Settings
        {
            get
            {
                var settings = AssetDatabase.LoadAssetAtPath<LevelBuildSettings>(SettingsPath);
                Assert.IsNotNull(settings, $"Missing {SettingsPath}");
                return settings;
            }
        }

        // TECH, BIO and VOID's designs.
        private static FactionDesign[] Designs()
        {
            var designs = new FactionDesign[3];
            string[] names = { "Tech", "Bio", "Void" };
            for (int i = 0; i < names.Length; i++)
            {
                string path = $"Assets/Project/Data/Level/Designs/{names[i]}FactionDesign.asset";
                designs[i] = AssetDatabase.LoadAssetAtPath<FactionDesign>(path);
                Assert.IsNotNull(designs[i], $"Missing {path}");
            }
            return designs;
        }

        private static IEnumerable<RoomFunction> PlacesWithLayouts()
        {
            foreach (RoomFunction function in Settings.Functions)
                if (function != null && function.Layouts.Count > 0) yield return function;
        }

        [Test]
        public void EveryGeneratedPlaceHasSeveralLayouts()
        {
            foreach (RoomFunction place in Settings.Functions)
            {
                if (place == null || place.Landmark != null || place.IsTown || place.DisplayName == "Junction") continue;
                Assert.GreaterOrEqual(place.Layouts.Count, 2, place.DisplayName);
                var layoutNames = new HashSet<string>();
                foreach (RoomLayout layout in place.Layouts)
                {
                    Assert.IsNotNull(layout, $"{place.DisplayName} lists an empty layout");
                    Assert.IsTrue(layoutNames.Add(layout.DisplayName), $"{place.DisplayName} has two layouts called {layout.DisplayName}");
                    if (!layout.IsBuilding) Assert.Greater(layout.Props.Count, 0, $"{place.DisplayName}: {layout.DisplayName} has no set pieces");
                }
            }
        }

        // Every shared layout comes round in a room no faction holds; a faction's own layout
        // (RoomLayout › Factions) only in that faction's rooms, and never in anyone else's.
        [Test]
        public void EveryLayoutComesRound()
        {
            foreach (RoomFunction place in PlacesWithLayouts())
            {
                var seen = new HashSet<RoomLayout>();
                for (int seed = 0; seed < 200; seed++) seen.Add(place.PickLayout(new RandomStream(new Seed((ulong)seed))));
                foreach (RoomLayout layout in place.Layouts)
                    Assert.AreEqual(!layout.IsFactionOwn, seen.Contains(layout), $"{place.DisplayName}: {layout.DisplayName}");

                foreach (RoomLayout layout in place.Layouts)
                {
                    if (!layout.IsFactionOwn) continue;
                    FactionDefinition owner = layout.Factions[0];
                    var style = new FactionStyle(Settings.DesignFor(owner));
                    bool comes = false;
                    for (int seed = 0; seed < 200 && !comes; seed++)
                        comes = place.PickLayout(new RandomStream(new Seed((ulong)seed)), owner, style) == layout;
                    Assert.IsTrue(comes, $"{place.DisplayName}: {layout.DisplayName} never comes round for {owner.name}");
                }
            }
        }

        // A faction's own take on a place is used by none of the others, fades out toward the
        // frontier of its territory, and the layouts a faction favours come up more often there.
        [Test]
        public void FactionsArrangePlacesTheirOwnWay()
        {
            int ownLayouts = 0;
            foreach (RoomFunction place in PlacesWithLayouts())
                foreach (RoomLayout layout in place.Layouts)
                {
                    if (!layout.IsFactionOwn) continue;
                    ownLayouts++;
                    FactionDefinition owner = layout.Factions[0];
                    foreach (FactionDesign design in Designs())
                    {
                        if (design.Faction == owner) continue;
                        for (int seed = 0; seed < 100; seed++)
                            Assert.AreNotSame(layout, place.PickLayout(new RandomStream(new Seed((ulong)seed)), design.Faction, new FactionStyle(design)),
                                              $"{design.Faction.name} used {owner.name}'s {layout.DisplayName}");
                    }

                    var frontier = new FactionStyle(Settings.DesignFor(owner), 0f);
                    for (int seed = 0; seed < 100; seed++)
                        Assert.AreNotSame(layout, place.PickLayout(new RandomStream(new Seed((ulong)seed)), owner, frontier),
                                          $"{layout.DisplayName} at the very edge of {owner.name}'s territory");
                }
            Assert.Greater(ownLayouts, 0, "no faction has a layout of its own");
        }

        [Test]
        public void AFavouredLayoutComesUpMoreOften()
        {
            RoomFunction restaurant = null;
            foreach (RoomFunction place in PlacesWithLayouts())
                if (place.name == "RestaurantRoomFunction") restaurant = place;
            Assert.IsNotNull(restaurant);
            RoomLayout diner = null;
            foreach (RoomLayout layout in restaurant.Layouts)
                if (layout.name == "DinerRoomLayout") diner = layout;
            Assert.IsNotNull(diner);

            FactionDesign voidDesign = Designs()[2];
            Assert.Greater(voidDesign.LayoutWeight(diner), 1f, "VOID doesn't favour the diner");

            int plain = 0, held = 0;
            for (int seed = 0; seed < 400; seed++)
            {
                if (restaurant.PickLayout(new RandomStream(new Seed((ulong)seed))) == diner) plain++;
                if (restaurant.PickLayout(new RandomStream(new Seed((ulong)seed)), voidDesign.Faction, new FactionStyle(voidDesign)) == diner) held++;
            }
            Assert.Greater(held, plain * 2, $"diners: {held} in VOID's rooms, {plain} in plain ones");
        }

        // A place whose layouts are all faction-own keeps its plain arrangement as a choice.
        [Test]
        public void APlacesOwnArrangementStaysWhenOnlyAFactionsLayoutFits()
        {
            var faction = UnityEngine.ScriptableObject.CreateInstance<FactionDefinition>();
            var layout = UnityEngine.ScriptableObject.CreateInstance<RoomLayout>();
            var place = UnityEngine.ScriptableObject.CreateInstance<RoomFunction>();
            try
            {
                var so = new SerializedObject(layout);
                SerializedProperty factions = so.FindProperty("_factions");
                factions.arraySize = 1;
                factions.GetArrayElementAtIndex(0).objectReferenceValue = faction;
                so.ApplyModifiedPropertiesWithoutUndo();
                var placeSo = new SerializedObject(place);
                SerializedProperty layouts = placeSo.FindProperty("_layouts");
                layouts.arraySize = 1;
                layouts.GetArrayElementAtIndex(0).objectReferenceValue = layout;
                placeSo.ApplyModifiedPropertiesWithoutUndo();

                bool own = false, plain = false;
                for (int seed = 0; seed < 100; seed++)
                {
                    RoomLayout picked = place.PickLayout(new RandomStream(new Seed((ulong)seed)), faction, new FactionStyle(null));
                    own |= picked == layout;
                    plain |= picked == null;
                }
                Assert.IsTrue(own && plain, $"own {own}, plain {plain}");
                Assert.IsNull(place.PickLayout(new RandomStream(new Seed(1UL))), "a room no faction holds used a faction's layout");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(place);
                UnityEngine.Object.DestroyImmediate(layout);
                UnityEngine.Object.DestroyImmediate(faction);
            }
        }

        [Test]
        public void APinnedLayoutWinsOnlyForItsOwnPlace()
        {
            var random = new RandomStream(new Seed(3UL));
            RoomFunction[] places = new List<RoomFunction>(PlacesWithLayouts()).ToArray();
            Assert.GreaterOrEqual(places.Length, 2);

            RoomLayout own = places[0].Layouts[places[0].Layouts.Count - 1];
            Assert.AreSame(own, places[0].PickLayout(random, own));
            Assert.AreNotSame(own, places[1].PickLayout(random, own), "another place's layout is ignored");
        }

        [Test]
        public void EveryLayoutBuildsWithItsPlaceIntact()
        {
            foreach (RoomFunction place in PlacesWithLayouts())
                foreach (RoomLayout layout in place.Layouts)
                {
                    var room = new RoomRecipe { Type = MapNodeType.Quiet, Place = place, Layout = layout };
                    int setPieces = 0;
                    for (int seed = 0; seed < Seeds; seed++)
                    {
                        string what = $"{place.DisplayName}: {layout.DisplayName}, seed {seed}";
                        RoomSample sample = RoomSampleBuilder.Build(room, Settings, null, seed.ToString());
                        Assert.IsTrue(sample.IsValid, $"{what}: {sample.Message}");
                        Assert.AreSame(layout, sample.Room.RoomLayout, what);
                        Assert.AreEqual($"{place.DisplayName}: {layout.DisplayName}", sample.Room.LayoutName, what);

                        foreach (PropPlacementOutcome outcome in sample.Furnishing.Outcomes)
                        {
                            // A building's rooms furnish themselves and one may be too small for a piece:
                            // the Room Lab reports such shortfalls, the check here is for the layouts of one room.
                            if (layout.IsBuilding) continue;
                            if (outcome.Placement.Required) Assert.Greater(outcome.Placed, 0, $"{what}: {outcome.Name} is missing");
                            if (outcome.Placement == layout.Props[0] && outcome.Placed > 0) setPieces++;
                        }
                        foreach (RoomIssue issue in sample.Issues)
                            StringAssert.DoesNotContain("can't be walked to", issue.Text, what);
                    }
                    if (!layout.IsBuilding) Assert.Greater(setPieces, Seeds / 2, $"{place.DisplayName}: {layout.DisplayName}'s first set piece seldom fits");
                }
        }

        // Junction is kept bare on purpose: one arrangement, its own.
        [Test]
        public void APlaceWithoutLayoutsBuildsNone()
        {
            foreach (RoomFunction function in Settings.Functions)
            {
                if (function == null || function.Layouts.Count > 0 || function.Landmark != null) continue;
                var room = new RoomRecipe { Type = MapNodeType.Quiet, Place = function };
                RoomSample sample = RoomSampleBuilder.Build(room, Settings, null, "5");
                Assert.IsTrue(sample.IsValid, sample.Message);
                Assert.IsNull(sample.Room.RoomLayout, function.DisplayName);
                Assert.AreEqual(function.DisplayName, sample.Room.LayoutName);
                return;
            }
        }
    }
}
