using System.Collections.Generic;
using CGD.Core;
using UnityEngine;

namespace CGD.Level
{
    // A way half-buried by a fall of rock (a WayIn site: a cave's passage in): a bank of rubble
    // across it at a straight stretch, one tile at a side left open. The bank is low cover (about
    // waist high), so it is fought over; it is low enough for the player to mantle and deep enough
    // to stand on, so it is climbed straight over or walked round through the gap, the way enemies
    // go (they don't mantle). The gap is kept free, so nothing else plugs it and the room stays whole.
    [CreateAssetMenu(fileName = "CollapseFeature", menuName = "CGD/Level/Worlds/Features/Collapse")]
    public class CollapseFeature : WorldFeature
    {
        [Tooltip("One tile of the bank, stood across the way (its +Z along it): a heap as wide as a tile, deep and flat enough on top to mantle onto")]
        [SerializeField] private GameObject _piece;
        [Tooltip("Metres tall, for sight over it and cover behind it: low cover (0.9–1.2 m), under the player's mantle reach (1.5 m)")]
        [SerializeField, Min(0f)] private float _height = 1.1f;
        [Tooltip("Tiles across the way at the bank, the gap included, at least and at most: narrower ways are left open, wider ones aren't blocked enough to read as a collapse")]
        [SerializeField] private IntRange _across = new(3, 5);
        [Tooltip("Tiles of the way from each end left clear: the bank stands inside, away from the doorway and the centre")]
        [SerializeField, Min(1)] private int _endsClear = 3;

        public override bool TryBuild(WorldSite site, HostedPlace? place, RandomStream random)
        {
            if (_piece == null) return false;

            IReadOnlyList<Vector2Int> path = site.Path;
            var spots = new List<int>();
            for (int i = _endsClear; i < path.Count - _endsClear; i++)
                if (path[i] - path[i - 1] == path[i + 1] - path[i]) spots.Add(i);
            random.Shuffle(spots);

            foreach (int i in spots)
                if (TryBank(site, path[i], path[i + 1] - path[i], random.Chance(0.5f))) return true;
            return false;
        }

        // The bank across the way at `tile`, the gap at its `gapFirst` end (else the other); all
        // or nothing.
        private bool TryBank(WorldSite site, Vector2Int tile, Vector2Int along, bool gapFirst)
        {
            var across = new Vector2Int(along.y, along.x);
            List<Vector2Int> run = RunAcross(site, tile, across, _across.Max + 1);
            if (run.Count < _across.Min || run.Count > _across.Max) return false;

            Vector2Int gap = gapFirst ? run[0] : run[run.Count - 1];
            run.Remove(gap);
            RoomStructure structure = site.Structure;
            if (!structure.TryClaim(run, RoomTileTags.Prop)) return false;

            foreach (Vector2Int spot in run) structure.StandFixture(spot, along, _piece, _height);
            structure.Tag(gap, RoomTileTags.Access);
            return true;
        }

        // The open floor across the way through `tile`, wall to wall (rock, a wall or anything
        // standing), in order from one side to the other, on the way's level; counted no further
        // than `most` tiles (a wider run is too wide anyway).
        private static List<Vector2Int> RunAcross(WorldSite site, Vector2Int tile, Vector2Int across, int most)
        {
            var run = new List<Vector2Int>();
            if (!CanHold(site, tile, tile)) return run;

            Vector2Int start = tile;
            for (int reach = 1; reach < most && Continues(site, start, -across, tile); reach++) start -= across;
            for (Vector2Int spot = start; run.Count < most; spot += across)
            {
                run.Add(spot);
                if (!Continues(site, spot, across, tile)) break;
            }
            return run;
        }

        private static bool Continues(WorldSite site, Vector2Int spot, Vector2Int step, Vector2Int way) =>
            CanHold(site, spot + step, way) && !site.Structure.IsPartitioned(spot, spot + step);

        private static bool CanHold(WorldSite site, Vector2Int spot, Vector2Int onLevelOf) =>
            site.IsFlatAndClear(new RectInt(spot, Vector2Int.one)) && site.Structure.LevelOf(spot) == site.Structure.LevelOf(onLevelOf)
            && !site.Structure.TryGetDiagonal(spot, out _);
    }
}
