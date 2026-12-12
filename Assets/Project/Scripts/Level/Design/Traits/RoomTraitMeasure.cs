using System.Collections.Generic;
using CGD.Algorithms;
using UnityEngine;
using CGD.Combat;
using CGD.Stealth;

namespace CGD.Level
{
    // Scores a furnished room on each RoomTrait, from its floor alone:
    //   - Concealment: the share of walkable floor under concealment (props with a ConcealmentZone)
    //   - Cover: the share of walkable floor with hard cover right beside it (RoomCover: an inner
    //     wall full or half height, a pillar, solid furniture, the face of raised floor), so
    //     walls and half walls are one trait: somewhere to fight from
    //   - Hazards: the share of walkable floor under a hazard (props with a RoomHazard: ice,
    //     traps, curses)
    // Each share is turned into units on the trait's own scale (FullShareOf), and the room's mix of
    // them read against the holding faction's priorities by the 60-30-10 rule (RoomTraitReading).
    //
    // It also reads how narrow the room is (the share of walkable floor at most NarrowTiles
    // across) and its longest lane of see-through floor, with whether cover stands beside it.
    // They set no level now, but the Room Lab warns of an open lane with nothing beside it, and
    // the sweeps chart both. With IsovistUse.Traits those two are read from what can be seen from
    // each tile in every direction (RoomVisibility) instead of along its row and column: narrow is
    // the share of floor that sees little (RoomSightReading.EnclosedShare), the lane the longest
    // line of sight at any angle.
    public static class RoomTraitMeasure
    {
        public const int   NarrowTiles          = 2;
        // One full unit of each trait, as a share of the walkable floor: what makes them comparable,
        // so a fight room can aim for a mix of them (RoomTraitReading). Set without a sweep: retune
        // them from one (Room Lab › Sweep) so each faction's rooms reach their mix.
        public const float ConcealmentFullShare = 0.1f;
        public const float CoverFullShare       = 0.5f;
        public const float HazardFullShare      = 0.1f;
        // Units of the three traits together a fight room aims for, whichever faction holds it:
        // the same amount for all, split 60-30-10 by its priorities. Within MixSlack times either
        // way of it counts as on target.
        public const float MixBudget = 1f;
        public const float MixSlack  = 2f;
        // Lanes set no level; posts take an overwatch lane at this length, and the sweeps chart them.
        public const int   LaneMediumTiles      = 6;
        public const int   LaneHighTiles        = 9;

        public static float FullShareOf(RoomTrait trait) => trait switch
        {
            RoomTrait.Concealment => ConcealmentFullShare,
            RoomTrait.Cover       => CoverFullShare,
            _                     => HazardFullShare,
        };

        private const RoomTileTags Solid = RoomTileTags.Structure | RoomTileTags.Prop;
        // Sightlines this close in length count as equally long.
        private const float SightlineTie = 1e-3f;

        private static readonly Dictionary<GameObject, bool> ConcealsCache = new();
        private static readonly Dictionary<GameObject, bool> HazardCache = new();

        public static RoomTraitReading Measure(RoomStructure structure, IReadOnlyList<PlannedProp> props, bool isovist = false) =>
            Measure(structure, props, new SightlineMap(structure), isovist ? new RoomVisibility(structure) : null);

        // With the sightlines (and, to read the room in every direction, the visibility) already
        // kept current for this structure (a prop planner's).
        internal static RoomTraitReading Measure(RoomStructure structure, IReadOnlyList<PlannedProp> props, SightlineMap sight,
                                                 RoomVisibility visibility = null)
        {
            if (visibility != null) return MeasureIsovist(structure, props, visibility);

            int walkable = 0, narrow = 0;
            foreach (Vector2Int tile in structure.Footprint.Tiles)
            {
                if (structure.Has(tile, Solid)) continue;
                walkable++;
                (int alongX, int alongY) = sight.Runs(tile);
                if (Mathf.Min(alongX, alongY) <= NarrowTiles) narrow++;
            }

            RectInt lane = LongestLane(structure, sight, out int length);
            float share = walkable > 0 ? 1f / walkable : 0f;
            return new RoomTraitReading(ConcealedFloor(structure, props).Count * share, narrow * share, length, lane, HasCoverBeside(structure, lane),
                                        CoveredFloor(structure) * share, HazardFloor(structure, props).Count * share);
        }

        private static RoomTraitReading MeasureIsovist(RoomStructure structure, IReadOnlyList<PlannedProp> props, RoomVisibility visibility)
        {
            int open = 0;
            foreach (Vector2Int tile in structure.Footprint.Tiles)
                if (visibility.Area(tile) > 0) open++;
            if (open == 0) return new RoomTraitReading(0f, 0f, 0, default, false);

            LongestSightline(structure, visibility, out Vector2Int from, out Vector2Int to, out float length);
            float enclosed = RoomSightReading.Of(structure, visibility).Enclosed;
            // A lane of n tiles runs n - 1 tiles from middle to middle, so a straight one reads as long as before.
            int tiles = Mathf.RoundToInt(length) + 1;
            return new RoomTraitReading(ConcealedFloor(structure, props).Count / (float)open, enclosed, tiles, SpanOf(from, to), HasCoverAlong(structure, from, to),
                                        CoveredFloor(structure) / (float)open, HazardFloor(structure, props).Count / (float)open);
        }

        // The longest line of sight in the room, and of equally long ones, one with cover beside it.
        private static void LongestSightline(RoomStructure structure, RoomVisibility visibility, out Vector2Int from, out Vector2Int to, out float length)
        {
            from = to = default;
            length = 0f;
            foreach (Vector2Int tile in structure.Footprint.Tiles)
                length = Mathf.Max(length, visibility.Reach(tile));
            if (length <= 0f) return;

            bool found = false;
            foreach (Vector2Int tile in structure.Footprint.Tiles)
            {
                if (visibility.Reach(tile) < length - SightlineTie) continue;

                visibility.Farthest(tile, out Vector2Int far);
                if (!found)
                {
                    from  = tile;
                    to    = far;
                    found = true;
                }
                if (!HasCoverAlong(structure, tile, far)) continue;
                from = tile;
                to   = far;
                return;
            }
        }

        private static RectInt SpanOf(Vector2Int a, Vector2Int b) =>
            new(Mathf.Min(a.x, b.x), Mathf.Min(a.y, b.y), Mathf.Abs(a.x - b.x) + 1, Mathf.Abs(a.y - b.y) + 1);

        // A pillar or piece of furniture right beside the line, away from its two ends (cover at the
        // very end of a line is where it stops, not somewhere to shoot down it from). Looks half a tile at a time.
        private static bool HasCoverAlong(RoomStructure structure, Vector2Int from, Vector2Int to)
        {
            Vector2 start = (Vector2)from + Vector2.one * 0.5f, end = (Vector2)to + Vector2.one * 0.5f;
            int samples = Mathf.CeilToInt((end - start).magnitude * 2f);
            Vector2Int previous = from;
            for (int i = 1; i < samples; i++)
            {
                Vector2 point = Vector2.Lerp(start, end, (float)i / samples);
                var tile = new Vector2Int(Mathf.FloorToInt(point.x), Mathf.FloorToInt(point.y));
                if (tile == previous || tile == from || tile == to) continue;

                previous = tile;
                foreach (Vector2Int side in GridNeighbours.Four)
                    if (RoomCover.Shelters(structure, tile, tile + side)) return true;
            }
            return false;
        }

        // Walkable tiles some concealment prop lies on (patches are decorations: they take no floor),
        // a furnished one or one the structure laid (a world feature's long grass).
        internal static HashSet<Vector2Int> ConcealedFloor(RoomStructure structure, IReadOnlyList<PlannedProp> props) =>
            FloorUnder(structure, props, Conceals);

        // Walkable tiles some hazard lies on (an ice patch or a trap is walked over: it takes no floor).
        internal static HashSet<Vector2Int> HazardFloor(RoomStructure structure, IReadOnlyList<PlannedProp> props) =>
            FloorUnder(structure, props, IsHazard);

        private static HashSet<Vector2Int> FloorUnder(RoomStructure structure, IReadOnlyList<PlannedProp> props, System.Func<GameObject, bool> counts)
        {
            var tiles = new HashSet<Vector2Int>();
            foreach (PlannedProp prop in props)
            {
                if (!counts(prop.Prefab)) continue;

                foreach (Vector2Int tile in prop.Tiles.allPositionsWithin)
                    if (structure.Contains(tile) && !structure.Has(tile, Solid)) tiles.Add(tile);
            }
            foreach (StructureFixture fixture in structure.Fixtures)
            {
                if (fixture.Prefab == null || !counts(fixture.Prefab)) continue;
                Vector2Int tile = Vector2Int.FloorToInt(fixture.Position);
                if (structure.Contains(tile) && !structure.Has(tile, Solid)) tiles.Add(tile);
            }
            return tiles;
        }

        // Walkable tiles with hard cover on at least one side (RoomCover).
        private static int CoveredFloor(RoomStructure structure)
        {
            int covered = 0;
            foreach (Vector2Int tile in structure.Footprint.Tiles)
            {
                if (structure.Has(tile, Solid)) continue;
                foreach (Vector2Int side in GridNeighbours.Four)
                {
                    if (!RoomCover.Shelters(structure, tile, tile + side)) continue;
                    covered++;
                    break;
                }
            }
            return covered;
        }

        // Whether a prop hides whoever stands in it. Asked many times for the same few prefabs
        // while a level is planned, so answered once per prefab while playing; in the editor
        // (Room Lab) prefabs are being changed, so it always looks.
        public static bool Conceals(GameObject prefab)
        {
            if (prefab == null) return false;
            if (!Application.isPlaying) return HasZone(prefab);

            if (!ConcealsCache.TryGetValue(prefab, out bool hides))
                ConcealsCache[prefab] = hides = HasZone(prefab);
            return hides;
        }

        private static bool HasZone(GameObject prefab) => prefab.GetComponentInChildren<ConcealmentZone>(true) != null;

        // Whether a prop is a hazard (a RoomHazard): cached while playing, as Conceals.
        public static bool IsHazard(GameObject prefab)
        {
            if (prefab == null) return false;
            if (!Application.isPlaying) return HasHazard(prefab);

            if (!HazardCache.TryGetValue(prefab, out bool hazard))
                HazardCache[prefab] = hazard = HasHazard(prefab);
            return hazard;
        }

        private static bool HasHazard(GameObject prefab) => prefab.GetComponentInChildren<RoomHazard>(true) != null;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            ConcealsCache.Clear();
            HazardCache.Clear();
        }

        // The longest unbroken row or column of see-through floor, as a strip of tiles — of
        // several as long, one with cover beside it.
        private static RectInt LongestLane(RoomStructure structure, SightlineMap sight, out int length)
        {
            length = 0;
            foreach (Vector2Int tile in structure.Footprint.Tiles)
                length = Mathf.Max(length, sight.LongestRun(tile));
            if (length == 0) return default;

            RectInt first = default;
            bool found = false;
            foreach (Vector2Int tile in structure.Footprint.Tiles)
            {
                (int x, int y) = sight.Runs(tile);
                for (int axis = 0; axis < 2; axis++)
                {
                    if ((axis == 0 ? x : y) != length) continue;
                    RectInt lane = LaneThrough(sight.Blocking, tile, axis == 0, length);
                    if (HasCoverBeside(structure, lane)) return lane;
                    if (!found) { first = lane; found = true; }
                }
            }
            return first;
        }

        private static RectInt LaneThrough(SightBlocking blocking, Vector2Int tile, bool alongX, int length)
        {
            Vector2Int step = alongX ? Vector2Int.right : Vector2Int.up;
            Vector2Int start = tile;
            while (!blocking.BlocksTile(start - step) && !blocking.BlocksEdge(start - step, start))
                start -= step;
            return alongX ? new RectInt(start, new Vector2Int(length, 1)) : new RectInt(start, new Vector2Int(1, length));
        }

        // A pillar or piece of furniture right beside the lane, away from its two ends (cover at
        // the very end of a lane is where it stops, not somewhere to shoot down it from).
        private static bool HasCoverBeside(RoomStructure structure, RectInt lane)
        {
            if (lane.width <= 0 || lane.height <= 0) return false;

            bool alongX = lane.height == 1;
            Vector2Int step = alongX ? Vector2Int.right : Vector2Int.up;
            Vector2Int side = alongX ? Vector2Int.up : Vector2Int.right;
            int length = alongX ? lane.width : lane.height;
            for (int i = 1; i < length - 1; i++)
            {
                Vector2Int tile = lane.min + step * i;
                if (RoomCover.Shelters(structure, tile, tile + side) || RoomCover.Shelters(structure, tile, tile - side)) return true;
            }
            return false;
        }
    }
}
