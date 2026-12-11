using System.Collections.Generic;
using CGD.Core;
using UnityEngine;

namespace CGD.Level
{
    // Raised floor on a site: an island a level or more over the ground, its edge guarded (a
    // parapet is low cover up there, a railing none), climbed by stairs and, where it stands too
    // high to mantle, a ladder up another side where one fits. High ground with more than one way
    // up, never the only way anywhere. Built as:
    //   - a tower (BIO's watchtower, a castle's corner towers, VOID's water tower): one long flight
    //     from the side facing the site's centre (in a compound, the yard; on its own, the way in);
    //   - a platform (TECH's transit platform): a flight at each end, a walk across;
    //   - a tower core (TECH's): a solid block the room's full height behind the top, or beside
    //     it where there is no room behind (Core);
    //   - a dais with something standing on it (TECH's pagoda): a piece on the top's middle (On Top).
    // It stands nearest its site's centre where the ground is flat and clear for the top, its
    // stairs and its core, on the room's own floor level (raised floor stands on that:
    // RoomStructure.TryAddElevations).
    [CreateAssetMenu(fileName = "RaisedFeature", menuName = "CGD/Level/Worlds/Features/Raised")]
    public class RaisedFeature : WorldFeature
    {
        [Tooltip("Tiles across its top")]
        [SerializeField] private Vector2Int _size = new(2, 2);
        [Tooltip("Levels (a metre each) its top stands over the ground, a step each on its flights. 1 is mantled where unguarded; 2 or more is too high to")]
        [SerializeField] private IntRange _rise = new(3, 3);
        [Tooltip("What stands round the top's edge: a parapet (HalfWall, low cover) or a railing")]
        [SerializeField] private LedgeGuard _guard = LedgeGuard.HalfWall;
        [Tooltip("Toward: one flight up the side facing the site's centre. Both Ends: a flight up each end of its longer side, a walk across")]
        [SerializeField] private RaisedFlights _flights = RaisedFlights.Toward;
        [Tooltip("Also a ladder up another side, where its foot is on the site and the top is too high to mantle (2 levels or more)")]
        [SerializeField] private bool _ladder = true;

        [Header("Core")]
        [Tooltip("Tiles deep of solid block, the room's full height, along a side of the top without stairs (behind it where it fits, else beside): a tower core. 0 = none")]
        [SerializeField, Min(0)] private int _core;
        [Tooltip("Its look (a 1 m column prefab stretched to the block). Empty = a plain box")]
        [SerializeField] private GameObject _corePrefab;
        [Tooltip("Metres across each tile of block (a tile is 3 m)")]
        [SerializeField, Min(0.5f)] private float _coreWidth = 3f;

        [Header("On top")]
        [Tooltip("What stands on the top's middle (a pagoda's tiered roof, a timetable sign). Empty = nothing")]
        [SerializeField] private GameObject _onTop;
        [Tooltip("Metres tall it stands over the top, for sight over it and cover behind it")]
        [SerializeField, Min(0f)] private float _onTopHeight = 2f;

        public override bool TryBuild(WorldSite site, HostedPlace? place, RandomStream random)
        {
            int rise = Mathf.Max(1, _rise.Evaluate(random));
            if (!site.Structure.AllowsFloor(rise)) return false;

            foreach (RectInt top in site.SpotsFor(_size))
            {
                if (site.Structure.LevelOf(top.min) != 0 || !site.IsFlatAndClear(top)) continue;
                Vector2 toward = top.Contains(site.Centre) ? site.WayIn : site.Centre + Vector2.one * 0.5f;
                foreach (Vector2Int[] sides in FlightSides(top, toward))
                    if (TryRaise(site, top, sides, toward, rise)) return true;
            }
            return false;
        }

        // The sides its flights may climb, each choice tried in turn: one side, the one facing
        // `toward` first; or both ends, along its longer side (a square top: the way toward `toward` first).
        private IEnumerable<Vector2Int[]> FlightSides(RectInt top, Vector2 toward)
        {
            if (_flights == RaisedFlights.Toward)
            {
                foreach (Vector2Int side in SiteBuilding.FrontsToward(top, toward)) yield return new[] { side };
                yield break;
            }

            Vector2 way = toward - top.center;
            bool alongX = top.width != top.height ? top.width > top.height : Mathf.Abs(way.x) >= Mathf.Abs(way.y);
            yield return alongX ? new[] { Vector2Int.left, Vector2Int.right } : new[] { Vector2Int.down, Vector2Int.up };
            if (top.width == top.height) yield return alongX ? new[] { Vector2Int.down, Vector2Int.up } : new[] { Vector2Int.left, Vector2Int.right };
        }

        // The top with a flight up each of `sides`, its core behind it, then a ladder and the
        // piece on top where they fit. Nothing is left standing when the top or a flight can't.
        private bool TryRaise(WorldSite site, RectInt top, Vector2Int[] sides, Vector2 toward, int rise)
        {
            RoomStructure structure = site.Structure;
            var stairs = new List<StairFlight>(sides.Length);
            var flights = new List<RectInt>(sides.Length);
            foreach (Vector2Int side in sides)
            {
                var flight = new StairFlight(SiteOutline.Middle(top, side) + side * rise, -side, rise: rise);
                RectInt ground = Covering(flight.Foot, flight.Head + side);
                if (!Inside(site.Bounds, ground) || !site.IsFlatAndClear(ground)) return false;
                stairs.Add(flight);
                flights.Add(ground);
            }

            var core = new List<Vector2Int>();
            RectInt coreGround = default;
            if (_core > 0)
            {
                if (!TryCoreGround(site, top, sides, toward, out coreGround)) return false;
                foreach (Vector2Int tile in coreGround.allPositionsWithin) core.Add(tile);
                if (!structure.TryAddBlocks(core, _coreWidth, _corePrefab)) return false;
            }

            var tiles = new List<Vector2Int>();
            foreach (Vector2Int tile in top.allPositionsWithin) tiles.Add(tile);
            if (!structure.TryAddElevation(new ElevatedArea(ElevationKind.Island, rise, tiles, stairs, LedgeGuards.All(_guard))))
            {
                if (core.Count > 0) structure.RemoveBlocks(core);
                return false;
            }

            if (_ladder && rise >= LedgeLadder.LeastRise) TryLadder(site, top, sides, rise);
            if (_onTop != null) TryOnTop(structure, top, sides[0]);
            site.AddBuilt(top);
            foreach (RectInt ground in flights) site.AddBuilt(ground);
            if (core.Count > 0) site.AddBuilt(coreGround);
            return true;
        }

        // The core's ground: along a side of the top without a flight, as long as that side and
        // Core tiles deep, on the site and flat and clear; behind the top (away from `toward`)
        // where it fits, else beside it.
        private bool TryCoreGround(WorldSite site, RectInt top, Vector2Int[] sides, Vector2 toward, out RectInt ground)
        {
            foreach (Vector2Int side in SiteBuilding.FrontsToward(top, top.center * 2f - toward))
            {
                if (System.Array.IndexOf(sides, side) >= 0) continue;
                ground = side == Vector2Int.right ? new RectInt(top.xMax, top.y, _core, top.height)
                       : side == Vector2Int.left  ? new RectInt(top.xMin - _core, top.y, _core, top.height)
                       : side == Vector2Int.up    ? new RectInt(top.x, top.yMax, top.width, _core)
                       : new RectInt(top.x, top.yMin - _core, top.width, _core);
                if (Inside(site.Bounds, ground) && site.IsFlatAndClear(ground)) return true;
            }
            ground = default;
            return false;
        }

        // A ladder up the middle of a side without a flight, the side across from the first
        // flight first, its foot on the site.
        private static void TryLadder(WorldSite site, RectInt top, Vector2Int[] sides, int level)
        {
            foreach (Vector2Int side in SiteBuilding.FrontsToward(top, top.center - (Vector2)sides[0] * top.width))
            {
                if (System.Array.IndexOf(sides, side) >= 0) continue;
                Vector2Int onTop = SiteOutline.Middle(top, side);
                if (site.Bounds.Contains(onTop + side) && site.Structure.TryAddLedgeLadder(new LedgeLadder(onTop + side, onTop, level))) return;
            }
        }

        // The piece on the free tile of the top nearest its middle (not a flight's or ladder's
        // landing), facing the first flight, where the top stays walkable round it.
        private void TryOnTop(RoomStructure structure, RectInt top, Vector2Int facing)
        {
            var tiles = new List<Vector2Int>();
            foreach (Vector2Int tile in top.allPositionsWithin) tiles.Add(tile);
            Vector2Int middle = SiteOutline.Middle(top, Vector2Int.zero);
            tiles.Sort((a, b) => (a - middle).sqrMagnitude.CompareTo((b - middle).sqrMagnitude));
            foreach (Vector2Int tile in tiles)
            {
                if (!structure.IsFree(tile) || !structure.TryClaim(new[] { tile }, RoomTileTags.Prop)) continue;
                structure.StandFixture(tile, facing, _onTop, _onTopHeight);
                return;
            }
        }

        private static RectInt Covering(Vector2Int a, Vector2Int b)
        {
            Vector2Int min = Vector2Int.Min(a, b), max = Vector2Int.Max(a, b);
            return new RectInt(min, max - min + Vector2Int.one);
        }

        private static bool Inside(RectInt bounds, RectInt rect) =>
            rect.xMin >= bounds.xMin && rect.yMin >= bounds.yMin && rect.xMax <= bounds.xMax && rect.yMax <= bounds.yMax;
    }
}
