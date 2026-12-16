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
    // Each site is a Plot of the world's features (FeatureSet: a cottage, a keep, a hamlet, ruins,
    // a camp) picked by weight, or left an open plateau. Now and then (Great Plateau) the site
    // farthest from the way in that has room is a square of flat ground wide enough for a castle,
    // the sites crowding it left out, handed out as Grounds instead: what stands there is the set's
    // Grounds features, and it is never a crag. The chance is rolled from a stream of its own, so
    // rooms without one are built as they would be without it. As a world's outside (IPlaceHost) the room's own place
    // stands on the site farthest from the way in, the first raised as a crag, built by a feature
    // that can host it (in a keep's back room, as one of a hamlet's houses), or else as a one-room
    // building of its own.
    //
    // With a Flow, the sites are no longer picked at random: ranked from the way in, each is a beat
    // of the walk through the valley, in order (BIO's: a fenced field, the stronghold, a ruin, a
    // grove before the mountains). The stronghold beat hosts the room's place and takes the great
    // plateau when there is one; the sites nearer the way in share out the beats before it, the
    // ones farther the beats after it, so every room reads in the same order however many sites
    // it has. A beat with Cache stands a cache on its site, tucked against what the beat built on
    // the far side from the way in (WorldSite.TryStandCache): the loot is where the walk leads.
    //
    // The paths between the sites are then handed out as Lanes (each stretch outside the
    // buildings), and after them each place a stretch dips through a gully as a Crossing, from a
    // stream of their own, so what lines them (waymarkers, a fence, a bridge) leaves the rest of
    // the land as it would be without it.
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

        [Header("Great plateau")]
        [Tooltip("Chance a room's site farthest from the way in (that has room) is a great plateau, a square of flat ground for a castle (the set's Grounds features). 0 = never")]
        [SerializeField, Range(0f, 1f)] private float _greatPlateauChance;
        [Tooltip("Tiles of flat ground from the great plateau's centre each way: 5 is 11 × 11")]
        [SerializeField, Min(2)] private int _greatPlateauHalfWidth = 5;

        [Header("What stands on the sites")]
        [Tooltip("What the sites are built as: its Plot features, one picked by weight for each site (or an open clearing, by its Open Weight); the place's own site picks among those that can host it. Its Lane features line the paths")]
        [SerializeField] private FeatureSet _features;
        [Tooltip("Smallest and largest inside, in tiles, of the one-room building that holds the room's own place when no feature can")]
        [SerializeField] private Vector2Int _hostMinSize = new(4, 4);
        [SerializeField] private Vector2Int _hostMaxSize = new(5, 5);

        [Header("Flow")]
        [Tooltip("The beats of the walk from the doorways to the mountains, in order, handed to the sites ranked from the way in; one is the stronghold. Empty = every site a Plot picked at random, the place's the farthest")]
        [SerializeField] private HighlandBeat[] _flow = Array.Empty<HighlandBeat>();
        [Tooltip("The cache a beat stands on its site (a prop with a LootContainer: it shares in the level's search finds)")]
        [SerializeField] private GameObject _cache;
        [Tooltip("Metres tall the cache stands, for sight over it and cover behind it")]
        [SerializeField, Min(0f)] private float _cacheHeight = 0.8f;

        public override void Apply(RoomStructure structure, RandomStream random) => Build(structure, random, null);

        public bool CanHost => true;

        public void Apply(RoomStructure structure, RandomStream random, HostedPlace place) => Build(structure, random, place);

        private void Build(RoomStructure structure, RandomStream random, HostedPlace? place)
        {
            int highest = HighestFloor(structure);
            if (structure.HasElevation || highest <= 0) return;

            RectInt bounds = structure.Footprint.Bounds;
            HighlandSkeleton skeleton = HighlandSkeleton.Lay(bounds, WaysIn(structure), tile => structure.IsOpen(tile),
                                                             _sites.Evaluate(random), _siteSpacing, _edge, _loops, random);
            var heights = new HighlandHeights(_shape, bounds, structure.Contains);
            Vector2 wayIn = WorldSite.WayInto(structure);
            var flow = new HighlandFlow(_flow);
            int great = new GreatPlateau(_features, flow, _greatPlateauChance, _greatPlateauHalfWidth, _plateauRadius, _doorRadius, _loops)
                .Choose(ref skeleton, structure, wayIn, random);
            HighlandBeat[] beats = flow.Beats(skeleton, wayIn, great, out int stronghold);
            int hostSite = beats != null ? stronghold : FarthestSite(skeleton, wayIn);
            HighlandLand land = heights.Build(skeleton, random.Range(0, int.MaxValue), highest, _plateauRadius, _doorRadius,
                                              Crags(skeleton, hostSite, great, random), great, _greatPlateauHalfWidth, HighlandFlow.SquarePlateaus(beats, hostSite));
            if (!structure.TrySetGround(tile => land.Levels[heights.IndexOf(tile)], land.Relief)) return;

            var built = new List<RectInt>();
            var cached = new List<WorldSite>();
            for (int index = 0; index < skeleton.SiteCount; index++)
            {
                // A crag's top reaches a tile past its plateau; features only build where it is flat.
                SiteSlot slot = beats != null ? beats[index].Slot : SiteSlot.Plot;
                int square = beats != null && index != hostSite ? beats[index].SquarePlateau : 0;
                WorldSite site = index == great
                    ? WorldSite.Area(structure, SiteSlot.Grounds, WorldSite.SquareAround(skeleton.SiteAt(index), _greatPlateauHalfWidth), wayIn, built)
                    : square > 0 ? WorldSite.Area(structure, slot, WorldSite.SquareAround(skeleton.SiteAt(index), square), wayIn, built)
                    : WorldSite.Round(structure, slot, skeleton.SiteAt(index), _plateauRadius + 1, wayIn, built);
                bool stood = index == hostSite && place.HasValue && place.Value.Function != null
                    ? Host(site, place.Value, random)
                    : PickFeature(site.Slot, random, hostsOnly: false) is WorldFeature feature && site.TryBuild(feature, null, random);
                if (stood && beats != null && beats[index].Cache) cached.Add(site);
            }
            StandCaches(structure, cached);
            HighlandPaths.KeepClear(structure, skeleton, built);
            HighlandPaths.Line(_features, structure, skeleton, built, random);
        }

        // The doorways, and the foot of each stair up to a doorway a deck up (a castle keep's gate,
        // DeckLinkBuilder.TryClimbKeep), its middle where it is wide: the land is flat round each
        // and a path leads to it, so the stair rises from level ground off the valley's paths.
        private static List<Vector2Int> WaysIn(RoomStructure structure)
        {
            var ways = new List<Vector2Int>(structure.Entrances);
            foreach (Gallery gallery in structure.Galleries)
            {
                var feet = new List<Vector2Int>(gallery.Feet);
                if (feet.Count > 0) ways.Add(feet[feet.Count / 2]);
            }
            return ways;
        }

        // A cache on each site that takes one, once everything on the sites stands, so a cache
        // never takes ground a later site's feature needed, and the buildings' insides (read off
        // the room's zones) are known.
        private void StandCaches(RoomStructure structure, List<WorldSite> sites)
        {
            if (_cache == null || sites.Count == 0) return;
            structure.AssignZones();
            foreach (WorldSite site in sites) site.TryStandCache(_cache, _cacheHeight);
        }

        // The place on its site: built by a feature that can host it, or else as a one-room building.
        // Whether it stood.
        private bool Host(WorldSite site, HostedPlace place, RandomStream random)
        {
            WorldFeature feature = PickFeature(site.Slot, random, hostsOnly: true);
            if (feature != null && site.TryBuild(feature, place, random)) return true;
            return site.TryMiddleBuilding(place.Function, place.Layout, null, _hostMinSize, _hostMaxSize, random);
        }

        // A feature for a site of `slot` by weight, or null for an open plateau (never, among hosts only).
        private WorldFeature PickFeature(SiteSlot slot, RandomStream random, bool hostsOnly) =>
            _features != null ? _features.Pick(slot, random, hostsOnly) : null;

        // The sites raised as crags and by how much: the place's own site first, then the others in
        // turn, never the great plateau.
        private List<(int site, int rise)> Crags(HighlandSkeleton skeleton, int hostSite, int great, RandomStream random)
        {
            var crags = new List<(int, int)>();
            int count = Mathf.Min(_crags.Evaluate(random), skeleton.SiteCount);
            for (int i = 0; i < skeleton.SiteCount && crags.Count < count; i++)
            {
                int site = hostSite >= 0 ? (hostSite + i) % skeleton.SiteCount : i;
                if (site != great) crags.Add((site, _cragRise.Evaluate(random)));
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
    }
}
