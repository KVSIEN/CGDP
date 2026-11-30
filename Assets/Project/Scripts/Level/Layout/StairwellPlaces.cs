using System;
using System.Collections.Generic;
using UnityEngine;

namespace CGD.Level
{
    // Where a stairwell's shaft may stand (LevelLayoutBuilder joins it to its two rooms), in any
    // shape (LevelStairwell): a straight run of stairs `width` tiles across and `length` long, its
    // lower deck's corridor reaching it at the tile past its low end and its upper deck's past its
    // high end; or a switchback, two lanes of half the width climbing half the length each and a
    // landing across the far end, both corridors reaching it past its near end; or an open well, a
    // switchback with a one-tile well between its lanes. Along x or y, either way round.
    internal static class StairwellPlaces
    {
        // Places tried for a shaft, nearest the two rooms' middle first.
        private const int MostTried = 48;
        // How far past its own length a shaft's middle may stand from the rooms' middle.
        private const int ExtraReach = 6;

        private static readonly bool[] BothWays = { true, false };

        public readonly struct Place
        {
            public Place(RectInt shaft, Vector2Int lowerEntry, Vector2Int upperEntry, StairwellShape shape = StairwellShape.Straight)
            {
                Shaft      = shaft;
                LowerEntry = lowerEntry;
                UpperEntry = upperEntry;
                Shape      = shape;
            }

            public RectInt    Shaft      { get; }
            public Vector2Int LowerEntry { get; }
            public Vector2Int UpperEntry { get; }
            public StairwellShape Shape { get; }
        }

        // Tiles of stairs a shaft needs to climb a deck, a level (RoomElevation.StepHeight) a tile.
        public static int LengthFor(float deckHeight) => Mathf.Max(1, Mathf.CeilToInt(deckHeight / RoomElevation.StepHeight));

        // Every place worth trying, each shape nearest `middle` first: open wells first when
        // `openWell`, then switchbacks when `switchback` (they take less room than a straight shaft),
        // then straight shafts.
        public static List<Place> Candidates(Vector2 middle, int width, int length, bool switchback, bool openWell = false)
        {
            var places = new List<Place>();
            if (switchback && openWell) places.AddRange(NearestSwitchbacks(middle, width, length, well: true));
            if (switchback) places.AddRange(NearestSwitchbacks(middle, width, length));
            places.AddRange(Nearest(middle, width, length));
            return places;
        }

        // A switchback's places nearest `middle` first: lanes of half the width (one tile at least),
        // each climbing half the length (rounded up), and a landing row; with `well`, an open well
        // one tile across between the lanes.
        public static List<Place> NearestSwitchbacks(Vector2 middle, int width, int length, bool well = false)
        {
            int lane = Mathf.Max(1, width / 2), climb = (length + 1) / 2, gap = well ? 1 : 0;
            StairwellShape shape = well ? StairwellShape.OpenWell : StairwellShape.Switchback;
            var centre = new Vector2Int(Mathf.RoundToInt(middle.x), Mathf.RoundToInt(middle.y));
            var places = new List<(float distance, int order, Place place)>();
            int reach = climb + 1 + ExtraReach;
            for (int dx = -reach; dx <= reach; dx++)
                for (int dy = -reach; dy <= reach; dy++)
                    foreach (bool alongX in BothWays)
                        foreach (bool nearAtMin in BothWays)
                            foreach (bool firstLaneLow in BothWays)
                            {
                                Vector2Int size = alongX ? new Vector2Int(climb + 1, lane * 2 + gap) : new Vector2Int(lane * 2 + gap, climb + 1);
                                var shaft = new RectInt(centre + new Vector2Int(dx, dy) - size / 2, size);
                                int across = alongX ? shaft.yMin : shaft.xMin;
                                int first = across + (firstLaneLow ? 0 : lane + gap) + lane / 2, second = across + (firstLaneLow ? lane + gap : 0) + lane / 2;
                                int near = alongX ? (nearAtMin ? shaft.xMin - 1 : shaft.xMax) : (nearAtMin ? shaft.yMin - 1 : shaft.yMax);
                                Vector2Int lower = alongX ? new Vector2Int(near, first) : new Vector2Int(first, near);
                                Vector2Int upper = alongX ? new Vector2Int(near, second) : new Vector2Int(second, near);
                                places.Add((Vector2.Distance(shaft.center, middle), places.Count, new Place(shaft, lower, upper, shape)));
                            }
            return Closest(places);
        }

        // The places nearest `middle` first (ties in a fixed order, so a seed lays out the same).
        // Each entry stands in the middle of its end, a tile out.
        public static List<Place> Nearest(Vector2 middle, int width, int length)
        {
            var centre = new Vector2Int(Mathf.RoundToInt(middle.x), Mathf.RoundToInt(middle.y));
            var places = new List<(float distance, int order, Place place)>();
            int reach = length + ExtraReach;
            for (int dx = -reach; dx <= reach; dx++)
                for (int dy = -reach; dy <= reach; dy++)
                    foreach (bool alongX in BothWays)
                        foreach (bool up in BothWays)
                        {
                            Vector2Int size = alongX ? new Vector2Int(length, width) : new Vector2Int(width, length);
                            var shaft = new RectInt(centre + new Vector2Int(dx, dy) - size / 2, size);
                            Vector2Int along = alongX ? Vector2Int.right : Vector2Int.up;
                            Vector2Int lowEnd = alongX ? new Vector2Int(shaft.xMin - 1, shaft.yMin + width / 2)
                                                       : new Vector2Int(shaft.xMin + width / 2, shaft.yMin - 1);
                            Vector2Int highEnd = lowEnd + along * (length + 1);
                            var place = up ? new Place(shaft, lowEnd, highEnd) : new Place(shaft, highEnd, lowEnd);
                            places.Add((Vector2.Distance(shaft.center, middle), places.Count, place));
                        }
            return Closest(places);
        }

        // The first MostTried places by distance (ties in the order they were made, so a seed lays out the same).
        private static List<Place> Closest(List<(float distance, int order, Place place)> places)
        {
            places.Sort((x, y) => x.distance != y.distance ? x.distance.CompareTo(y.distance) : x.order.CompareTo(y.order));
            int count = Mathf.Min(MostTried, places.Count);
            var nearest = new List<Place>(count);
            for (int i = 0; i < count; i++) nearest.Add(places[i].place);
            return nearest;
        }

        // Whether the shaft is free on both decks, and each entry on its own deck.
        public static bool Fits(Place place, Func<Vector2Int, bool> freeLow, Func<Vector2Int, bool> freeUp)
        {
            foreach (Vector2Int tile in place.Shaft.allPositionsWithin)
                if (!freeLow(tile) || !freeUp(tile)) return false;
            return freeLow(place.LowerEntry) && freeUp(place.UpperEntry);
        }
    }
}
