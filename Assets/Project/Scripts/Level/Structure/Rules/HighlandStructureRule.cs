using System;
using System.Collections.Generic;
using UnityEngine;
using CGD.Core;

namespace CGD.Level
{
    // BIO's highlands: open, rolling land inside a ring of mountains, with sites on plateaus and
    // paths between them. Gameplay first, terrain second: the sites and the paths joining them
    // and the doorways are laid out (HighlandSkeleton), then the ground is shaped to serve them
    // (HighlandHeights) and laid as rolling ground (RoomStructure.TrySetGround): walkable slopes,
    // and cliffs round a crag or two (a site raised on sheer sides with a ramp up). Buildings then
    // stand on the plateaus (SiteBuilding), and the paths are kept clear of furniture.
    //
    // Each site is one kind (HighlandSiteKind: a cottage, a keep, a hamlet, ruins, a camp) picked
    // by weight, or left an open plateau. As a world's outside (IPlaceHost) the room's own place
    // stands on the site farthest from the way in, the first raised as a crag, built by a kind
    // that can host it (in a keep's back room, as one of a hamlet's houses), or else as a one-room
    // building of its own.
    //
    // Does nothing in a room already raised or sunk anywhere, or one that allows no level above 0.
    [CreateAssetMenu(fileName = "HighlandStructureRule", menuName = "CGD/Level/Structure/Highland")]
    public class HighlandStructureRule : RoomStructureRule, IPlaceHost
    {
        [SerializeField] private HighlandShape _shape = new();

        [Header("Sites")]
        [Tooltip("Sites spread through the land, each a plateau")]
        [SerializeField] private IntRange _sites = new(3, 5);
        [Tooltip("Tiles between two sites, and from a site to a doorway, at least")]
        [SerializeField, Min(2f)] private float _siteSpacing = 7f;
        [Tooltip("Tiles a site keeps off the room's walls (inside the mountains)")]
        [SerializeField, Min(0)] private int _edge = 4;
        [Tooltip("Tiles of flat ground round a site's centre")]
        [SerializeField, Min(1)] private int _plateauRadius = 3;
        [Tooltip("Tiles of flat ground at level 0 round each doorway")]
        [SerializeField, Min(1)] private int _doorRadius = 2;
        [Tooltip("Paths besides the fewest that join everything, so there are loops")]
        [SerializeField, Min(0)] private int _loops = 1;

        [Header("Crags")]
        [Tooltip("Sites raised on cliffs with a ramp up, the place's own site first (a keep on its rock)")]
        [SerializeField] private IntRange _crags = new(1, 1);
        [Tooltip("Levels a crag stands over the ground at its foot; under 2 is no cliff and is left flat")]
        [SerializeField] private IntRange _cragRise = new(2, 3);

        [Header("What stands on the sites")]
        [Tooltip("Kinds of site, one picked by weight for each site; the place's own site picks among those that can host it")]
        [SerializeField] private HighlandSiteChoice[] _siteKinds = Array.Empty<HighlandSiteChoice>();
        [Tooltip("Weight of a site left an open plateau (a clearing), against the kinds' weights")]
        [SerializeField, Min(0f)] private float _openWeight = 1f;
        [Tooltip("Smallest and largest inside, in tiles, of the one-room building that holds the room's own place when no kind of site can")]
        [SerializeField] private Vector2Int _hostMinSize = new(4, 4);
        [SerializeField] private Vector2Int _hostMaxSize = new(5, 5);

        public override void Apply(RoomStructure structure, RandomStream random) => Build(structure, random, null);

        public void Apply(RoomStructure structure, RandomStream random, HostedPlace place) => Build(structure, random, place);

        private void Build(RoomStructure structure, RandomStream random, HostedPlace? place)
        {
            int highest = HighestFloor(structure);
            if (structure.HasElevation || highest <= 0) return;

            RectInt bounds = structure.Footprint.Bounds;
            HighlandSkeleton skeleton = HighlandSkeleton.Lay(bounds, structure.Entrances, tile => structure.IsOpen(tile),
                                                             _sites.Evaluate(random), _siteSpacing, _edge, _loops, random);
            var heights = new HighlandHeights(_shape, bounds, structure.Contains);
            int hostSite = FarthestSite(skeleton, WayIn(structure));
            HighlandLand land = heights.Build(skeleton, random.Range(0, int.MaxValue), highest, _plateauRadius, _doorRadius,
                                              Crags(skeleton, hostSite, random));
            if (!structure.TrySetGround(tile => land.Levels[heights.IndexOf(tile)], land.Relief)) return;

            Vector2 wayIn = WayIn(structure);
            var built = new List<RectInt>();
            for (int index = 0; index < skeleton.SiteCount; index++)
            {
                // A crag's top reaches a tile past its plateau; kinds only build where it is flat.
                var site = new HighlandSite(structure, skeleton.SiteAt(index), _plateauRadius + 1, wayIn, built);
                if (index == hostSite && place.HasValue && place.Value.Function != null) Host(site, place.Value, random);
                else PickKind(random, hostsOnly: false)?.TryBuild(site, null, random);
            }
            KeepPathsClear(structure, skeleton, built);
        }

        // The place on its site: built by a kind that can host it, or else as a one-room building.
        private void Host(HighlandSite site, HostedPlace place, RandomStream random)
        {
            HighlandSiteKind kind = PickKind(random, hostsOnly: true);
            if (kind != null && kind.TryBuild(site, place, random)) return;
            site.TryMiddleBuilding(place.Function, place.Layout, null, _hostMinSize, _hostMaxSize, random);
        }

        // A kind of site by weight, or null for an open plateau (never, among hosts only).
        private HighlandSiteKind PickKind(RandomStream random, bool hostsOnly)
        {
            float total = hostsOnly ? 0f : _openWeight;
            foreach (HighlandSiteChoice choice in _siteKinds)
                if (Counts(choice, hostsOnly)) total += choice.Weight;
            if (total <= 0f) return null;

            float roll = random.Range(0f, total);
            foreach (HighlandSiteChoice choice in _siteKinds)
            {
                if (!Counts(choice, hostsOnly)) continue;
                if (roll < choice.Weight) return choice.Kind;
                roll -= choice.Weight;
            }
            return null;
        }

        private static bool Counts(HighlandSiteChoice choice, bool hostsOnly) =>
            choice != null && choice.Kind != null && choice.Weight > 0f && (!hostsOnly || choice.Kind.CanHost);

        private static Vector2 WayIn(RoomStructure structure) =>
            structure.Arrival ?? (structure.Entrances.Count > 0 ? structure.Entrances[0] : structure.Footprint.Anchor);

        // The sites raised as crags and by how much: the place's own site first, then the others in turn.
        private List<(int site, int rise)> Crags(HighlandSkeleton skeleton, int hostSite, RandomStream random)
        {
            var crags = new List<(int, int)>();
            int count = Mathf.Min(_crags.Evaluate(random), skeleton.SiteCount);
            for (int i = 0; i < skeleton.SiteCount && crags.Count < count; i++)
            {
                int site = hostSite >= 0 ? (hostSite + i) % skeleton.SiteCount : i;
                crags.Add((site, _cragRise.Evaluate(random)));
            }
            return crags;
        }

        // The highest level the room's floor may take, under its ceiling.
        private static int HighestFloor(RoomStructure structure)
        {
            int level = 0;
            while (level < structure.HighestLevel && structure.AllowsFloor(level + 1)) level++;
            return level;
        }

        private static int FarthestSite(HighlandSkeleton skeleton, Vector2 wayIn)
        {
            int farthest = -1;
            float distance = -1f;
            for (int site = 0; site < skeleton.SiteCount; site++)
            {
                float d = (skeleton.SiteAt(site) - wayIn).sqrMagnitude;
                if (d <= distance) continue;
                farthest = site;
                distance = d;
            }
            return farthest;
        }

        // Each path's tiles outside the buildings, kept as walkway so no furniture stands on them.
        private static void KeepPathsClear(RoomStructure structure, HighlandSkeleton skeleton, List<RectInt> built)
        {
            foreach ((int a, int b) in skeleton.Paths)
                foreach (Vector2Int tile in CGD.Algorithms.GridLine.Between(skeleton.Nodes[a], skeleton.Nodes[b]))
                    if (structure.IsFree(tile) && !built.Exists(spot => spot.Contains(tile))) structure.Tag(tile, RoomTileTags.Walkway);
        }
    }
}
