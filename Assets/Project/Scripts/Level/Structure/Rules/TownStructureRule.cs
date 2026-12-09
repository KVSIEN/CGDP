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
    [CreateAssetMenu(fileName = "TownStructureRule", menuName = "CGD/Level/Structure/Town")]
    public class TownStructureRule : RoomStructureRule, IPlaceHost
    {
        private const RoomTileTags KeepOut = RoomTileTags.NearDoor | RoomTileTags.Centre | RoomTileTags.Structure;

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
        [Tooltip("What furnishes the streets and plazas (benches, lamp posts, parked carts). Empty = bare streets")]
        [SerializeField] private RoomFunction _streetFunction;

        public override void Apply(RoomStructure structure, RandomStream random) => Build(structure, random, null);

        public void Apply(RoomStructure structure, RandomStream random, HostedPlace place) => Build(structure, random, place);

        private void Build(RoomStructure structure, RandomStream random, HostedPlace? place)
        {
            RectInt bounds = structure.Footprint.Bounds;
            List<(int start, int size)> columns = Spans(bounds.xMin + _margin, bounds.xMax - _margin, random);
            List<(int start, int size)> rows    = Spans(bounds.yMin + _margin, bounds.yMax - _margin, random);

            var built = new List<RectInt>();
            RectInt? hosted = place.HasValue ? TryHost(structure, Lots(columns, rows), place.Value, random) : null;
            if (hosted.HasValue) built.Add(hosted.Value);
            foreach ((int x, int width) in columns)
                foreach ((int y, int depth) in rows)
                {
                    var lot = new RectInt(x, y, width, depth);
                    if (hosted.HasValue && lot.Equals(hosted.Value)) continue;
                    if (random.Chance(_emptyLotChance) || !IsClear(structure, lot)) continue;
                    if (TryBuild(structure, lot, random)) built.Add(lot);
                }

            if (_streetFunction != null && TryFirstStreet(structure, built, out Vector2Int street))
                structure.AddSpace(street, _streetFunction, "Street");
        }

        // Lots along one axis: spans of the lot size with a street (or an alley) between each,
        // starting and ending a margin in. Without alleys no draw is made for them, so a town
        // without alleys lays out exactly as it always did.
        private List<(int start, int size)> Spans(int from, int to, RandomStream random)
        {
            var spans = new List<(int, int)>();
            int least = Mathf.Max(BuildingPlan.MinRoomTiles * 2, _lotSize.Min);
            for (int at = from; to - at >= least;)
            {
                int remaining = to - at;
                int size = Mathf.Clamp(_lotSize.Evaluate(random), least, remaining);
                int gap = _alleyTiles > 0 && random.Chance(_alleyChance) ? _alleyTiles : _streetTiles;
                // What is left after this lot is too little for another: the lot takes it if that
                // keeps it within the lot size, otherwise it stays open ground.
                if (remaining - size - gap < least && remaining <= Mathf.Max(_lotSize.Max, least)) size = remaining;
                spans.Add((at, size));
                at += size + gap;
            }
            return spans;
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
        private RectInt? TryHost(RoomStructure structure, List<RectInt> lots, HostedPlace place, RandomStream random)
        {
            Vector2 middle = structure.Footprint.Bounds.center;
            lots.Sort((a, b) => (a.center - middle).sqrMagnitude.CompareTo((b.center - middle).sqrMagnitude));
            lots.RemoveAll(lot => !IsClear(structure, lot));
            var fronts = new List<Vector2Int>(GridNeighbours.Four);

            if (HasOwnPlan(place.Function))
                foreach (RectInt lot in lots)
                {
                    BuildingPlan plan = PickPlan(lot, random, place.Function);
                    if (plan != null && TryOwnBuilding(structure, lot, plan, place, fronts, random)) return lot;
                }

            foreach (RectInt lot in lots)
            {
                random.Shuffle(fronts);
                foreach (Vector2Int front in fronts)
                {
                    BuildingBlueprint blueprint = BuildingLayoutPlanner.OneRoom(lot, front, place.Function, place.Layout);
                    if (blueprint == null || !structure.Contains(blueprint.FrontDoor.B)) continue;
                    if (BuildingBlueprintWriter.Write(structure, blueprint, shell: true, keepRoutesOpen: false)) return lot;
                }
            }
            return null;
        }

        private static bool TryOwnBuilding(RoomStructure structure, RectInt lot, BuildingPlan plan, HostedPlace place,
                                           List<Vector2Int> fronts, RandomStream random)
        {
            var planner = new BuildingLayoutPlanner(plan);
            random.Shuffle(fronts);
            foreach (Vector2Int front in fronts)
            {
                BuildingBlueprint blueprint = planner.Plan(lot, front, random);
                if (blueprint == null || !structure.Contains(blueprint.FrontDoor.B)) continue;
                if (!BuildingHosting.TryHostInOwnBuilding(blueprint, place, plan.DisplayName)) continue;
                if (BuildingBlueprintWriter.Write(structure, blueprint, shell: true, keepRoutesOpen: false)) return true;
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

        // A building from the lot list, its front door on a side that opens onto the street.
        private bool TryBuild(RoomStructure structure, RectInt lot, RandomStream random)
        {
            BuildingPlan plan = PickPlan(lot, random);
            if (plan == null) return false;

            var planner = new BuildingLayoutPlanner(plan);
            var fronts = new List<Vector2Int>(GridNeighbours.Four);
            random.Shuffle(fronts);
            foreach (Vector2Int front in fronts)
            {
                BuildingBlueprint blueprint = planner.Plan(lot, front, random);
                if (blueprint == null || !structure.Contains(blueprint.FrontDoor.B)) continue;
                if (BuildingBlueprintWriter.Write(structure, blueprint, shell: true, keepRoutesOpen: false)) return true;
            }
            return false;
        }

        // A plan by weight among those that fit the lot (and host `place`, when one is given).
        private BuildingPlan PickPlan(RectInt lot, RandomStream random, RoomFunction place = null)
        {
            var fitting = new List<TownLot>();
            foreach (TownLot candidate in _lots)
                if (candidate != null && candidate.Plan != null && candidate.Weight > 0f
                    && (place == null || candidate.Plan.Hosts(place))
                    && (candidate.Plan.Fits(lot.height, lot.width) || candidate.Plan.Fits(lot.width, lot.height)))
                    fitting.Add(candidate);
            return fitting.Count > 0 ? random.PickWeighted(fitting, l => l.Weight).Plan : null;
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
