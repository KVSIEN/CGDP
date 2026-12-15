using System;
using System.Collections.Generic;
using CGD.Core;
using UnityEngine;

namespace CGD.Level
{
    // A fenced field: one crop (tall grass, or flowers) filling a rectangle of flat ground inside
    // a wooden fence. Walked into from the way in, it reads in layers, outside in:
    //   fence (a gate in the middle of the side facing the way in, another across from it)
    //   > a tile of open walkway inside the fence all round (Padding)
    //   > the crop, every tile of it the same piece, walked through (WorldSite.TryLay)
    //   > a strip of open ground before the far gate (Clearing), the small open space where the
    //     beat's cache stands (HighlandStructureRule)
    //   > the far fence and its gate onward.
    // The fence is low cover a player mantles over (enemies take the gates); a stretch that would
    // cut floor off, or that a route, a doorway's front or a column stands beside, is left out,
    // as a curtain wall's is (WallFeature). It divides nothing.
    [CreateAssetMenu(fileName = "FieldFeature", menuName = "CGD/Level/Worlds/Features/Field")]
    public class FieldFeature : WorldFeature
    {
        [Tooltip("Smallest and largest outline inside the fence, in tiles, its first number across the way through; tried from as large as it rolls down to the least, each at every spot on the site, nearest its centre first")]
        [SerializeField] private Vector2Int _minSize = new(5, 6);
        [SerializeField] private Vector2Int _maxSize = new(7, 7);

        [Header("Fence")]
        [Tooltip("Drawn along each stretch of fence, a 3 m kit piece stretched to the tile (WoodenRailing). Empty = a plain low wall")]
        [SerializeField] private GameObject _fence;
        [Tooltip("Metres tall: low cover under 1.7 m")]
        [SerializeField, Min(0.3f)] private float _fenceHeight = 1f;
        [Tooltip("Tiles left open for each gate")]
        [SerializeField, Min(1)] private int _gateWidth = 1;

        [Header("Inside")]
        [Tooltip("The crops a field is sown with, one picked by weight for the whole field. Each is walked through (laid, not stood)")]
        [SerializeField] private ClusterPiece[] _crops = Array.Empty<ClusterPiece>();
        [Tooltip("Rows of open ground left before the far gate, inside the walkway")]
        [SerializeField, Min(0)] private int _clearing = 1;

        public override bool TryBuild(WorldSite site, HostedPlace? place, RandomStream random)
        {
            ClusterPiece crop = PickCrop(random);
            if (crop == null) return false;

            foreach (Vector2Int size in SiteSize.DownFrom(SiteSize.Roll(_minSize, _maxSize, random), _minSize))
            {
                // The first number runs across the way through: a field entered from the side is turned.
                Vector2Int front = SiteBuilding.FrontsToward(site.Middle(size), site.WayIn)[0];
                Vector2Int turned = front.x != 0 ? new Vector2Int(size.y, size.x) : size;
                foreach (RectInt outline in site.SpotsFor(turned))
                {
                    if (outline.size != turned || !site.IsFlatAndClear(outline)) continue;
                    Vector2Int facing = SiteBuilding.FrontsToward(outline, site.WayIn)[0];
                    if (!Fence(site.Structure, outline, facing)) continue;

                    Sow(site, outline, facing, crop);
                    site.AddBuilt(outline);
                    return true;
                }
            }
            return false;
        }

        // The fence round `outline`, a gate in the middle of the side facing `front` and of the
        // side across from it. Whether any of it stood.
        private bool Fence(RoomStructure structure, RectInt outline, Vector2Int front)
        {
            int stood = 0;
            var run = new List<PartitionEdge>();
            foreach (IReadOnlyList<(Vector2Int inside, Vector2Int outside)> side in SiteOutline.Sides(outline))
            {
                Vector2Int outward = side[0].outside - side[0].inside;
                int gateFrom = outward == front || outward == -front ? (side.Count - _gateWidth) / 2 : -1;
                for (int i = 0; i < side.Count; i++)
                {
                    (Vector2Int inside, Vector2Int outside) = side[i];
                    bool gate = gateFrom >= 0 && i >= gateFrom && i < gateFrom + _gateWidth;
                    if (!gate && structure.Contains(outside) && !structure.EdgeMustStayOpen(inside, outside))
                    {
                        run.Add(new PartitionEdge(inside, outside, _fenceHeight, dividesZones: false, look: _fence));
                        continue;
                    }
                    stood += SiteOutline.Raise(structure, run);
                }
                stood += SiteOutline.Raise(structure, run);
            }
            return stood > 0;
        }

        // The walkway inside the fence kept open, the crop laid over the rest but for the clearing
        // before the far gate, each piece facing the way through.
        private void Sow(WorldSite site, RectInt outline, Vector2Int front, ClusterPiece crop)
        {
            var inner = new RectInt(outline.x + 1, outline.y + 1, outline.width - 2, outline.height - 2);
            foreach (Vector2Int tile in outline.allPositionsWithin)
                if (!inner.Contains(tile) && site.Structure.IsFree(tile)) site.Structure.Tag(tile, RoomTileTags.Walkway);

            foreach (Vector2Int tile in inner.allPositionsWithin)
                if (!InClearing(inner, tile, front)) site.TryLay(tile, -front, crop.Prefab);
        }

        // Whether `tile` is in the rows of `inner` nearest the far gate (the side away from `front`).
        private bool InClearing(RectInt inner, Vector2Int tile, Vector2Int front)
        {
            int fromFar = front.x > 0 ? tile.x - inner.xMin
                        : front.x < 0 ? inner.xMax - 1 - tile.x
                        : front.y > 0 ? tile.y - inner.yMin
                        : inner.yMax - 1 - tile.y;
            return fromFar < _clearing;
        }

        private ClusterPiece PickCrop(RandomStream random)
        {
            ClusterPiece crop = _crops.Length == 1 ? _crops[0] : random.PickWeighted(_crops, c => c != null && c.Prefab != null ? c.Weight : 0f);
            return crop != null && crop.Prefab != null ? crop : null;
        }
    }
}
