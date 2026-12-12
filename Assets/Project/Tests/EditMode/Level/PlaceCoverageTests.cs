using System.Linq;
using NUnit.Framework;
using UnityEditor;
using CGD.Editor;
using CGD.Level;
using CGD.Map;

namespace CGD.Tests
{
    // Plan step 9: every place is either hosted out in every world's outside (a site of its own,
    // its required pieces in it) or kept indoors by that world on purpose (WorldForm › Kept Indoors).
    public class PlaceCoverageTests
    {
        private const string SettingsPath = "Assets/Project/Data/Level/DefaultLevelBuildSettings.asset";
        private const string ContentPath = "Assets/Project/Data/Map/Content/StandardMapContentSettings.asset";

        private static RoomLabRecipe Recipe()
        {
            var settings = AssetDatabase.LoadAssetAtPath<LevelBuildSettings>(SettingsPath);
            var content = AssetDatabase.LoadAssetAtPath<MapContentSettings>(ContentPath);
            Assert.IsNotNull(settings, $"Missing {SettingsPath}");
            Assert.IsNotNull(content, $"Missing {ContentPath}");
            var room = new RoomChoice
            {
                AnyType = false, Type = MapNodeType.Combat, Faction = RoomChoice.None, Section = RoomChoice.None, Tier = 1,
                LinkNorth = RoomDoorwayLink.Direct, LinkEast = RoomDoorwayLink.Direct,
                LinkSouth = RoomDoorwayLink.Direct, LinkWest = RoomDoorwayLink.Direct,
            };
            return new RoomLabRecipe { BuildSettings = settings, Content = content, Room = room };
        }

        [Test]
        public void EveryPlaceIsHostedOrKeptIndoorsInEveryWorld()
        {
            var coverage = new PlaceCoverage(Recipe(), seeds: 2);
            Assert.That(coverage.Forms.Count, Is.EqualTo(6), "the three realities' two worlds each");
            coverage.RunAll();

            string gaps = string.Join("\n", coverage.Cells.Where(cell => cell.IsGap)
                                                         .Select(cell => $"{cell.Form.name}: {cell.Place.DisplayName} ({cell.Sited}/{cell.Built} sited, {cell.Anchored} anchored, {cell.Failed} failed)"));
            Assert.IsEmpty(gaps, "places neither hosted nor kept indoors:\n" + gaps + "\n\n" + PlaceCoverageReport.Write(coverage, 2));

            // The same run tallies each world's features (FeatureTally), for the report's table.
            foreach (WorldForm form in coverage.Forms)
                if (form.Outside != null) Assert.Greater(coverage.FeaturesIn(form)?.Rooms ?? 0, 0, $"{form.name}: its rooms' features tallied");
            Assert.IsTrue(coverage.Forms.Any(form => coverage.FeaturesIn(form)?.Rows().Any(row => row.stood > 0) == true), "features stood in some world");
            StringAssert.Contains("World features over its", PlaceCoverageReport.Write(coverage, 2));
        }

        [Test]
        public void TheMostUsedPlacesAreNeverKeptIndoors()
        {
            string[] most = { "Restaurant", "Casino", "School", "Medical Bay", "Bar & Lounge", "Offices", "Security Office", "Store" };
            foreach (WorldForm form in new PlaceCoverage(Recipe(), seeds: 1).Forms)
                foreach (RoomFunction place in RoomSweep.Places())
                    if (most.Contains(place.DisplayName))
                        Assert.IsTrue(form.BuildsOutside(place), $"{form.name} keeps {place.DisplayName} indoors");
        }
    }
}
