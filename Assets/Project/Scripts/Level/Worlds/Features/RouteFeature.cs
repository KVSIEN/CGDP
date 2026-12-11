using System;
using System.Collections.Generic;
using CGD.Core;
using UnityEngine;

namespace CGD.Level
{
    // Things standing along a way at a spacing (a Lane or an Alley site's Path): a shrine's gates
    // and its lantern avenue, the pipes and panels on a noir alley's walls, lamp posts along a
    // street. Each piece (RoutePiece) walks the path from its start, standing where the path runs
    // straight through a tile, a spacing on from the last; the path's two ends are left clear.
    //
    // The path itself is never taken: pieces over it or on its walls take no floor, and pieces
    // beside it are props on the floor next to it, never on a route, a doorway's front or the
    // centre spot, and only where the room stays whole. So the way stays open for the fight to run
    // along, and what stands beside it is cover along it.
    [CreateAssetMenu(fileName = "RouteFeature", menuName = "CGD/Level/Worlds/Features/Route")]
    public class RouteFeature : WorldFeature
    {
        // What a piece beside the path keeps off, besides the path: routes, doorways' fronts, the centre spot.
        private const RoomTileTags KeepOut = WorldSite.KeepOut | RoomTileTags.Walkway;
        // How far a piece on a wall sits from its tile's middle toward the wall, in tiles, at most,
        // as a room's wall props do.
        private const float WallSetBack = 0.25f;

        [Tooltip("Laid in order along the path, each at its own spacing: what stands over it before what stands beside it")]
        [SerializeField] private RoutePiece[] _pieces = Array.Empty<RoutePiece>();

        public override bool TryBuild(WorldSite site, HostedPlace? place, RandomStream random)
        {
            if (site.Path.Count < 3) return false;

            var route = new Route(site);
            int stood = 0;
            foreach (RoutePiece piece in _pieces)
                if (piece != null && piece.Prefab != null) stood += Lay(route, piece, random);
            return stood > 0;
        }

        // The piece along the path, a spacing apart, where the path runs straight. How many stood.
        private static int Lay(Route route, RoutePiece piece, RandomStream random)
        {
            IReadOnlyList<Vector2Int> path = route.Site.Path;
            // Which side a one-sided piece tries first; it swaps after each that stands.
            bool flip = piece.Stance != RouteStance.Over && !piece.BothSides && random.Chance(0.5f);
            int last = 0, stood = 0;
            for (int i = 1; i < path.Count - 1 && stood < piece.Most; i++)
            {
                if (i - last < piece.Spacing) continue;
                Vector2Int tile = path[i], along = path[i + 1] - tile;
                if (tile - path[i - 1] != along) continue;

                var across = new Vector2Int(along.y, along.x);
                Vector2Int first = flip ? -across : across;
                bool placed = piece.Stance switch
                {
                    RouteStance.Over        => route.TryOver(piece, tile, along, across),
                    RouteStance.AgainstWall => route.TryAgainstWall(piece, tile, first),
                    _                       => route.TryBeside(piece, tile, first),
                };
                if (!placed) continue;
                last = i;
                stood++;
                flip = !flip;
            }
            return stood;
        }

        // One path being stood along: its tiles for a quick look-up, and the tiles something
        // already stands over, so two pieces never share one.
        private sealed class Route
        {
            private readonly HashSet<Vector2Int> _path;
            private readonly HashSet<Vector2Int> _overhead = new();

            public Route(WorldSite site)
            {
                Site  = site;
                _path = new HashSet<Vector2Int>(site.Path);
            }

            public WorldSite Site { get; }
            private RoomStructure Structure => Site.Structure;

            // Over the path tile, turned along it; with both sides, the floor either side open, on
            // its level and kept free.
            public bool TryOver(RoutePiece piece, Vector2Int tile, Vector2Int along, Vector2Int across)
            {
                if (!Structure.IsFree(tile) || _overhead.Contains(tile)) return false;
                if (piece.BothSides)
                {
                    foreach (Vector2Int side in new[] { tile + across, tile - across })
                        if (!Structure.IsFree(side) || Structure.LevelOf(side) != Structure.LevelOf(tile)
                            || Structure.IsPartitioned(tile, side) || _path.Contains(side)) return false;
                    Structure.Tag(tile + across, RoomTileTags.Access);
                    Structure.Tag(tile - across, RoomTileTags.Access);
                }
                Stand(piece, tile + Vector2.one * 0.5f, along, tile);
                return true;
            }

            // Against a wall beside the path tile (the room's own, or an inner wall too tall to see
            // over), pushed back to it as a wall prop is, facing the path: on each wall there is
            // with both sides, else on `first`'s side or the other.
            public bool TryAgainstWall(RoutePiece piece, Vector2Int tile, Vector2Int first)
            {
                if (!Structure.IsFree(tile) || _overhead.Contains(tile) || Structure.Has(tile, RoomTileTags.NearDoor)) return false;
                bool stood = false;
                foreach (Vector2Int wall in new[] { first, -first })
                {
                    if (!HasWall(tile, tile + wall)) continue;
                    Vector2 at = PropWallClearance.WallSpot(tile, wall, piece.Prefab, WallSetBack);
                    Stand(piece, at, -wall, tile);
                    stood = true;
                    if (!piece.BothSides) break;
                }
                return stood;
            }

            // On the floor beside the path tile, facing it, taken as a prop of its height: a pair
            // (both sides, or none) or one side, `first`'s or the other.
            public bool TryBeside(RoutePiece piece, Vector2Int tile, Vector2Int first)
            {
                if (piece.BothSides) return TryClaim(piece, tile, tile + first, tile - first);
                return TryClaim(piece, tile, tile + first) || TryClaim(piece, tile, tile - first);
            }

            private bool TryClaim(RoutePiece piece, Vector2Int tile, params Vector2Int[] spots)
            {
                foreach (Vector2Int spot in spots)
                    if (!CanStandBeside(tile, spot)) return false;
                if (!Structure.TryClaim(spots, RoomTileTags.Prop)) return false;
                foreach (Vector2Int spot in spots)
                {
                    Structure.SetPropHeight(spot, piece.Height);
                    Structure.AddFixture(new StructureFixture(spot + Vector2.one * 0.5f, tile - spot, piece.Prefab));
                }
                return true;
            }

            private bool CanStandBeside(Vector2Int tile, Vector2Int spot) =>
                Structure.IsFree(spot) && !Structure.Has(spot, KeepOut) && !_path.Contains(spot)
                && Structure.LevelOf(spot) == Structure.LevelOf(tile) && !Structure.IsPartitioned(tile, spot);

            private void Stand(RoutePiece piece, Vector2 position, Vector2Int facing, Vector2Int tile)
            {
                Structure.AddFixture(new StructureFixture(position, facing, piece.Prefab));
                _overhead.Add(tile);
            }

            // The room's own wall, or an inner wall between the two that hides someone standing;
            // never a doorway in it.
            private bool HasWall(Vector2Int tile, Vector2Int beyond)
            {
                if (!Structure.Contains(beyond)) return true;
                if (!Structure.IsPartitioned(tile, beyond)) return false;
                foreach (PartitionEdge edge in Structure.Partitions)
                    if ((edge.Tile == tile && edge.Other == beyond) || (edge.Tile == beyond && edge.Other == tile))
                        return !edge.HasDoor && !CoverHeights.IsLow(edge.Height);
                return true;
            }
        }
    }
}
