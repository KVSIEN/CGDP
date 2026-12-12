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
                    stood += SiteOutline.Raise(structure, run);
                }
                stood += SiteOutline.Raise(structure, run);
            }
            return stood;
        }

        // Raised floor (a tower's top) fallen, if it keeps any: by chance (Standing) it stands cut
        // down to a lower top, a level or more over `floor`, its flights cut to match, its guard
        // gone where it is low enough to mantle onto; its ladders fall with it.
        public bool TryStandRaised(RoomStructure structure, ElevatedArea area, int floor, RandomStream random)
        {
            int rise = area.Level - floor;
            if (rise <= 0 || !random.Chance(_standing)) return false;
            int kept = rise > 1 ? random.Range(1, rise) : 1;
            var stairs = new List<StairFlight>(area.Stairs.Count);
            foreach (StairFlight flight in area.Stairs) stairs.Add(new StairFlight(flight.Head - flight.Up * kept, flight.Up, flight.Slope, kept));
            LedgeGuards guards = kept >= LedgeLadder.LeastRise ? area.Guards : LedgeGuards.None;
            return structure.TryAddElevationOn(new ElevatedArea(area.Kind, floor + kept, area.Tiles, stairs, guards, area.Corners));
        }

        // A stump at each corner of `outline` that keeps one. How many stood.
        public int StandStumps(RoomStructure structure, RectInt outline, RandomStream random)
        {
            int stood = 0;
            foreach (Vector2Int corner in SiteOutline.Corners(outline))
                if (TryStump(structure, corner + Vector2.one * 0.5f, null, freeStanding: true, random)) stood++;
            return stood;
        }

        // A column at `position` cut down to a stump, if it keeps one.
        public bool TryStump(RoomStructure structure, Vector2 position, GameObject prefab, bool freeStanding, RandomStream random) =>
            random.Chance(_stumpChance) && structure.TryAddPillar(position, _stumpWidth, prefab, freeStanding, _stumpHeight.Evaluate(random));
    }
}
