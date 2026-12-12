using System.Collections.Generic;
using System.Linq;
using System.Text;
using CGD.Level;

namespace CGD.Editor
{
    // The place coverage (PlaceCoverage) as Markdown: the gaps first, then per world a row per
    // place it builds outdoors (its site, how often it got one, whether its anchor stood in it,
    // the site's size), the places it keeps indoors, and its world features (how often each stood).
    public static class PlaceCoverageReport
    {
        public static string Write(PlaceCoverage coverage, int seeds)
        {
            var text = new StringBuilder();
            text.AppendLine("# Place coverage");
            text.AppendLine();
            text.AppendLine($"{RoomSweep.Describe(coverage.Recipe)}, {seeds} seed(s) per place and world, each pinned outdoors.");
            text.AppendLine("Hosted: a site of its own in at least half its rooms, and everything it requires inside that site every time.");
            text.AppendLine();

            List<PlaceCoverageCell> gaps = coverage.Cells.Where(cell => cell.IsGap).ToList();
            text.AppendLine(gaps.Count == 0 ? "**No gaps.**" : $"**{gaps.Count} gap(s)**: give the place a site, or keep it indoors in that world (World Form › Kept Indoors).");
            foreach (PlaceCoverageCell gap in gaps) text.AppendLine($"- {NameOf(gap.Form)}: {gap.Place.DisplayName} — {Why(gap)}");

            foreach (WorldForm form in coverage.Forms) WriteForm(text, form, coverage.Cells.Where(cell => cell.Form == form).ToList(), coverage.FeaturesIn(form));
            return text.ToString();
        }

        private static void WriteForm(StringBuilder text, WorldForm form, List<PlaceCoverageCell> cells, FeatureTally features)
        {
            text.AppendLine();
            text.AppendLine($"## {NameOf(form)}");
            text.AppendLine();
            if (form.Outside == null)
            {
                text.AppendLine("No outside: every place is one of its interiors.");
                return;
            }

            text.AppendLine("| Place | Site | Got a site | Anchor in it | Site tiles | |");
            text.AppendLine("|---|---|---|---|---|---|");
            foreach (PlaceCoverageCell cell in cells)
            {
                if (!cell.IsSurveyed) continue;
                text.AppendLine($"| {cell.Place.DisplayName} | {Sites(cell)} | {cell.Sited}/{cell.Built + cell.Failed} | {cell.Anchored}/{cell.Sited} | {cell.AverageSiteTiles:0} | {(cell.IsGap ? "**gap**" : "")} |");
            }

            string kept = string.Join(", ", cells.Where(cell => cell.KeptIndoors).Select(cell => cell.Place.DisplayName));
            if (kept.Length > 0) text.AppendLine().AppendLine($"Kept indoors: {kept}.");
            string streets = string.Join(", ", cells.Where(cell => cell.IsStreets && !cell.KeptIndoors).Select(cell => cell.Place.DisplayName));
            if (streets.Length > 0) text.AppendLine().AppendLine($"Streets themselves: {streets}.");
            WriteFeatures(text, features);
        }

        // The world's features over the rooms built: how often each was tried on its kind of site,
        // how often it stood, and how many a room that makes.
        private static void WriteFeatures(StringBuilder text, FeatureTally features)
        {
            if (features == null) return;
            var rows = features.Rows();
            text.AppendLine();
            if (rows.Count == 0)
            {
                text.AppendLine($"No world features tried in its {features.Rooms} room(s).");
                return;
            }
            text.AppendLine($"World features over its {features.Rooms} room(s):");
            text.AppendLine();
            text.AppendLine("| Feature | Site | Stood | Tried | A room | |");
            text.AppendLine("|---|---|---|---|---|---|");
            foreach ((string name, SiteSlot slot, int tried, int stood) in rows)
                text.AppendLine($"| {name} | {slot} | {stood} | {tried} | {stood / (float)features.Rooms:0.00} | {(stood == 0 ? "**never fits**" : "")} |");
        }

        private static string NameOf(WorldForm form) => $"{form.NameOf(outdoors: true)} ({form.name})";

        private static string Sites(PlaceCoverageCell cell) =>
            cell.Sites.Count == 0 ? "—" : string.Join(", ", cell.Sites.OrderByDescending(site => site.Value).Select(site => $"{site.Key} ×{site.Value}"));

        private static string Why(PlaceCoverageCell cell)
        {
            if (cell.Failed > 0) return $"{cell.Failed} room(s) could not be built outdoors";
            if (cell.Sited * 2 < cell.Built) return $"a site in only {cell.Sited} of {cell.Built} rooms";
            return $"its required pieces stood outside its site in {cell.Sited - cell.Anchored} of {cell.Sited} rooms";
        }
    }
}
