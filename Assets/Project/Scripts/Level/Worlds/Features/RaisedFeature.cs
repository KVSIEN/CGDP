using System.Collections.Generic;
using CGD.Core;
using UnityEngine;

namespace CGD.Level
{
    // A tower: a square top raised a storey or more over the ground (BIO's watchtower, a castle's
    // corner towers), its edge guarded by a parapet (low cover up there), climbed by one long
    // flight from the side facing the site's centre (in a compound, the yard; on its own, the
    // way in) and, where one fits, a ladder up another side: high ground with two ways up and
    // a long drop, never the only way anywhere. It stands nearest its site's centre where the
    // ground is flat and clear for the tower and its stairs, on the room's own floor level
    // (raised floor stands on that: RoomStructure.TryAddElevations).
    [CreateAssetMenu(fileName = "RaisedFeature", menuName = "CGD/Level/Worlds/Features/Raised")]
    public class RaisedFeature : WorldFeature
    {
        [Tooltip("Tiles across its top")]
        [SerializeField] private Vector2Int _size = new(2, 2);
        [Tooltip("Levels (a metre each) its top stands over the ground, a step each on its flight; at least 2, too high to mantle")]
        [SerializeField] private IntRange _rise = new(3, 3);
        [Tooltip("What stands round the top's edge: a parapet (HalfWall, low cover) or a railing")]
        [SerializeField] private LedgeGuard _guard = LedgeGuard.HalfWall;
        [Tooltip("Also a ladder up another side, where its foot is on the site")]
        [SerializeField] private bool _ladder = true;

        public override bool TryBuild(WorldSite site, HostedPlace? place, RandomStream random)
        {
            RoomStructure structure = site.Structure;
            int rise = Mathf.Max(LedgeLadder.LeastRise, _rise.Evaluate(random));
            if (!structure.AllowsFloor(rise)) return false;

            foreach (RectInt top in site.SpotsFor(_size))
            {
                if (structure.LevelOf(top.min) != 0 || !site.IsFlatAndClear(top)) continue;
                Vector2 toward = top.Contains(site.Centre) ? site.WayIn : site.Centre + Vector2.one * 0.5f;
                foreach (Vector2Int side in SiteBuilding.FrontsToward(top, toward))
                {
                    var stairs = new StairFlight(SiteOutline.Middle(top, side) + side * rise, -side, rise: rise);
                    RectInt flight = Covering(stairs.Foot, stairs.Head + side);
                    if (!Inside(site.Bounds, flight) || !site.IsFlatAndClear(flight)) continue;

                    var tiles = new List<Vector2Int>();
                    foreach (Vector2Int tile in top.allPositionsWithin) tiles.Add(tile);
                    if (!structure.TryAddElevation(new ElevatedArea(ElevationKind.Island, rise, tiles, new[] { stairs }, LedgeGuards.All(_guard)))) continue;

                    if (_ladder) TryLadder(site, top, side, rise);
                    site.AddBuilt(top);
                    site.AddBuilt(flight);
                    return true;
                }
            }
            return false;
        }

        // A ladder up the middle of a side other than the stairs', the far side first, its foot on the site.
        private static void TryLadder(WorldSite site, RectInt top, Vector2Int stairs, int level)
        {
            foreach (Vector2Int side in SiteBuilding.FrontsToward(top, top.center - (Vector2)stairs * top.width))
            {
                if (side == stairs) continue;
                Vector2Int onTop = SiteOutline.Middle(top, side);
                if (site.Bounds.Contains(onTop + side) && site.Structure.TryAddLedgeLadder(new LedgeLadder(onTop + side, onTop, level))) return;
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
