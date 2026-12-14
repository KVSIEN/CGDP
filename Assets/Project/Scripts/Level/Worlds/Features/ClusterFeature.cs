using System;
using System.Collections.Generic;
using CGD.Algorithms;
using CGD.Core;
using UnityEngine;

namespace CGD.Level
{
    // A set piece of props round a site's centre: a camp (a fire, tents round it facing it), a
    // fountain court, a stone circle round an altar, a graveyard's rows of headstones, stones in
    // raked gravel, a hull plate with pipes beside it. The centre piece stands first, if there is
    // one (laid out against the walls, against the wall nearest the site's centre), and the cluster stands only
    // if it does; the pieces then take spots in a ring, in rows or against its walls (Layout), only within the site
    // (a narrow crypt vault's rows never reach through its wall into the next room). Each is a prop
    // stood at its tile (WorldSite.TryStandProp), of its height: seen over, or cover, as that says;
    // or, walked through (long grass), laid on the floor without taking it (WorldSite.TryLay).
    [CreateAssetMenu(fileName = "ClusterFeature", menuName = "CGD/Level/Worlds/Features/Cluster")]
    public class ClusterFeature : WorldFeature
    {
        // The eight ways round a centre, in the order a ring's spots are shuffled from.
        private static readonly Vector2Int[] Round =
        {
            new(1, 0), new(1, 1), new(0, 1), new(-1, 1), new(-1, 0), new(-1, -1), new(0, -1), new(1, -1),
        };

        [Tooltip("What stands on the site's centre (a fire, a fountain, an altar). Empty = nothing; the pieces alone")]
        [SerializeField] private GameObject _centre;
        [Tooltip("Metres tall the centre piece stands, for sight over it")]
        [SerializeField, Min(0f)] private float _centreHeight = 0.5f;
        [Tooltip("What stands round it, one picked by weight for each spot")]
        [SerializeField] private ClusterPiece[] _pieces = Array.Empty<ClusterPiece>();
        [Tooltip("How many pieces, at most (fewer where spots are taken)")]
        [SerializeField] private IntRange _count = new(2, 3);
        [SerializeField] private ClusterLayout _layout = ClusterLayout.Ring;
        [Tooltip("Tiles from the centre the ring stands at, or the rows reach")]
        [SerializeField, Min(1)] private int _reach = 2;
        [Tooltip("Rows: tiles from one piece to the next, across and along")]
        [SerializeField, Min(1)] private int _spacing = 2;

        public override bool TryBuild(WorldSite site, HostedPlace? place, RandomStream random)
        {
            bool centred = _centre != null;
            if (centred && !StandCentre(site)) return false;

            int stood = _layout == ClusterLayout.Walls ? StandAgainstWalls(site, random) : StandRound(site, centred, random);

            if (!centred && stood == 0) return false;
            site.AddBuilt(site.Middle(Vector2Int.one * (_reach * 2 + 1)));
            return true;
        }

        // The centre piece on the site's centre; laid out against the walls, against the wall nearest
        // it instead, the room's own wall first (a hull plate on the room's wall, its traces beside it).
        private bool StandCentre(WorldSite site)
        {
            if (_layout != ClusterLayout.Walls) return site.TryStandProp(site.Centre, Vector2Int.up, _centre, _centreHeight);

            foreach ((Vector2Int tile, Vector2Int wall) in WallSpots(site, nearestCentreFirst: true))
                if (site.TryStandPropAgainstWall(tile, wall, _centre, _centreHeight)) return true;
            return false;
        }

        // Pieces on the ring's or rows' spots, as many as the count rolls. How many stood.
        private int StandRound(WorldSite site, bool centred, RandomStream random)
        {
            List<Vector2Int> spots = _layout == ClusterLayout.Ring ? RingSpots(site, random) : RowSpots(site, centred);
            Vector2Int rowFacing = SiteBuilding.FrontsToward(new RectInt(site.Centre, Vector2Int.one), site.WayIn)[0];
            int wanted = RollCount(random), stood = 0;
            foreach (Vector2Int spot in spots)
            {
                if (stood >= wanted) break;
                if (!site.InBounds(new RectInt(spot, Vector2Int.one))) continue;
                ClusterPiece piece = PickPiece(random);
                if (piece == null) continue;
                // In a ring each faces the centre (a tent's open end toward the fire); in rows, the way in.
                Vector2Int facing = _layout == ClusterLayout.Ring ? site.Centre - spot : rowFacing;
                bool laid = piece.WalkThrough ? site.TryLay(spot, facing, piece.Prefab) : site.TryStandProp(spot, facing, piece.Prefab, piece.Height);
                if (laid) stood++;
            }
            return stood;
        }

        // Pieces against the site's walls, a tile each, in random order, as many as the count
        // rolls. How many stood.
        private int StandAgainstWalls(WorldSite site, RandomStream random)
        {
            int wanted = RollCount(random);
            List<(Vector2Int tile, Vector2Int wall)> spots = WallSpots(site, nearestCentreFirst: false);
            random.Shuffle(spots);

            int stood = 0;
            foreach ((Vector2Int tile, Vector2Int wall) in spots)
            {
                if (stood >= wanted) break;
                ClusterPiece piece = PickPiece(random);
                if (piece != null && site.TryStandPropAgainstWall(tile, wall, piece.Prefab, piece.Height)) stood++;
            }
            return stood;
        }

        // Every tile of the site with a wall to stand against, and that wall's side.
        private static List<(Vector2Int tile, Vector2Int wall)> WallSpots(WorldSite site, bool nearestCentreFirst)
        {
            var spots = new List<(Vector2Int tile, Vector2Int wall)>();
            foreach (Vector2Int tile in site.Bounds.allPositionsWithin)
                foreach (Vector2Int side in GridNeighbours.Four)
                    if (site.HasTallWall(tile, side)) spots.Add((tile, side));
            if (nearestCentreFirst)
                spots.Sort((a, b) =>
                {
                    // The room's own wall before an inner one, so a piece meant for the room's edge stays on it.
                    int own = IsRoomWall(site, b).CompareTo(IsRoomWall(site, a));
                    return own != 0 ? own : (a.tile - site.Centre).sqrMagnitude.CompareTo((b.tile - site.Centre).sqrMagnitude);
                });
            return spots;
        }

        private static bool IsRoomWall(WorldSite site, (Vector2Int tile, Vector2Int wall) spot) => !site.Structure.Contains(spot.tile + spot.wall);

        private int RollCount(RandomStream random) => HasPieces() ? _count.Evaluate(random) : 0;

        private ClusterPiece PickPiece(RandomStream random)
        {
            ClusterPiece piece = _pieces.Length == 1 ? _pieces[0] : random.PickWeighted(_pieces, p => p != null && p.Prefab != null ? p.Weight : 0f);
            return piece != null && piece.Prefab != null ? piece : null;
        }

        private bool HasPieces()
        {
            foreach (ClusterPiece piece in _pieces)
                if (piece != null && piece.Prefab != null && piece.Weight > 0f) return true;
            return false;
        }

        // The eight spots a reach round the centre, shuffled.
        private List<Vector2Int> RingSpots(WorldSite site, RandomStream random)
        {
            var spots = new List<Vector2Int>(Round.Length);
            foreach (Vector2Int step in Round) spots.Add(site.Centre + step * _reach);
            random.Shuffle(spots);
            return spots;
        }

        // A grid a spacing apart within reach of the centre (the centre itself left to its piece),
        // nearest the centre first.
        private List<Vector2Int> RowSpots(WorldSite site, bool centred)
        {
            var spots = new List<Vector2Int>();
            int steps = _reach / _spacing;
            for (int y = -steps; y <= steps; y++)
                for (int x = -steps; x <= steps; x++)
                    if (!(centred && x == 0 && y == 0)) spots.Add(site.Centre + new Vector2Int(x, y) * _spacing);
            spots.Sort((a, b) => (a - site.Centre).sqrMagnitude.CompareTo((b - site.Centre).sqrMagnitude));
            return spots;
        }
    }
}
