using System;
using System.Collections.Generic;
using CGD.Algorithms;
using UnityEngine;
using CGD.Core;

namespace CGD.Level
{
    // A miniature town: open streets and plazas with walled buildings standing among them. The
    // room is cut into a grid of lots by streets; each lot gets a building from the lot list
    // (BuildingPlan), walled all round with one front door onto a street. The streets stay
    // open — long sight lines and room to move — while everything inside a building is close
    // quarters, a doorway at a time.
    //
    // Lots that would swallow a doorway of the room, its centre spot or an earlier structure are
    // left open as plazas, and so are a share of the rest (Empty Lot Chance). Streets are
    // furnished by Street Function. Some gaps between lots can be narrow alleys instead of streets
    // (Alley Tiles). Use it on a large room with an open ceiling.
    //
    // As a world's streets (WorldForm › Outside, IPlaceHost) the room's own place gets the lot
    // nearest the room's middle: its own building when a plan on the lot list hosts it (a police
    // station, a bar), else a building of one room it furnishes, its front door on the street.
    //
    // With Features, the town hands its ground out as sites (WorldSite) once its buildings stand:
    // the lots left empty (and the ground past the last lots, too narrow for a lot) as Gaps, each stretch of alley or street between two lots as an Alley
    // or a Lane, and the strip of way along each building's front as a Frontage, built on from a
    // stream of their own so the buildings are as they would be without.
    [CreateAssetMenu(fileName = "TownStructureRule", menuName = "CGD/Level/Structure/Town")]
    public class TownStructureRule : RoomStructureRule, IPlaceHost
    {
        private const RoomTileTags KeepOut = WorldSite.KeepOut;

        [Tooltip("The buildings the town is made of, by weight. A building only goes on a lot its plan fits")]
        [SerializeField] private TownLot[] _lots = Array.Empty<TownLot>();
        [Tooltip("Tiles along each side of a lot (the building's footprint)")]
        [SerializeField] private IntRange _lotSize = new(7, 10);
        [Tooltip("Tiles wide the streets between lots are (1 = 3 m with the default tiles)")]
        [SerializeField, Min(1)] private int _streetTiles = 2;
        [Tooltip("Tiles wide an alley between two lots is. 0 = no alleys, every gap a street")]
        [SerializeField, Min(0)] private int _alleyTiles;
        [Tooltip("Chance each gap between two lots is an alley rather than a street")]
        [SerializeField, Range(0f, 1f)] private float _alleyChance = 0.5f;
        [Tooltip("Tiles of street kept between the outer lots and the room's walls, so the way in from a corridor is a street")]
        [SerializeField, Min(1)] private int _margin = 2;
        [Tooltip("Chance a lot is left as an open plaza instead of getting a building")]
        [SerializeField, Range(0f, 1f)] private float _emptyLotChance = 0.15f;
        [Tooltip("Metres tall the inside of every building is, its roof and inner walls (their fronts still reach the room's full wall height). 0 = as tall as the room")]
        [SerializeField, Min(0f)] private float _storeyHeight;
        [Tooltip("Chance two lots one above the other (along a column) are one big lot, the street between them built over, for the plans that want one (BuildingPlan › Large Lot). 0 = never")]
        [SerializeField, Range(0f, 1f)] private float _mergeChance;
        [Tooltip("Most tiles deep a merged lot is; a pair that would be deeper stays two lots")]
        [SerializeField, Min(8)] private int _mergedMost = 16;
        [Tooltip("What hangs the signs of the buildings whose plans have one (BuildingPlan › Front Sign): a route feature whose piece takes the building's sign. Their fronts are then left out of Features. Empty = no signs of their own")]
        [SerializeField] private WorldFeature _signs;
        [Tooltip("What furnishes the streets and plazas (benches, lamp posts, parked carts). Empty = bare streets")]
        [SerializeField] private RoomFunction _streetFunction;
        [Tooltip("What stands on the town's empty lots (Gap), alleys (Alley), streets (Lane) and along its buildings' fronts (Frontage). Empty = they are left bare")]
        [SerializeField] private FeatureSet _features;

        public override void Apply(RoomStructure structure, RandomStream random) => Build(structure, random, null);

        public bool CanHost => true;

        public void Apply(RoomStructure structure, RandomStream random, HostedPlace place) => Build(structure, random, place);

        private void Build(RoomStructure structure, RandomStream random, HostedPlace? place)
        {
            RectInt bounds = structure.Footprint.Bounds;
            List<(int start, int size)> columns = Spans(bounds.xMin + _margin, bounds.xMax - _margin, random, out (int, int)? columnLeft);
            List<(int start, int size)> rows    = Spans(bounds.yMin + _margin, bounds.yMax - _margin, random, out (int, int)? rowLeft);

            var built = new List<RectInt>();
            var empty = new List<RectInt>();
            // Each building's lot and the side its front door is on.
            var fronts = new List<(RectInt lot, Vector2Int front, BuildingPlan plan)>();
            Vector2Int hostFront = default;
            BuildingPlan hostPlan = null;
            RectInt? hosted = place.HasValue ? TryHost(structure, Lots(columns, rows), place.Value, random, out hostFront, out hostPlan) : null;
            if (hosted.HasValue)
            {
                built.Add(hosted.Value);
                fronts.Add((hosted.Value, hostFront, hostPlan));
            }
            Dictionary<(int column, int row), RectInt> merged = MergeLots(columns, rows, hosted, random.Fork("merge"));
            for (int c = 0; c < columns.Count; c++)
                for (int r = 0; r < rows.Count; r++)
                {
                    // The second half of a merged lot is part of the first's.
                    if (merged.ContainsKey((c, r - 1))) continue;
                    bool large = merged.TryGetValue((c, r), out RectInt lot);
                    if (!large) lot = new RectInt(columns[c].start, rows[r].start, columns[c].size, rows[r].size);
                    if (hosted.HasValue && lot.Equals(hosted.Value)) continue;
                    bool leftOpen = random.Chance(_emptyLotChance);
                    if (!IsClear(structure, lot)) continue;
                    if (!leftOpen && TryBuild(structure, lot, random, place?.Function, large, out Vector2Int front, out BuildingPlan plan))
                    {
                        built.Add(lot);
                        fronts.Add((lot, front, plan));
                    }
                    else empty.Add(lot);
                }

            if (_streetFunction != null && TryFirstStreet(structure, built, out Vector2Int street))
                structure.AddSpace(street, _streetFunction, "Street");

            if (_features == null) return;
            // The ground past the last lots, too narrow for a lot of its own, is open ground the
            // features may use too (a graveyard, an overgrown lot), across a street from the lots
            // as every lot is: without it a strip as wide as a street and a lot together runs bare
            // along the walls. It draws nothing, so the buildings stand as they did.
            AddLeftover(structure, columns, rows, columnLeft, rowLeft, empty);
            List<WorldSite> sites = Sites(structure, columns, rows, empty, built, fronts, merged);
            HangSigns(sites, random.Fork("signs"));
            _features.BuildOn(sites, random.Fork("features"));
        }

        // Puts the strips past the last lot column and row (`columnLeft`, `rowLeft`) on the span
        // lists, so the streets in front of them are ways like any other, and their pieces
        // beside each lot (and in the corner) on the empty lots where they are clear.
        private static void AddLeftover(RoomStructure structure, List<(int start, int size)> columns, List<(int start, int size)> rows,
                                        (int, int)? columnLeft, (int, int)? rowLeft, List<RectInt> empty)
        {
            int lotColumns = columns.Count, lotRows = rows.Count;
            if (columnLeft.HasValue) columns.Add(columnLeft.Value);
            if (rowLeft.HasValue) rows.Add(rowLeft.Value);
            for (int c = 0; c < columns.Count; c++)
                for (int r = 0; r < rows.Count; r++)
                {
                    if (c < lotColumns && r < lotRows) continue;
                    var strip = new RectInt(columns[c].start, rows[r].start, columns[c].size, rows[r].size);
                    if (IsClear(structure, strip)) empty.Add(strip);
                }
        }

        // The town's ground as sites: its empty lots, then every stretch of alley, then of street,
        // between two lots, then each building's front. A way through is its own site with no
        // buildings of its own to keep clear of (it runs between them), and its path runs down its
        // middle; a front's path runs along the building's front wall, a tile out from it.
        private List<WorldSite> Sites(RoomStructure structure, List<(int start, int size)> columns, List<(int start, int size)> rows,
                                      List<RectInt> empty, List<RectInt> built, List<(RectInt lot, Vector2Int front, BuildingPlan plan)> fronts,
                                      Dictionary<(int column, int row), RectInt> merged)
        {
            Vector2 wayIn = WorldSite.WayInto(structure);
            var sites = new List<WorldSite>();
            foreach (RectInt lot in empty) sites.Add(WorldSite.Area(structure, SiteSlot.Gap, lot, wayIn, built));

            var ways = new List<(SiteSlot slot, RectInt area, Vector2Int along)>();
            for (int i = 0; i + 1 < columns.Count; i++)
            {
                int x = columns[i].start + columns[i].size, across = columns[i + 1].start - x;
                foreach ((int y, int depth) in rows) ways.Add((WayKind(across), new RectInt(x, y, across, depth), Vector2Int.up));
            }
            for (int i = 0; i + 1 < rows.Count; i++)
            {
                int y = rows[i].start + rows[i].size, across = rows[i + 1].start - y;
                for (int c = 0; c < columns.Count; c++)
                    // The street a merged lot's building stands over is no way through.
                    if (!merged.ContainsKey((c, i))) ways.Add((WayKind(across), new RectInt(columns[c].start, y, columns[c].size, across), Vector2Int.right));
            }
            foreach (SiteSlot slot in new[] { SiteSlot.Alley, SiteSlot.Lane })
                foreach ((SiteSlot kind, RectInt area, Vector2Int along) in ways)
                    if (kind == slot) sites.Add(WorldSite.Area(structure, slot, area, wayIn, new List<RectInt>(), MiddleLine(area, along)));
            foreach ((RectInt lot, Vector2Int front, BuildingPlan plan) in fronts)
                if (WorldSite.Front(structure, lot, front, built, plan != null ? plan.FrontSign : null) is WorldSite site) sites.Add(site);
            return sites;
        }

        // A gap between two lots is an alley when it is an alley's width and that differs from a street's.
        private SiteSlot WayKind(int across) => _alleyTiles > 0 && _alleyTiles != _streetTiles && across == _alleyTiles ? SiteSlot.Alley : SiteSlot.Lane;

        // The tiles down the middle of a stretch of way, from one end to the other.
        private static List<Vector2Int> MiddleLine(RectInt area, Vector2Int along)
        {
            var line = new List<Vector2Int>();
            int length = along.x != 0 ? area.width : area.height;
            Vector2Int start = along.x != 0 ? new Vector2Int(area.xMin, area.yMin + area.height / 2) : new Vector2Int(area.xMin + area.width / 2, area.yMin);
            for (int i = 0; i < length; i++) line.Add(start + along * i);
            return line;
        }

        // Lots along one axis: spans of the lot size with a street (or an alley) between each,
        // starting and ending a margin in. Without alleys no draw is made for them, so a town
        // without alleys lays out exactly as it always did. `leftover`: the ground past the last
        // lot's street when it is at least a street wide, else null.
        private List<(int start, int size)> Spans(int from, int to, RandomStream random, out (int, int)? leftover)
        {
            var spans = new List<(int, int)>();
            int least = Mathf.Max(BuildingPlan.MinRoomTiles * 2, _lotSize.Min);
            int at = from;
            while (to - at >= least)
            {
                int remaining = to - at;
                int size = Mathf.Clamp(_lotSize.Evaluate(random), least, remaining);
                int gap = _alleyTiles > 0 && random.Chance(_alleyChance) ? _alleyTiles : _streetTiles;
                // What is left after this lot is too little for another: the lot takes it if that
                // keeps it within the lot size, otherwise it is left over.
                if (remaining - size - gap < least && remaining <= Mathf.Max(_lotSize.Max, least)) size = remaining;
                spans.Add((at, size));
                at += size + gap;
            }
            leftover = spans.Count > 0 && to - at >= _streetTiles ? (at, to - at) : null;
            return spans;
        }

        // Pairs of lots that are one big lot, with the street between them built over: a hospital, a
        // school or a hotel that wants more than one lot's length. Keyed by the first lot's column and
        // row, the second being the row after; only along a column, only where the whole stays within
        // Merged Most tiles, and only when a plan on the lot list wants a large lot. Never the room's
        // hosted lot. Drawn from a stream of its own, so with Merge Chance 0 nothing else moves.
        private Dictionary<(int column, int row), RectInt> MergeLots(List<(int start, int size)> columns, List<(int start, int size)> rows,
                                                                    RectInt? hosted, RandomStream random)
        {
            var merged = new Dictionary<(int column, int row), RectInt>();
            if (_mergeChance <= 0f || !HasLargePlan()) return merged;

            for (int c = 0; c < columns.Count; c++)
                for (int r = 0; r + 1 < rows.Count; r++)
                {
                    if (merged.ContainsKey((c, r - 1)) || !random.Chance(_mergeChance)) continue;

                    int depth = rows[r + 1].start + rows[r + 1].size - rows[r].start;
                    var big = new RectInt(columns[c].start, rows[r].start, columns[c].size, depth);
                    var first = new RectInt(columns[c].start, rows[r].start, columns[c].size, rows[r].size);
                    var second = new RectInt(columns[c].start, rows[r + 1].start, columns[c].size, rows[r + 1].size);
                    if (depth > _mergedMost || (hosted.HasValue && (hosted.Value.Equals(first) || hosted.Value.Equals(second)))) continue;
                    merged[(c, r)] = big;
                }
            return merged;
        }

        private bool HasLargePlan()
        {
            foreach (TownLot lot in _lots)
                if (lot != null && lot.Plan != null && lot.Weight > 0f && lot.Plan.LargeLot) return true;
            return false;
        }

        private static List<RectInt> Lots(List<(int start, int size)> columns, List<(int start, int size)> rows)
        {
            var lots = new List<RectInt>();
            foreach ((int x, int width) in columns)
                foreach ((int y, int depth) in rows)
                    lots.Add(new RectInt(x, y, width, depth));
            return lots;
        }

        // The room's place in a building of its own on the clear lot nearest the room's middle: the
        // place's own building where a plan on the lot list hosts it (BuildingPlan.Hosts) and fits
        // a lot, else a building of one room. The lot it took, or null when no lot could hold it.
        // A place no plan hosts draws exactly as before.
        private RectInt? TryHost(RoomStructure structure, List<RectInt> lots, HostedPlace place, RandomStream random, out Vector2Int built, out BuildingPlan plan)
        {
            built = default;
            plan = null;
            Vector2 middle = structure.Footprint.Bounds.center;
            lots.Sort((a, b) => (a.center - middle).sqrMagnitude.CompareTo((b.center - middle).sqrMagnitude));
            lots.RemoveAll(lot => !IsClear(structure, lot));
            var fronts = new List<Vector2Int>(GridNeighbours.Four);

            if (HasOwnPlan(place.Function))
                foreach (RectInt lot in lots)
                {
                    BuildingPlan own = PickPlan(lot, random, place.Function);
                    if (own != null && TryOwnBuilding(structure, lot, own, place, fronts, random, out built))
                    {
                        plan = own;
                        return lot;
                    }
                }

            foreach (RectInt lot in lots)
            {
                random.Shuffle(fronts);
                foreach (Vector2Int front in fronts)
                {
                    BuildingBlueprint blueprint = BuildingLayoutPlanner.OneRoom(lot, front, place.Function, place.Layout);
                    if (blueprint == null || !structure.Contains(blueprint.FrontDoor.B)) continue;
                    if (!BuildingBlueprintWriter.Write(structure, blueprint, shell: true, keepRoutesOpen: false, storeyHeight: _storeyHeight)) continue;
                    built = front;
                    return lot;
                }
            }
            return null;
        }

        private static bool TryOwnBuilding(RoomStructure structure, RectInt lot, BuildingPlan plan, HostedPlace place,
                                           List<Vector2Int> fronts, RandomStream random, out Vector2Int built)
        {
            built = default;
            var planner = new BuildingLayoutPlanner(plan);
            random.Shuffle(fronts);
            foreach (Vector2Int front in fronts)
            {
                BuildingBlueprint blueprint = planner.Plan(lot, front, random, rearDoor: true);
                if (blueprint == null || !structure.Contains(blueprint.FrontDoor.B)) continue;
                if (!BuildingHosting.TryHostInOwnBuilding(blueprint, place, plan.DisplayName)) continue;
                if (!BuildingBlueprintWriter.Write(structure, blueprint, shell: true, keepRoutesOpen: false, storeyHeight: _storeyHeight)) continue;
                built = front;
                return true;
            }
            return false;
        }

        private bool HasOwnPlan(RoomFunction place)
        {
            foreach (TownLot lot in _lots)
                if (lot != null && lot.Plan != null && lot.Weight > 0f && lot.Plan.Hosts(place)) return true;
            return false;
        }

        private static bool IsClear(RoomStructure structure, RectInt lot)
        {
            foreach (Vector2Int tile in lot.allPositionsWithin)
                if (!structure.Contains(tile) || structure.Has(tile, KeepOut)) return false;
            return true;
        }

        // A building from the lot list, its front door on a side that opens onto the street
        // (`built`: that side). Never the building of the room's own place (`hostedPlace`): the
        // place has one building, its own.
        private bool TryBuild(RoomStructure structure, RectInt lot, RandomStream random, RoomFunction hostedPlace, bool largeOnly,
                              out Vector2Int built, out BuildingPlan plan)
        {
            built = default;
            plan = PickPlan(lot, random, except: hostedPlace, largeOnly: largeOnly);
            if (plan == null) return false;

            var planner = new BuildingLayoutPlanner(plan);
            var fronts = new List<Vector2Int>(GridNeighbours.Four);
            random.Shuffle(fronts);
            foreach (Vector2Int front in fronts)
            {
                BuildingBlueprint blueprint = planner.Plan(lot, front, random, rearDoor: true);
                if (blueprint == null || !structure.Contains(blueprint.FrontDoor.B)) continue;
                if (!BuildingBlueprintWriter.Write(structure, blueprint, shell: true, keepRoutesOpen: false, storeyHeight: _storeyHeight)) continue;
                built = front;
                return true;
            }
            return false;
        }

        // A plan by weight among those that fit the lot (and host `place`, when one is given; never
        // one that hosts `except`).
        private BuildingPlan PickPlan(RectInt lot, RandomStream random, RoomFunction place = null, RoomFunction except = null, bool largeOnly = false)
        {
            var fitting = new List<TownLot>();
            foreach (TownLot candidate in _lots)
                if (candidate != null && candidate.Plan != null && candidate.Weight > 0f
                    && (place == null || candidate.Plan.Hosts(place))
                    && (except == null || !candidate.Plan.Hosts(except))
                    && (!largeOnly || candidate.Plan.LargeLot)
                    && (candidate.Plan.Fits(lot.height, lot.width) || candidate.Plan.Fits(lot.width, lot.height)))
                    fitting.Add(candidate);
            return fitting.Count > 0 ? random.PickWeighted(fitting, l => l.Weight).Plan : null;
        }

        // The building's own sign on each front that has one, before the world's features take the rest.
        private void HangSigns(List<WorldSite> sites, RandomStream random)
        {
            if (_signs == null) return;

            for (int i = sites.Count - 1; i >= 0; i--)
                if (sites[i].Sign != null && sites[i].TryBuild(_signs, null, random)) sites.RemoveAt(i);
        }

        private static bool TryFirstStreet(RoomStructure structure, List<RectInt> built, out Vector2Int street)
        {
            foreach (Vector2Int tile in structure.Footprint.Tiles)
            {
                if (built.Exists(lot => lot.Contains(tile))) continue;
                street = tile;
                return true;
            }
            street = default;
            return false;
        }
    }
}
