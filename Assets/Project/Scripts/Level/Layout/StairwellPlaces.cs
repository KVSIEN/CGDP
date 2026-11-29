using System;
using System.Collections.Generic;
using UnityEngine;

namespace CGD.Level
{
    // Where a stairwell's shaft may stand (LevelLayoutBuilder joins it to its two rooms): a
    // straight run of stairs `width` tiles across and `length` long, along x or y, climbing either
    // way, its lower deck's corridor reaching it at the tile past its low end and its upper deck's
    // at the tile past its high end.
    internal static class StairwellPlaces
    {
        // Places tried for a shaft, nearest the two rooms' middle first.
        private const int MostTried = 48;
        // How far past its own length a shaft's middle may stand from the rooms' middle.
        private const int ExtraReach = 6;

        private static readonly bool[] BothWays = { true, false };

        public readonly struct Place
        {
            public Place(RectInt shaft, Vector2Int lowerEntry, Vector2Int upperEntry)
            {
                Shaft      = shaft;
                LowerEntry = lowerEntry;
                UpperEntry = upperEntry;
            }

            public RectInt    Shaft      { get; }
            public Vector2Int LowerEntry { get; }
            public Vector2Int UpperEntry { get; }
        }

        // Tiles of stairs a shaft needs to climb a deck, a level (RoomElevation.StepHeight) a tile.
        public static int LengthFor(float deckHeight) => Mathf.Max(1, Mathf.CeilToInt(deckHeight / RoomElevation.StepHeight));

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
