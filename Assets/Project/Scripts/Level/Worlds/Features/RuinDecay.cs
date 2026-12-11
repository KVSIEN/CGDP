using System;
using System.Collections.Generic;
using CGD.Core;
using UnityEngine;

namespace CGD.Level
{
    // How a ruin has fallen: what share of its walls still stands, cut to ragged heights (each
    // piece rolled, then pulled into low or high cover), and which corners keep a stump of
    // column. Shared by the ruins built from nothing (RuinsFeature) and those built by decaying
    // another feature (RuinedFeature). Ruined walls never divide the room into zones, and never
    // stand where a route or a doorway needs the floor or where the room would split.
    [Serializable]
    public class RuinDecay
    {
        [Tooltip("Share of the wall still standing")]
        [SerializeField, Range(0f, 1f)] private float _standing = 0.55f;
        [Tooltip("Metres tall, rolled for every piece of wall so the top is ragged; pulled into low or high cover")]
        [SerializeField] private FloatRange _height = new(0.9f, 2.8f);
        [Tooltip("Chance each corner (or column) keeps a stump")]
        [SerializeField, Range(0f, 1f)] private float _stumpChance = 0.6f;
        [Tooltip("Metres tall a stump is")]
        [SerializeField] private FloatRange _stumpHeight = new(0.8f, 2.2f);
        [Tooltip("Metres across a stump")]
        [SerializeField, Min(0.2f)] private float _stumpWidth = 0.7f;

        public float Standing => _standing;

        // Each line of wall edges (tile inside, tile beyond), end to end: every edge stands by
        // chance, and each unbroken run of standing edges goes up as one wall, or not at all
        // where it would split the room. How many edges stood.
        public int StandWalls(RoomStructure structure, IEnumerable<IReadOnlyList<(Vector2Int inside, Vector2Int outside)>> lines, RandomStream random)
        {
            int stood = 0;
            var run = new List<PartitionEdge>();
            foreach (IReadOnlyList<(Vector2Int inside, Vector2Int outside)> line in lines)
            {
                foreach ((Vector2Int inside, Vector2Int outside) in line)
                {
                    if (random.Chance(_standing) && structure.Contains(outside) && !structure.EdgeMustStayOpen(inside, outside))
                    {
                        run.Add(new PartitionEdge(inside, outside, CoverHeights.Readable(_height.Evaluate(random)), dividesZones: false));
                        continue;
                    }
                    stood += Raise(structure, run);
                }
                stood += Raise(structure, run);
            }
            return stood;
        }

        // A stump at each corner of `outline` that keeps one. How many stood.
        public int StandStumps(RoomStructure structure, RectInt outline, RandomStream random)
        {
            int stood = 0;
            foreach (Vector2Int corner in new[] { outline.min, new Vector2Int(outline.xMax - 1, outline.yMin),
                                                  new Vector2Int(outline.xMin, outline.yMax - 1), outline.max - Vector2Int.one })
                if (TryStump(structure, corner + Vector2.one * 0.5f, null, freeStanding: true, random)) stood++;
            return stood;
        }

        // A column at `position` cut down to a stump, if it keeps one.
        public bool TryStump(RoomStructure structure, Vector2 position, GameObject prefab, bool freeStanding, RandomStream random) =>
            random.Chance(_stumpChance) && structure.TryAddPillar(position, _stumpWidth, prefab, freeStanding, _stumpHeight.Evaluate(random));

        private static int Raise(RoomStructure structure, List<PartitionEdge> run)
        {
            int stood = run.Count > 0 && structure.TryAddPartition(run) ? run.Count : 0;
            run.Clear();
            return stood;
        }
    }
}
