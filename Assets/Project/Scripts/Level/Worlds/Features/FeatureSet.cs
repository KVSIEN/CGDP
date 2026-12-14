using System;
using System.Collections.Generic;
using CGD.Core;
using UnityEngine;

namespace CGD.Level
{
    // What one world is made of (BioHighlandsFeatureSet, later VOID's streets and TECH's grounds):
    // for each kind of site its builders hand out (SiteSlot), the features that stand there by
    // weight. A world's builders (HighlandStructureRule, TownStructureRule, TerracedGroundsStructureRule,
    // OpenGroundStructureRule, BuildingStructureRule, WaysInStructureRule) ask it rather than each holding a list of its own, so a world's
    // vocabulary is read off one asset (Documentation/Plans/world_features.md).
    [CreateAssetMenu(fileName = "FeatureSet", menuName = "CGD/Level/Worlds/Feature Set")]
    public class FeatureSet : ScriptableObject
    {
        private static readonly int SlotCount = Enum.GetValues(typeof(SiteSlot)).Length;

        [Tooltip("For each kind of site, what stands there. A kind not listed is left as it is")]
        [SerializeField] private SlotFeatures[] _slots = Array.Empty<SlotFeatures>();

        // Whether any site of `slot` can get a feature, so builders hand none out (and draw
        // nothing) when it can't.
        public bool Builds(SiteSlot slot)
        {
            SlotFeatures features = For(slot);
            if (features == null) return false;
            foreach (FeatureChoice choice in features.Features)
                if (Counts(choice, hostsOnly: false)) return true;
            return false;
        }

        // A feature for a site of `slot` by weight, or null to leave the site as it is (never
        // among hosts only, which picks among the features that can host the room's place).
        public WorldFeature Pick(SiteSlot slot, RandomStream random, bool hostsOnly = false)
        {
            SlotFeatures features = For(slot);
            if (features == null) return null;

            float total = hostsOnly ? 0f : features.OpenWeight;
            foreach (FeatureChoice choice in features.Features)
                if (Counts(choice, hostsOnly)) total += choice.Weight;
            if (total <= 0f) return null;

            float roll = random.Range(0f, total);
            foreach (FeatureChoice choice in features.Features)
            {
                if (!Counts(choice, hostsOnly)) continue;
                if (roll < choice.Weight) return choice.Feature;
                roll -= choice.Weight;
            }
            return null;
        }

        // Builds on each site in turn, a feature picked for its slot, until its slot has had as
        // many as a room takes. How many were built.
        public int BuildOn(IEnumerable<WorldSite> sites, RandomStream random) => Build(sites, random, null);

        // As BuildOn, for sites all of `slot` (an Open Ground layer's, found one at a time): stops
        // asking for more once the slot has had as many as a room takes, so the rest of the room
        // is never searched.
        public int BuildOn(SiteSlot slot, IEnumerable<WorldSite> sites, RandomStream random) => Build(sites, random, slot);

        private int Build(IEnumerable<WorldSite> sites, RandomStream random, SiteSlot? only)
        {
            var built = new int[SlotCount];
            int total = 0;
            foreach (WorldSite site in sites)
            {
                if (only.HasValue && IsFull(only.Value, built)) break;
                SlotFeatures features = For(site.Slot);
                if (features == null || (features.MostPerRoom > 0 && built[(int)site.Slot] >= features.MostPerRoom)) continue;

                WorldFeature feature = Pick(site.Slot, random);
                if (feature == null || !site.TryBuild(feature, null, random)) continue;
                built[(int)site.Slot]++;
                total++;
            }
            return total;
        }

        // Whether `slot` takes no other feature this room: the set lists none for it, or it has had its most.
        private bool IsFull(SiteSlot slot, int[] built)
        {
            SlotFeatures features = For(slot);
            return features == null || (features.MostPerRoom > 0 && built[(int)slot] >= features.MostPerRoom);
        }

        private SlotFeatures For(SiteSlot slot)
        {
            foreach (SlotFeatures features in _slots)
                if (features != null && features.Slot == slot) return features;
            return null;
        }

        private static bool Counts(FeatureChoice choice, bool hostsOnly) =>
            choice != null && choice.Feature != null && choice.Weight > 0f && (!hostsOnly || choice.Feature.CanHost);
    }
}
