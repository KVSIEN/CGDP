using System;
using System.Collections.Generic;
using CGD.Core;
using UnityEngine;

namespace CGD.Map
{
    // Reads hand-made maps and works out the generation numbers that would grow maps like
    // them: how long the main path runs and how much it winds, how many side rooms there are
    // and how they branch, fork and loop, which gates there are, which room types appear
    // where and how often, and which categories sit beside which. Measurement only; turning
    // the numbers into settings assets is the editor's job.
    //
    // Ranges span what the examples did. With fewer than WidenBelow examples they're widened
    // by one each way, so new maps vary instead of cloning the one or two examples.
    public static class MapStyleLearner
    {
        private const int   WidenBelow       = 3;
        private const float DepthMargin      = 0.05f;
        private const float MinAffinitySample = 0.75f;
        private const float NeutralBand      = 0.15f;

        // `spacings[i]` is the node spacing graphs[i] was laid out with (its grid cell size).
        public static LearnedMapStyle Learn(IReadOnlyList<MapGraph> graphs, IReadOnlyList<Vector2> spacings)
        {
            var style     = new LearnedMapStyle();
            var measured  = new List<MapMeasures>();
            var instances = new List<RoomInstance>();
            var adjacent  = new HashSet<MapNodeType>();
            var closest   = new Dictionary<MapNodeType, int>();
            var categories = new Dictionary<RoomCategory, int>();
            var pairs      = new Dictionary<(RoomCategory, RoomCategory), int>();
            int categorisedLinks = 0;

            for (int i = 0; i < graphs.Count; i++)
            {
                MapGraph graph = graphs[i];
                var analysis = new MapGraphAnalysis(graph);
                if (!analysis.ExitReachable || graph.FindFirst(MapNodeType.Boss) == null)
                {
                    style.Notes.Add($"Skipped example {i + 1}: it needs a Start, a Boss and a reachable Exit.");
                    continue;
                }

                MapMeasures m = MapStyleMeasurer.Measure(graph, analysis, spacings[i]);
                measured.Add(m);
                MapStyleMeasurer.CollectTypes(graph, analysis, m, instances, adjacent, closest);
                categorisedLinks += MapStyleMeasurer.CollectCategories(graph, categories, pairs);
            }

            style.MapCount = measured.Count;
            if (measured.Count == 0) return style;

            bool widen = measured.Count < WidenBelow;
            LearnLayout(style, measured, widen);
            LearnTypes(style, measured, instances, adjacent, closest, widen);
            LearnCategories(style, categories, pairs, categorisedLinks);
            Summarise(style, widen);
            return style;
        }

        // --- Turning measures into numbers -------------------------------------------------

        private static void LearnLayout(LearnedMapStyle style, List<MapMeasures> maps, bool widen)
        {
            int pathTurns = 0, pathSteps = 0, branchTurns = 0, branchSteps = 0, chains = 0, forks = 0;
            int shortcuts = 0, oneWay = 0, locked = 0, secret = 0, groups = 0, terminals = 0, direct = 0, eligible = 0;
            var chainLengths = new List<int>();
            var terminalCounts = new List<int>();

            style.MinBossDepth = int.MaxValue;
            style.GateMinDepth = -1;
            foreach (MapMeasures m in maps)
            {
                pathTurns += m.PathTurns; pathSteps += m.PathSteps;
                branchTurns += m.BranchTurns; branchSteps += m.BranchSteps;
                chains += m.Chains; forks += m.Forks;
                shortcuts += m.Shortcuts; oneWay += m.OneWayShortcuts;
                locked += m.Locked; secret += m.Secret; groups += m.Groups; terminals += m.TerminalLocks;
                direct += m.Direct; eligible += m.DirectEligible;
                chainLengths.AddRange(m.ChainLengths);
                terminalCounts.AddRange(m.TerminalCounts);

                style.MinBossDepth          = Mathf.Min(style.MinBossDepth, m.BossDepth);
                style.MaxSpread             = Mathf.Max(style.MaxSpread, m.Spread);
                style.MaxConnectionsPerNode = Mathf.Max(style.MaxConnectionsPerNode, m.MaxDegree);
                style.MaxGates              = Mathf.Max(style.MaxGates, m.Locked + m.Secret);
                style.MaxCombatInARow       = Mathf.Max(style.MaxCombatInARow, m.MaxCombatRun);
                if (m.AnyDirection) style.Direction = MapPathDirection.Any;
                if (m.GateMinDepth != int.MaxValue)
                    style.GateMinDepth = style.GateMinDepth < 0 ? m.GateMinDepth : Mathf.Min(style.GateMinDepth, m.GateMinDepth);
            }

            style.MinBossDepth          = Mathf.Max(2, style.MinBossDepth == int.MaxValue ? 2 : style.MinBossDepth);
            style.MaxSpread             = Mathf.Max(1, style.MaxSpread);
            style.MaxConnectionsPerNode = Mathf.Max(2, style.MaxConnectionsPerNode);
            style.MaxCombatInARow       = Mathf.Max(1, style.MaxCombatInARow);

            style.OptionalRooms = Span(maps, m => m.Optional, widen, 0);
            style.PathLength    = Span(maps, m => m.PathRooms, widen, 1);
            style.HubBranches   = Span(maps, m => m.HubBranches, widen, 0);
            style.LoopCount     = Span(maps, m => m.Loops, widen, 0);
            style.ShortcutCount = Span(maps, m => m.Shortcuts, widen, 0);

            style.PathWinding = pathSteps > 0 ? Round((float)pathTurns / pathSteps) : 0f;
            if (chainLengths.Count > 0) style.BranchLength = Span(chainLengths, widen, 1);
            if (branchSteps > 0) style.BranchWinding = Round((float)branchTurns / branchSteps);
            if (chains > 0) style.ForkChance = Round((float)forks / chains);
            if (shortcuts > 0) style.OneWayShortcutChance = Round((float)oneWay / shortcuts);

            style.LockedChance = groups > 0 ? Round(Mathf.Clamp01((float)locked / groups)) : 0f;
            style.SecretChance = groups > locked ? Round(Mathf.Clamp01((float)secret / (groups - locked))) : 0f;
            if (locked > 0) style.TerminalLockChance = Round((float)terminals / locked);
            if (terminalCounts.Count > 0) style.TerminalCount = Span(terminalCounts, widen, 2);
            style.DirectDoorChance = eligible > 0 ? Round((float)direct / eligible) : 0f;
        }

        private static void LearnTypes(LearnedMapStyle style, List<MapMeasures> maps, List<RoomInstance> instances,
                                       HashSet<MapNodeType> adjacent, Dictionary<MapNodeType, int> closest, bool widen)
        {
            foreach (MapNodeType type in Enum.GetValues(typeof(MapNodeType)))
            {
                if (type.IsStructural()) continue;

                var rule = new LearnedTypeRule { Type = type };
                style.TypeRules.Add(rule);

                var counts = new List<int>();
                int total = 0;
                foreach (MapMeasures m in maps)
                {
                    m.TypeCounts.TryGetValue(type, out int count);
                    counts.Add(count);
                    total += count;
                }
                rule.Seen = total > 0;
                if (!rule.Seen) continue;

                IntRange span = Span(counts, widen, 0);
                rule.Min    = span.Min;
                rule.Max    = span.Max;
                rule.Weight = Round(Mathf.Max(0.05f, (float)total / maps.Count));

                int onPath = 0, deadEnds = 0;
                float minDepth = 1f, maxDepth = 0f;
                foreach (Instance instance in instances)
                {
                    if (instance.Type != type) continue;
                    if (instance.OnMainPath) onPath++;
                    if (instance.DeadEnd) deadEnds++;
                    minDepth = Mathf.Min(minDepth, instance.Progress);
                    maxDepth = Mathf.Max(maxDepth, instance.Progress);
                }

                if (total >= 2)
                    rule.Placement = onPath == total ? MapPlacement.MainPathOnly : onPath == 0 ? MapPlacement.BranchOnly : MapPlacement.Anywhere;
                rule.MinDepth       = Round(Mathf.Clamp01(minDepth - DepthMargin));
                rule.MaxDepth       = Round(Mathf.Clamp01(maxDepth + DepthMargin));
                rule.PreferDeadEnds = total >= 2 && deadEnds >= total * 0.75f;
                rule.SeenAdjacent   = adjacent.Contains(type);
                rule.ClosestSpacing = closest.TryGetValue(type, out int spacing) ? spacing : 0;
            }
        }

        // Affinity = how often two categories really sat side by side, against how often
        // they would if rooms were shuffled at random. Pairs with too few chances to show
        // stay neutral.
        private static void LearnCategories(LearnedMapStyle style, Dictionary<RoomCategory, int> categories,
                                            Dictionary<(RoomCategory, RoomCategory), int> pairs, int links)
        {
            int rooms = 0;
            foreach (int count in categories.Values) rooms += count;
            if (rooms == 0 || links == 0) return;

            style.HasCategories = true;
            int categoryCount = Enum.GetValues(typeof(RoomCategory)).Length - 1;
            var zones = new Dictionary<ShipZone, int>();
            foreach (RoomCategory category in Enum.GetValues(typeof(RoomCategory)))
            {
                if (category == RoomCategory.None) continue;
                categories.TryGetValue(category, out int count);
                style.CategoryWeights[category] = Round((float)count / rooms * categoryCount);

                zones.TryGetValue(category.Zone(), out int inZone);
                zones[category.Zone()] = inZone + count;
            }
            foreach (KeyValuePair<ShipZone, int> zone in zones)
                style.ZoneShares[zone.Key] = Round((float)zone.Value / rooms * zones.Count);

            float sameSeen = 0f, sameExpected = 0f;
            foreach (KeyValuePair<RoomCategory, int> a in categories)
                foreach (KeyValuePair<RoomCategory, int> b in categories)
                {
                    if (a.Key > b.Key) continue;

                    float share    = (float)a.Value / rooms * b.Value / rooms;
                    float expected = links * (a.Key == b.Key ? share : 2f * share);
                    pairs.TryGetValue(PairKey(a.Key, b.Key), out int seen);

                    if (a.Key == b.Key)
                    {
                        sameSeen += seen;
                        sameExpected += expected;
                        continue;
                    }
                    if (expected < MinAffinitySample) continue;

                    float affinity = Round(Mathf.Clamp(seen / expected, 0.1f, 3f));
                    if (Mathf.Abs(affinity - 1f) >= NeutralBand) style.Affinities.Add((a.Key, b.Key, affinity));
                }

            if (sameExpected >= 1f) style.SameCategoryAffinity = Round(Mathf.Clamp(sameSeen / sameExpected, 0.1f, 3f));
        }

        private static void Summarise(LearnedMapStyle style, bool widen)
        {
            var notes = style.Notes;
            notes.Add($"Learned from {style.MapCount} map(s){(widen ? " — ranges widened by one each way, so new maps vary" : "")}.");
            notes.Add($"Main path {style.PathLength.Min}–{style.PathLength.Max} rooms, winding {style.PathWinding:0.00}, direction {style.Direction}; boss at least {style.MinBossDepth} away.");
            notes.Add($"Side rooms {style.OptionalRooms.Min}–{style.OptionalRooms.Max}, hub branches {style.HubBranches.Min}–{style.HubBranches.Max}, loops {style.LoopCount.Min}–{style.LoopCount.Max}, shortcuts {style.ShortcutCount.Min}–{style.ShortcutCount.Max}.");
            notes.Add($"Gates: locked {style.LockedChance:0.00}, secret {style.SecretChance:0.00}, at most {style.MaxGates}. Direct doors {style.DirectDoorChance:0.00}.");

            int seen = 0, unseen = 0;
            foreach (LearnedTypeRule rule in style.TypeRules)
                if (rule.Seen) seen++; else unseen++;
            notes.Add($"Room types: {seen} used, {unseen} never used (switched off).");
            notes.Add(style.HasCategories
                ? $"Categories: {style.Affinities.Count} neighbour pairs differ from chance."
                : "Categories: none set in the examples — the base category settings are kept.");
        }

        // --- Helpers -------------------------------------------------------------------

        private static IntRange Span(List<MapMeasures> maps, Func<MapMeasures, int> value, bool widen, int floor)
        {
            var values = new List<int>(maps.Count);
            foreach (MapMeasures m in maps) values.Add(value(m));
            return Span(values, widen, floor);
        }

        private static IntRange Span(List<int> values, bool widen, int floor)
        {
            int min = int.MaxValue, max = int.MinValue;
            foreach (int v in values)
            {
                min = Mathf.Min(min, v);
                max = Mathf.Max(max, v);
            }
            if (widen) { min--; max++; }
            min = Mathf.Max(floor, min);
            return new IntRange(min, Mathf.Max(min, max));
        }

        private static float Round(float value) => Mathf.Round(value * 100f) / 100f;
    }
}
