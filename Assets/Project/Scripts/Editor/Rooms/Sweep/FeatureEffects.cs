using System;
using System.Collections.Generic;
using System.Linq;

namespace CGD.Editor
{
    // What each world feature does to the fight in the rooms it stands in (World features step 9),
    // read off a sweep's rooms of one world: how often it stands, and how the rooms with it read
    // against the rooms without it on each measure. The rooms are compared place by place (a room's
    // place sets its size and layout, which move every measure), the difference of the two medians
    // in each place that has rooms both ways, then the median of those differences: a feature that
    // stands only in large rooms isn't credited with what their size does.
    public static class FeatureEffects
    {
        // What a feature is read on: the column heading and the room's score (NaN: no score).
        public static readonly (string Name, Func<RoomSweepResult, float> Score)[] Measures =
        {
            ("concealed %", r => r.Traits.ConcealedShare * 100f),
            ("covered %",   r => r.Traits.CoveredShare * 100f),
            ("hazard %",    r => r.Traits.HazardShare * 100f),
            ("narrow %",    r => r.Traits.NarrowShare * 100f),
            ("exposure %",  r => r.Sight.Exposure * 100f),
            ("sightline",   r => r.Sight.Sightline),
            ("miss",        r => r.Miss >= 0 ? r.Miss : float.NaN),
        };

        // One feature in one world's rooms.
        public sealed class Row
        {
            public Row(string feature, int rooms, int stands, int ofRooms, int placesCompared, float?[] effects)
            {
                Feature        = feature;
                Rooms          = rooms;
                Stands         = stands;
                OfRooms        = ofRooms;
                PlacesCompared = placesCompared;
                Effects        = effects;
            }

            public string Feature { get; }
            // Rooms it stood in, of how many of the world's.
            public int Rooms   { get; }
            public int OfRooms { get; }
            // Times it stood in those rooms in all.
            public int Stands  { get; }
            // Places with rooms both with it and without it: what the effects are read from.
            public int PlacesCompared { get; }
            // Per measure (Measures, in order): with it less without it; null where nothing compares.
            public float?[] Effects { get; }

            public float Share => OfRooms > 0 ? Rooms / (float)OfRooms : 0f;
            public float PerRoom => Rooms > 0 ? Stands / (float)Rooms : 0f;
        }

        // Every feature that stood in any of `rooms` (one world's), the most often standing first.
        public static List<Row> Of(IReadOnlyList<RoomSweepResult> rooms)
        {
            var rows = new List<Row>();
            foreach (string feature in rooms.SelectMany(r => r.Features).Distinct())
            {
                List<RoomSweepResult> with = rooms.Where(r => r.Features.Contains(feature)).ToList();
                int stands = with.Sum(r => r.Features.Count(f => f == feature));
                var effects = new float?[Measures.Length];
                int compared = 0;
                for (int m = 0; m < Measures.Length; m++)
                {
                    effects[m] = PairedEffect(rooms, feature, Measures[m].Score, out int places);
                    // Every room has the first measures; the miss only where it has a design.
                    if (m == 0) compared = places;
                }
                rows.Add(new Row(feature, with.Count, stands, rooms.Count, compared, effects));
            }
            rows.Sort((a, b) => a.Rooms != b.Rooms ? b.Rooms.CompareTo(a.Rooms) : string.CompareOrdinal(a.Feature, b.Feature));
            return rows;
        }

        // The median over places of (median with the feature − median without); null when no place
        // has rooms both ways with a score. `compared`: how many places had.
        public static float? PairedEffect(IReadOnlyList<RoomSweepResult> rooms, string feature, Func<RoomSweepResult, float> score, out int compared)
        {
            var differences = new List<float>();
            foreach (IGrouping<string, RoomSweepResult> place in rooms.GroupBy(r => r.Place))
            {
                float? with = Median(place.Where(r => r.Features.Contains(feature)).Select(score));
                float? without = Median(place.Where(r => !r.Features.Contains(feature)).Select(score));
                if (with.HasValue && without.HasValue) differences.Add(with.Value - without.Value);
            }
            compared = differences.Count;
            return Median(differences);
        }

        // The middle of the values with a score (the mean of the two middle ones for an even
        // count, so two rooms compare as their average); null when none has.
        private static float? Median(IEnumerable<float> values)
        {
            List<float> sorted = values.Where(v => !float.IsNaN(v)).OrderBy(v => v).ToList();
            if (sorted.Count == 0) return null;
            int middle = sorted.Count / 2;
            return sorted.Count % 2 == 1 ? sorted[middle] : (sorted[middle - 1] + sorted[middle]) * 0.5f;
        }
    }
}
