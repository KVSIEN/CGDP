using System.Collections.Generic;
using UnityEngine;

namespace CGD.Level
{
    // The walk through a highland valley as a list of beats (HighlandBeat), and which site each
    // falls to. The sites are ranked from the way in, nearest first; the stronghold beat takes the
    // great plateau when there is one, else the site at its share of the way along (StrongholdRank),
    // never the nearest while there are others, so the walk opens on the beats before it. The sites
    // nearer the way in share out the beats before the stronghold in order, the farther ones those
    // after it, so every room reads in the same order however many sites it has.
    internal sealed class HighlandFlow
    {
        // A flow's empty entry: a Plot with a cache.
        private static readonly HighlandBeat Plain = new();

        private readonly HighlandBeat[] _beats;

        // `beats`: the rule's flow, in order. Empty = no flow.
        public HighlandFlow(HighlandBeat[] beats)
        {
            _beats = beats;
            StrongholdBeat = Find(beats);
        }

        // The stronghold's index in the flow, or -1 for no flow (none marked: the first beat).
        public int StrongholdBeat { get; }

        public bool Exists => StrongholdBeat >= 0;

        private static int Find(HighlandBeat[] beats)
        {
            if (beats.Length == 0) return -1;
            for (int beat = 0; beat < beats.Length; beat++)
                if (beats[beat] != null && beats[beat].Stronghold) return beat;
            return 0;
        }

        // The sites, nearest the way in first.
        public static List<int> Ranked(HighlandSkeleton skeleton, Vector2 wayIn)
        {
            var ranked = new List<int>(skeleton.SiteCount);
            for (int site = 0; site < skeleton.SiteCount; site++) ranked.Add(site);
            ranked.Sort((a, b) =>
            {
                int byNear = (skeleton.SiteAt(a) - wayIn).sqrMagnitude.CompareTo((skeleton.SiteAt(b) - wayIn).sqrMagnitude);
                return byNear != 0 ? byNear : a.CompareTo(b);
            });
            return ranked;
        }

        // The rank (from the way in) the stronghold beat falls to among `count` sites: its share of
        // the way along the flow, but never the nearest site while there are others.
        public int StrongholdRank(int count)
        {
            if (count <= 1) return 0;
            int rank = _beats.Length > 1 ? Mathf.RoundToInt(StrongholdBeat * (count - 1) / (float)(_beats.Length - 1)) : 0;
            return Mathf.Clamp(rank, StrongholdBeat > 0 ? 1 : 0, count - 1);
        }

        // Each site's beat, or null without a flow. `stronghold`: the site the stronghold beat
        // falls to: the great plateau (`great`, -1 for none) when there is one.
        public HighlandBeat[] Beats(HighlandSkeleton skeleton, Vector2 wayIn, int great, out int stronghold)
        {
            stronghold = -1;
            if (!Exists || skeleton.SiteCount == 0) return null;

            List<int> ranked = Ranked(skeleton, wayIn);
            int strongRank = great >= 0 ? ranked.IndexOf(great) : StrongholdRank(ranked.Count);
            stronghold = ranked[strongRank];

            var beats = new HighlandBeat[skeleton.SiteCount];
            int after = ranked.Count - strongRank - 1;
            for (int rank = 0; rank < ranked.Count; rank++)
            {
                int beat = rank < strongRank ? Spread(rank, strongRank, 0, StrongholdBeat)
                         : rank > strongRank ? Spread(rank - strongRank - 1, after, StrongholdBeat + 1, _beats.Length)
                         : -1;
                beats[ranked[rank]] = _beats[beat >= 0 ? beat : StrongholdBeat] ?? Plain;
            }
            return beats;
        }

        // The sites whose beat asks for a square plateau, and its half width; never the stronghold,
        // which may be raised as a crag. Null without a flow (`beats` null).
        public static Dictionary<int, int> SquarePlateaus(HighlandBeat[] beats, int stronghold)
        {
            if (beats == null) return null;
            var squares = new Dictionary<int, int>();
            for (int site = 0; site < beats.Length; site++)
                if (site != stronghold && beats[site].SquarePlateau > 0) squares[site] = beats[site].SquarePlateau;
            return squares;
        }

        // The `index`th of `count` sites spread over beats `from` to `to` (exclusive) in order, so
        // neighbours share a beat when there are more sites than beats; -1 when there are no beats
        // there (the site then takes the stronghold's).
        private static int Spread(int index, int count, int from, int to) =>
            to <= from ? -1 : from + Mathf.Min(to - from - 1, index * (to - from) / Mathf.Max(1, count));
    }
}
