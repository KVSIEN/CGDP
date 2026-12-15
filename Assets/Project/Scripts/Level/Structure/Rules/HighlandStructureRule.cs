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
        // Tiles a site may move, either way, to make room for a great plateau.
        private const int GreatShift = 4;
        // A flow's empty entry: a Plot with a cache.
        private static readonly HighlandBeat Plain = new();
        // Fewest tiles a stretch of path needs to be handed out as a Lane: a route needs a tile
        // clear at each end and one between.
        private const int ShortestLane = 3;
        // Most tiles of gully a Crossing spans (a footbridge's deck): a wider dip is no crossing.
        private const int WidestCrossing = 5;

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
            int great = GreatSite(ref skeleton, structure, wayIn, random);
            HighlandBeat[] beats = Beats(skeleton, wayIn, great, out int stronghold);
            int hostSite = beats != null ? stronghold : FarthestSite(skeleton, wayIn);
            HighlandLand land = heights.Build(skeleton, random.Range(0, int.MaxValue), highest, _plateauRadius, _doorRadius,
                                              Crags(skeleton, hostSite, great, random), great, _greatPlateauHalfWidth, SquarePlateaus(beats, hostSite));
            if (!structure.TrySetGround(tile => land.Levels[heights.IndexOf(tile)], land.Relief)) return;

            var built = new List<RectInt>();
            var cached = new List<WorldSite>();
            for (int index = 0; index < skeleton.SiteCount; index++)
            {
                // A crag's top reaches a tile past its plateau; features only build where it is flat.
                SiteSlot slot = beats != null ? beats[index].Slot : SiteSlot.Plot;
                int square = beats != null && index != hostSite ? beats[index].SquarePlateau : 0;
                WorldSite site = index == great
                    ? WorldSite.Area(structure, SiteSlot.Grounds, Square(skeleton.SiteAt(index), _greatPlateauHalfWidth), wayIn, built)
                    : square > 0 ? WorldSite.Area(structure, slot, Square(skeleton.SiteAt(index), square), wayIn, built)
                    : WorldSite.Round(structure, slot, skeleton.SiteAt(index), _plateauRadius + 1, wayIn, built);
                bool stood = index == hostSite && place.HasValue && place.Value.Function != null
                    ? Host(site, place.Value, random)
                    : PickFeature(site.Slot, random, hostsOnly: false) is WorldFeature feature && site.TryBuild(feature, null, random);
                if (stood && beats != null && beats[index].Cache) cached.Add(site);
            }
            StandCaches(structure, cached);
            KeepPathsClear(structure, skeleton, built);
            LinePaths(structure, skeleton, built, random);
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

        // Each site's beat of the flow, by its rank from the way in, or null without a flow.
        // `stronghold`: the site the stronghold beat falls to: the great plateau when there is
        // one, else the site at the stronghold's share of the way along (StrongholdRank). The sites
        // nearer the way in share out the beats before it in order, the farther ones those after.
        private HighlandBeat[] Beats(HighlandSkeleton skeleton, Vector2 wayIn, int great, out int stronghold)
        {
            stronghold = -1;
            int strongBeat = StrongholdBeat();
            if (strongBeat < 0 || skeleton.SiteCount == 0) return null;

            List<int> ranked = Ranked(skeleton, wayIn);
            int strongRank = great >= 0 ? ranked.IndexOf(great) : StrongholdRank(ranked.Count, strongBeat);
            stronghold = ranked[strongRank];

            var beats = new HighlandBeat[skeleton.SiteCount];
            int after = ranked.Count - strongRank - 1;
            for (int rank = 0; rank < ranked.Count; rank++)
            {
                int beat = rank < strongRank ? Spread(rank, strongRank, 0, strongBeat)
                         : rank > strongRank ? Spread(rank - strongRank - 1, after, strongBeat + 1, _flow.Length)
                         : -1;
                beats[ranked[rank]] = _flow[beat >= 0 ? beat : strongBeat] ?? Plain;
            }
            return beats;
        }

        // The sites whose beat asks for a square plateau, and its half width; never the stronghold,
        // which may be raised as a crag. Null without a flow.
        private static Dictionary<int, int> SquarePlateaus(HighlandBeat[] beats, int stronghold)
        {
            if (beats == null) return null;
            var squares = new Dictionary<int, int>();
            for (int site = 0; site < beats.Length; site++)
                if (site != stronghold && beats[site].SquarePlateau > 0) squares[site] = beats[site].SquarePlateau;
            return squares;
        }

        // The stronghold's index in the flow, or -1 for no flow (none marked: the first beat).
        private int StrongholdBeat()
        {
            if (_flow.Length == 0) return -1;
            for (int beat = 0; beat < _flow.Length; beat++)
                if (_flow[beat] != null && _flow[beat].Stronghold) return beat;
            return 0;
        }

        // The rank (from the way in) the stronghold beat falls to among `count` sites: its share of
        // the way along the flow, but never the nearest site while there are others, so the walk
        // opens on the beats before it.
        private int StrongholdRank(int count, int strongBeat)
        {
            if (count <= 1) return 0;
            int rank = _flow.Length > 1 ? Mathf.RoundToInt(strongBeat * (count - 1) / (float)(_flow.Length - 1)) : 0;
            return Mathf.Clamp(rank, strongBeat > 0 ? 1 : 0, count - 1);
        }

        // The `index`th of `count` sites spread over beats `from` to `to` (exclusive) in order, so
        // neighbours share a beat when there are more sites than beats; -1 when there are no beats
        // there (the site then takes the stronghold's).
        private static int Spread(int index, int count, int from, int to) =>
            to <= from ? -1 : from + Mathf.Min(to - from - 1, index * (to - from) / Mathf.Max(1, count));

        // The sites, nearest the way in first.
        private static List<int> Ranked(HighlandSkeleton skeleton, Vector2 wayIn)
        {
            var ranked = new List<int>(skeleton.SiteCount);
            for (int site = 0; site < skeleton.SiteCount; site++) ranked.Add(site);
            ranked.Sort((a, b) =>
            {
                int byNear = (skeleton.SiteAt(a) - wayIn).sqrMagnitude.CompareTo((skeleton.SiteAt(b) - wayIn).sqrMagnitude);
                return byNear != 0 ? byNear : a.CompareTo(b);
            });
            return ranked;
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

        // Whether this room has a great plateau (by chance, from a stream of its own) and which site:
        // the farthest from the way in that has room for its square within GreatShift tiles of where
        // it stands, moved there. The square stands two tiles inside the walls, clear of the doorways'
        // ground and off what every site keeps clear (the doorways' fronts, the centre spot). The sites
        // near enough to crowd it are left out of `skeleton`. -1 for none.
        private int GreatSite(ref HighlandSkeleton skeleton, RoomStructure structure, Vector2 wayIn, RandomStream random)
        {
            if (_greatPlateauChance <= 0f || _features == null || !_features.Builds(SiteSlot.Grounds)) return -1;
            if (!random.Fork("great plateau").Chance(_greatPlateauChance)) return -1;

            foreach (int site in GreatOrder(skeleton, wayIn))
            {
                if (!TryGreatCentre(structure, skeleton.SiteAt(site), out Vector2Int centre)) continue;
                HighlandSkeleton cleared = skeleton.ClearedRound(site, centre, _greatPlateauHalfWidth + _plateauRadius + 2, _loops, out int kept);
                if (!OpensBeforeIt(cleared, kept, wayIn)) continue;
                skeleton = cleared;
                return kept;
            }
            return -1;
        }

        // The sites a great plateau is tried on, in turn. Without a flow, the farthest from the way
        // in first. With one, the site at the stronghold's rank first, then the others outward from
        // it, the farther of two as far from it first; never the nearest site while there are others.
        private List<int> GreatOrder(HighlandSkeleton skeleton, Vector2 wayIn)
        {
            int strongBeat = StrongholdBeat();
            if (strongBeat < 0)
            {
                var order = new List<int>(skeleton.SiteCount);
                for (int site = 0; site < skeleton.SiteCount; site++) order.Add(site);
                order.Sort((a, b) => (skeleton.SiteAt(b) - wayIn).sqrMagnitude.CompareTo((skeleton.SiteAt(a) - wayIn).sqrMagnitude));
                return order;
            }

            List<int> ranked = Ranked(skeleton, wayIn);
            int strongRank = StrongholdRank(ranked.Count, strongBeat);
            var byRank = new List<int>(ranked.Count);
            for (int rank = 0; rank < ranked.Count; rank++)
                if (rank > 0 || ranked.Count == 1) byRank.Add(rank);
            byRank.Sort((a, b) =>
            {
                int byGap = Mathf.Abs(a - strongRank).CompareTo(Mathf.Abs(b - strongRank));
                return byGap != 0 ? byGap : b.CompareTo(a);
            });
            return byRank.ConvertAll(rank => ranked[rank]);
        }

        // Whether the walk still opens on the beats before the stronghold with the great plateau at
        // `great`: with a flow that has beats before it, a site is left nearer the way in. Always without one.
        private bool OpensBeforeIt(HighlandSkeleton skeleton, int great, Vector2 wayIn)
        {
            int strongBeat = StrongholdBeat();
            return strongBeat <= 0 || Ranked(skeleton, wayIn).IndexOf(great) > 0;
        }

        // The open tile nearest `site` (within GreatShift tiles, either way) whose square has room
        // for a great plateau.
        private bool TryGreatCentre(RoomStructure structure, Vector2Int site, out Vector2Int centre)
        {
            for (int reach = 0; reach <= GreatShift; reach++)
                for (int y = site.y - reach; y <= site.y + reach; y++)
                    for (int x = site.x - reach; x <= site.x + reach; x++)
                    {
                        if (Mathf.Max(Mathf.Abs(x - site.x), Mathf.Abs(y - site.y)) != reach) continue;
                        centre = new Vector2Int(x, y);
                        if (structure.IsOpen(centre) && FitsGreat(structure, centre)) return true;
                    }
            centre = default;
            return false;
        }

        private bool FitsGreat(RoomStructure structure, Vector2Int centre)
        {
            RectInt bounds = structure.Footprint.Bounds, square = Square(centre, _greatPlateauHalfWidth);
            if (square.xMin < bounds.xMin + 2 || square.yMin < bounds.yMin + 2 || square.xMax > bounds.xMax - 2 || square.yMax > bounds.yMax - 2) return false;
            return !NearAny(structure.Entrances, centre, _greatPlateauHalfWidth + _doorRadius + 2) && !KeepsOut(structure, square);
        }

        private static bool KeepsOut(RoomStructure structure, RectInt square)
        {
            foreach (Vector2Int tile in square.allPositionsWithin)
                if (structure.Has(tile, WorldSite.KeepOut)) return true;
            return false;
        }

        private static bool NearAny(IReadOnlyList<Vector2Int> tiles, Vector2Int centre, int reach)
        {
            foreach (Vector2Int tile in tiles)
                if (Mathf.Max(Mathf.Abs(tile.x - centre.x), Mathf.Abs(tile.y - centre.y)) <= reach) return true;
            return false;
        }

        private static RectInt Square(Vector2Int centre, int half) => new(centre.x - half, centre.y - half, half * 2 + 1, half * 2 + 1);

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

        // Each path's stretches outside the buildings, handed out as Lanes, from the site at its
        // start, then the gullies they dip through as Crossings; built from a stream of their own.
        private void LinePaths(RoomStructure structure, HighlandSkeleton skeleton, List<RectInt> built, RandomStream random)
        {
            if (_features == null || !(_features.Builds(SiteSlot.Lane) || _features.Builds(SiteSlot.Crossing))) return;

            var lanes = new List<WorldSite>();
            foreach ((int a, int b) in skeleton.Paths)
            {
                var stretch = new List<Vector2Int>();
                foreach (Vector2Int tile in CGD.Algorithms.GridLine.Between(skeleton.Nodes[a], skeleton.Nodes[b]))
                {
                    if (structure.Has(tile, RoomTileTags.Walkway) && !built.Exists(spot => spot.Contains(tile))) stretch.Add(tile);
                    else if (stretch.Count > 0)
                    {
                        AddLane(structure, lanes, stretch, built);
                        stretch = new List<Vector2Int>();
                    }
                }
                AddLane(structure, lanes, stretch, built);
            }
            var crossings = new List<WorldSite>();
            foreach (WorldSite lane in lanes) AddCrossings(structure, lane.Path, crossings, built);
            lanes.AddRange(crossings);
            _features.BuildOn(lanes, random.Fork("paths"));
        }

        // Where a stretch dips through a gully: from a bank tile on it, straight along a row or
        // column (Overpass.TryAcross: the banks a level below a deck, the dip between at least its
        // clearance below it) over a dip the stretch itself goes down into, the run from the tile
        // behind the near bank to the tile past the far one (both on the banks' level too), as a
        // Crossing. Each gully once.
        private static void AddCrossings(RoomStructure structure, IReadOnlyList<Vector2Int> stretch, List<WorldSite> crossings, List<RectInt> built)
        {
            var onPath = new HashSet<Vector2Int>(stretch);
            var spans = new HashSet<(Vector2Int, Vector2Int)>();
            foreach (Vector2Int bank in stretch)
                foreach (Vector2Int along in CGD.Algorithms.GridNeighbours.Four)
                {
                    int deck = structure.LevelOf(bank) + 1;
                    if (!Overpass.TryAcross(structure, bank, along, deck, 1, WidestCrossing, out Vector2Int end)) continue;
                    if (!OnBank(structure, bank - along, deck) || !OnBank(structure, end + along, deck) || !DipsUnder(onPath, bank, end, along)) continue;
                    if (!spans.Add(along.x + along.y > 0 ? (bank, end) : (end, bank))) continue;

                    var run = new List<Vector2Int>();
                    for (Vector2Int tile = bank - along; tile != end + along * 2; tile += along) run.Add(tile);
                    crossings.Add(WorldSite.Along(structure, SiteSlot.Crossing, run, built));
                }
        }

        // Whether `tile` is ground on the banks' level, a level under the deck: where a flight's foot stands.
        private static bool OnBank(RoomStructure structure, Vector2Int tile, int deck) => structure.Contains(tile) && structure.LevelOf(tile) == deck - 1;

        // Whether the path goes down into the dip between `bank` and `end`: one of its tiles lies in it.
        private static bool DipsUnder(HashSet<Vector2Int> path, Vector2Int bank, Vector2Int end, Vector2Int along)
        {
            for (Vector2Int tile = bank + along; tile != end; tile += along)
                if (path.Contains(tile)) return true;
            return false;
        }

        // The stretch as a Lane, if it is long enough to stand anything along.
        private static void AddLane(RoomStructure structure, List<WorldSite> lanes, List<Vector2Int> stretch, List<RectInt> built)
        {
            if (stretch.Count >= ShortestLane) lanes.Add(WorldSite.Along(structure, SiteSlot.Lane, stretch, built));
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
