using System;
using System.Collections.Generic;
using UnityEngine;

namespace CGD.Level
{
    // Where a stairwell's shaft may stand, in any shape (LevelStairwell): a straight run of stairs
    // `width` tiles across and `length` long, its lower deck's corridor reaching it at the tile past
    // its low end and its upper deck's past its high end; or a switchback, two lanes of half the
    // width climbing half the length each and a landing across the far end, both corridors reaching
    // it past its near end; or an open well, a switchback with a one-tile well between its lanes.
    // Along x or y, either way round. What makes a place good is the caller's: an outside shaft is
    // ranked by the corridors it needs (StairwellSites), a stair core inside two stacked rooms by how
    // it sits in them (StairCorePlaces).
    internal static class StairwellPlaces
    {
        // Places the tests' NearestSwitchbacks lists.
        private const int MostTried = 48;
        // How far past its own length a shaft's middle may stand from a point it is placed around.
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

            // The way out of the shaft through an entry: where its corridor comes from.
            public Vector2Int OutwardAt(Vector2Int entry)
            {
                if (entry.x < Shaft.xMin) return Vector2Int.left;
                if (entry.x >= Shaft.xMax) return Vector2Int.right;
                return entry.y < Shaft.yMin ? Vector2Int.down : Vector2Int.up;
            }
        }

        // Tiles of stairs a shaft needs to climb a deck, a level (RoomElevation.StepHeight) a tile.
        public static int LengthFor(float deckHeight) => Mathf.Max(1, Mathf.CeilToInt(deckHeight / RoomElevation.StepHeight));

        // The shapes worth trying, the most wanted first: an open well when `openWell` was drawn, then
        // a switchback when `switchback` (they take less room than a straight shaft), then straight.
        public static List<StairwellShape> ShapesFor(bool switchback, bool openWell)
        {
            var shapes = new List<StairwellShape>(3);
            if (switchback && openWell) shapes.Add(StairwellShape.OpenWell);
            if (switchback) shapes.Add(StairwellShape.Switchback);
            shapes.Add(StairwellShape.Straight);
            return shapes;
        }

        // The tiles a shape's shaft takes along its climb (x) and across it (y), whichever way it is turned.
        public static Vector2Int SizeOf(StairwellShape shape, int width, int length)
        {
            if (shape == StairwellShape.Straight) return new Vector2Int(length, width);
            int lane = Mathf.Max(1, width / 2), gap = shape == StairwellShape.OpenWell ? 1 : 0;
            return new Vector2Int((length + 1) / 2 + 1, lane * 2 + gap);
        }

        // Every place of `shape` whose shaft is centred (rounded down) on a tile of `centres`, in a fixed
        // order, so a seed lays out the same.
        public static void AddWithin(List<Place> places, RectInt centres, StairwellShape shape, int width, int length)
        {
            foreach (Vector2Int centre in centres.allPositionsWithin)
                if (shape == StairwellShape.Straight) AddStraights(places, centre, width, length);
                else AddSwitchbacks(places, centre, width, length, shape);
        }

        // A switchback's places nearest `middle` first: lanes of half the width (one tile at least),
        // each climbing half the length (rounded up), and a landing row; with `well`, an open well
        // one tile across between the lanes.
        public static List<Place> NearestSwitchbacks(Vector2 middle, int width, int length, bool well = false)
        {
            StairwellShape shape = well ? StairwellShape.OpenWell : StairwellShape.Switchback;
            var centre = new Vector2Int(Mathf.RoundToInt(middle.x), Mathf.RoundToInt(middle.y));
            int reach = (length + 1) / 2 + 1 + ExtraReach;
            var places = new List<Place>();
            AddWithin(places, new RectInt(centre - Vector2Int.one * reach, Vector2Int.one * (reach * 2 + 1)), shape, width, length);

            var order = new List<(float distance, int order)>(places.Count);
            for (int i = 0; i < places.Count; i++) order.Add((Vector2.Distance(places[i].Shaft.center, middle), i));
            order.Sort((x, y) => x.distance != y.distance ? x.distance.CompareTo(y.distance) : x.order.CompareTo(y.order));
            var nearest = new List<Place>(MostTried);
            for (int i = 0; i < Mathf.Min(MostTried, order.Count); i++) nearest.Add(places[order[i].order]);
            return nearest;
        }

        private static void AddSwitchbacks(List<Place> places, Vector2Int centre, int width, int length, StairwellShape shape)
        {
            int lane = Mathf.Max(1, width / 2), gap = shape == StairwellShape.OpenWell ? 1 : 0;
            Vector2Int run = SizeOf(shape, width, length);
            foreach (bool alongX in BothWays)
                foreach (bool nearAtMin in BothWays)
                    foreach (bool firstLaneLow in BothWays)
                    {
                        Vector2Int size = alongX ? run : new Vector2Int(run.y, run.x);
                        var shaft = new RectInt(centre - size / 2, size);
                        int across = alongX ? shaft.yMin : shaft.xMin;
                        int first = across + (firstLaneLow ? 0 : lane + gap) + lane / 2, second = across + (firstLaneLow ? lane + gap : 0) + lane / 2;
                        int near = alongX ? (nearAtMin ? shaft.xMin - 1 : shaft.xMax) : (nearAtMin ? shaft.yMin - 1 : shaft.yMax);
                        Vector2Int lower = alongX ? new Vector2Int(near, first) : new Vector2Int(first, near);
                        Vector2Int upper = alongX ? new Vector2Int(near, second) : new Vector2Int(second, near);
                        places.Add(new Place(shaft, lower, upper, shape));
                    }
        }

        // Each entry stands in the middle of its end, a tile out.
        private static void AddStraights(List<Place> places, Vector2Int centre, int width, int length)
        {
            foreach (bool alongX in BothWays)
                foreach (bool up in BothWays)
                {
                    Vector2Int size = alongX ? new Vector2Int(length, width) : new Vector2Int(width, length);
                    var shaft = new RectInt(centre - size / 2, size);
                    Vector2Int along = alongX ? Vector2Int.right : Vector2Int.up;
                    Vector2Int lowEnd = alongX ? new Vector2Int(shaft.xMin - 1, shaft.yMin + width / 2)
                                               : new Vector2Int(shaft.xMin + width / 2, shaft.yMin - 1);
                    Vector2Int highEnd = lowEnd + along * (length + 1);
                    places.Add(up ? new Place(shaft, lowEnd, highEnd) : new Place(shaft, highEnd, lowEnd));
                }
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
