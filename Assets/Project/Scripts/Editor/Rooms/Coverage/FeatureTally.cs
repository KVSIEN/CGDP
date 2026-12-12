using System.Collections.Generic;
using CGD.Level;

namespace CGD.Editor
{
    // The world features tried in one world's rooms during a coverage run (PlaceCoverage), read
    // off each room's record (RoomStructure.Features): per feature and kind of site, how often it
    // was tried and how often it stood, so a feature that never fits its world's sites shows.
    public sealed class FeatureTally
    {
        private readonly Dictionary<(WorldFeature feature, SiteSlot slot), (int tried, int stood)> _counts = new();

        public int Rooms { get; private set; }

        // Each feature and kind of site, by kind of site and then name: how often tried, how often it stood.
        public List<(string name, SiteSlot slot, int tried, int stood)> Rows()
        {
            var rows = new List<(string name, SiteSlot slot, int tried, int stood)>();
            foreach (KeyValuePair<(WorldFeature feature, SiteSlot slot), (int tried, int stood)> count in _counts)
                rows.Add((Label(count.Key.feature), count.Key.slot, count.Value.tried, count.Value.stood));
            rows.Sort((a, b) => a.slot != b.slot ? a.slot.CompareTo(b.slot) : string.CompareOrdinal(a.name, b.name));
            return rows;
        }

        public void Add(RoomStructure structure)
        {
            Rooms++;
            foreach (FeatureTry tried in structure.Features)
            {
                if (tried.Feature == null) continue;
                var key = (tried.Feature, tried.Slot);
                _counts.TryGetValue(key, out (int tried, int stood) count);
                _counts[key] = (count.tried + 1, count.stood + (tried.Stood ? 1 : 0));
            }
        }

        // How a feature is named in the Room Lab's reports: its display name and its asset.
        internal static string Label(WorldFeature feature) => $"{feature.DisplayName} ({feature.name})";
    }
}
