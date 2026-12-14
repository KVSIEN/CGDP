using System.Collections.Generic;
using CGD.Core;
using UnityEngine;

namespace CGD.Level
{
    // A wall round the edge of its site (a castle's curtain wall, a peel tower's yard), with a gate
    // left open in the middle of the side facing the way in. Where one of the room's routes
    // crosses the line, or a doorway's front or a column stands beside it, it is breached instead;
    // a stretch that would cut floor off is left out. It is cover and a line to fight along, not a
    // wall between places, so it divides nothing. In a compound it takes the compound's outline;
    // on its own, the site's rectangle, so only where that is all flat ground of one level.
    [CreateAssetMenu(fileName = "WallFeature", menuName = "CGD/Level/Worlds/Features/Wall")]
    public class WallFeature : WorldFeature
    {
        [Tooltip("Metres tall (0 = the room's full wall height): high cover from 2.2 m, low under 1.7 m")]
        [SerializeField, Min(0f)] private float _height = 3f;
        [Tooltip("Tiles left open for the gate")]
        [SerializeField, Min(1)] private int _gateWidth = 2;

        public override bool TryBuild(WorldSite site, HostedPlace? place, RandomStream random)
        {
            RectInt outline = site.Bounds;
            RoomStructure structure = site.Structure;
            if (!structure.Contains(outline.min)) return false;
            int level = structure.LevelOf(outline.min);
            foreach (Vector2Int tile in outline.allPositionsWithin)
                if (!structure.Contains(tile) || structure.LevelOf(tile) != level) return false;

            Vector2Int front = SiteBuilding.FrontsToward(outline, site.WayIn)[0];
            int stood = 0;
            var run = new List<PartitionEdge>();
            foreach (Vector2Int outward in new[] { Vector2Int.down, Vector2Int.up, Vector2Int.left, Vector2Int.right })
            {
                IReadOnlyList<(Vector2Int inside, Vector2Int outside)> side = SiteOutline.Facing(outline, outward);
                int gateFrom = outward == front ? (side.Count - _gateWidth) / 2 : -1;
                for (int i = 0; i < side.Count; i++)
                {
                    (Vector2Int inside, Vector2Int outside) = side[i];
                    bool gate = gateFrom >= 0 && i >= gateFrom && i < gateFrom + _gateWidth;
                    if (!gate && structure.Contains(outside) && !structure.EdgeMustStayOpen(inside, outside))
                    {
                        run.Add(new PartitionEdge(inside, outside, _height, dividesZones: false));
                        continue;
                    }
                    stood += SiteOutline.Raise(structure, run);
                }
                stood += SiteOutline.Raise(structure, run);
            }
            return stood > 0;
        }
    }
}
