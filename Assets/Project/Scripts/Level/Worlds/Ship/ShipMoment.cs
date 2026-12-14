using System;
using System.Collections.Generic;
using CGD.Core;
using UnityEngine;

namespace CGD.Level
{
    // The one place in a world's outdoor room where the ship shows through (GDD › The Ship Beneath,
    // Three Worlds Aboard): a hull plate breaking out of a cave wall, a viewport onto the stars at
    // the edge of TECH's city, a sealed bulkhead at the end of a VOID street. Every outdoor room of
    // a world that has one gets exactly one, against the room's own outer wall (HullSites), on the
    // far side from the way in where there is room, so it is seen on the way in. Each world says it
    // its own way: one of its features, picked by weight (WorldForm › Ship Moment).
    [Serializable]
    public class ShipMoment
    {
        [Tooltip("What shows the ship, one picked by weight for each room (a ClusterFeature laid out against the Walls, its centre the hero piece). Empty = none")]
        [SerializeField] private FeatureChoice[] _features = Array.Empty<FeatureChoice>();
        [Tooltip("Tiles of outer wall a site spans at most: the room's wall is cut into stretches this long")]
        [SerializeField, Min(1)] private int _stretch = 4;

        public bool IsUsed
        {
            get
            {
                foreach (FeatureChoice choice in _features)
                    if (Counts(choice)) return true;
                return false;
            }
        }

        // Builds one of its features on a stretch of the room's outer wall: a feature by weight,
        // tried on every stretch, far ones first, then the next feature if none took it. False when
        // nothing fitted (no free wall). Draws only from `random`.
        public bool TryPlace(RoomStructure structure, RandomStream random)
        {
            List<WorldSite> sites = HullSites.Of(structure, _stretch, new List<RectInt>());
            if (sites.Count == 0) return false;
            random.Shuffle(sites);
            FarFirst(sites, WorldSite.WayInto(structure));

            var left = new List<FeatureChoice>();
            foreach (FeatureChoice choice in _features)
                if (Counts(choice)) left.Add(choice);
            while (left.Count > 0)
            {
                FeatureChoice choice = random.PickWeighted(left, c => c.Weight);
                foreach (WorldSite site in sites)
                    if (site.TryBuild(choice.Feature, null, random)) return true;
                left.Remove(choice);
            }
            return false;
        }

        // The sites at least as far from the way in as the middle one come first, each half kept in
        // its shuffled order: the far wall, but not always the same stretch of it.
        private static void FarFirst(List<WorldSite> sites, Vector2 wayIn)
        {
            var distances = new List<float>(sites.Count);
            foreach (WorldSite site in sites) distances.Add((site.Centre - wayIn).sqrMagnitude);
            var sorted = new List<float>(distances);
            sorted.Sort();
            float middle = sorted[sorted.Count / 2];

            var far = new List<WorldSite>(sites.Count);
            var near = new List<WorldSite>(sites.Count);
            for (int i = 0; i < sites.Count; i++) (distances[i] >= middle ? far : near).Add(sites[i]);
            sites.Clear();
            sites.AddRange(far);
            sites.AddRange(near);
        }

        private static bool Counts(FeatureChoice choice) => choice != null && choice.Feature != null && choice.Weight > 0f;
    }
}
