using System;
using System.Collections.Generic;
using CGD.Core;
using UnityEngine;

namespace CGD.Level
{
    // Several features on one outline, built in order, each at its anchor (CompoundPart): a
    // castle's keep in the middle, its curtain wall round the edge, towers at its corners; a peel
    // tower in a walled yard. Every part builds on the same ground and sees what the parts before
    // it put up, through the same checks as any feature, so the room stays whole. The first part
    // is the core: where it can't stand, the next spot is tried and nothing is built, and it is
    // the part that hosts the room's place (CanHost when it can). The later parts stand where
    // they fit. The outline is then kept clear of the room's other sites.
    [CreateAssetMenu(fileName = "CompoundFeature", menuName = "CGD/Level/Worlds/Features/Compound")]
    public class CompoundFeature : WorldFeature
    {
        [Tooltip("Smallest and largest outline, in tiles; tried from as large as it rolls down to the least, nearest the site's centre first")]
        [SerializeField] private Vector2Int _minSize = new(5, 5);
        [SerializeField] private Vector2Int _maxSize = new(6, 6);
        [Tooltip("Built in order; the first is the core")]
        [SerializeField] private CompoundPart[] _parts = Array.Empty<CompoundPart>();

        public override bool CanHost => _parts.Length > 0 && _parts[0] != null && _parts[0].Feature != null && _parts[0].Feature.CanHost;

        public override bool TryBuild(WorldSite site, HostedPlace? place, RandomStream random)
        {
            if (_parts.Length == 0 || _parts[0] == null || _parts[0].Feature == null || _parts[0].Feature == this) return false;

            foreach (Vector2Int size in SiteSize.DownFrom(SiteSize.Roll(_minSize, _maxSize, random), _minSize))
                foreach (RectInt outline in site.SpotsFor(size))
                {
                    if (!site.IsFlatAndClear(outline) || !TryPart(site, outline, _parts[0], place, random)) continue;
                    for (int i = 1; i < _parts.Length; i++)
                        if (_parts[i] != null && _parts[i].Feature != null && _parts[i].Feature != this) TryPart(site, outline, _parts[i], null, random);
                    site.AddBuilt(outline);
                    return true;
                }
            return false;
        }

        // The part at each of its anchor's spots, up to its most; whether any stood.
        private static bool TryPart(WorldSite site, RectInt outline, CompoundPart part, HostedPlace? place, RandomStream random)
        {
            int stood = 0;
            foreach (Vector2Int spot in Spots(outline, part.Anchor, site.WayIn))
            {
                if (part.Feature.TryBuild(site.Part(outline, spot), place, random)) stood++;
                if (stood > 0 && place.HasValue) break;
                if (part.Most > 0 && stood >= part.Most) break;
            }
            return stood > 0;
        }

        // The anchor's tiles inside the outline.
        private static List<Vector2Int> Spots(RectInt outline, SiteAnchor anchor, Vector2 wayIn)
        {
            Vector2Int front = SiteBuilding.FrontsToward(outline, wayIn)[0];
            switch (anchor)
            {
                case SiteAnchor.Corners:
                    var corners = new List<Vector2Int>(SiteOutline.Corners(outline));
                    // List.Sort is unstable: ties keep the corners' own order by their index.
                    var order = new List<Vector2Int>(corners);
                    corners.Sort((a, b) =>
                    {
                        int byFar = ((Vector2)b - wayIn).sqrMagnitude.CompareTo(((Vector2)a - wayIn).sqrMagnitude);
                        return byFar != 0 ? byFar : order.IndexOf(a).CompareTo(order.IndexOf(b));
                    });
                    return corners;
                case SiteAnchor.Front:
                    return new List<Vector2Int> { SiteOutline.Middle(outline, front) };
                case SiteAnchor.Back:
                    return new List<Vector2Int> { SiteOutline.Middle(outline, -front) };
                default:
                    return new List<Vector2Int> { SiteOutline.Middle(outline, Vector2Int.zero) };
            }
        }
    }
}
