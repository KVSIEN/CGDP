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

        public override void Apply(RoomStructure structure, RandomStream random) => Build(structure, random, null);

        public bool CanHost => true;

        public void Apply(RoomStructure structure, RandomStream random, HostedPlace place) => Build(structure, random, place);

        private void Build(RoomStructure structure, RandomStream random, HostedPlace? place)
        {
            int highest = HighestFloor(structure);
            if (structure.HasElevation || highest <= 0) return;

            RectInt bounds = structure.Footprint.Bounds;
            HighlandSkeleton skeleton = HighlandSkeleton.Lay(bounds, structure.Entrances, tile => structure.IsOpen(tile),
                                                             _sites.Evaluate(random), _siteSpacing, _edge, _loops, random);
            var heights = new HighlandHeights(_shape, bounds, structure.Contains);
            Vector2 wayIn = WorldSite.WayInto(structure);
            int great = GreatSite(ref skeleton, structure, wayIn, random);
            int hostSite = FarthestSite(skeleton, wayIn);
            HighlandLand land = heights.Build(skeleton, random.Range(0, int.MaxValue), highest, _plateauRadius, _doorRadius,
                                              Crags(skeleton, hostSite, great, random), great, _greatPlateauHalfWidth);
            if (!structure.TrySetGround(tile => land.Levels[heights.IndexOf(tile)], land.Relief)) return;

            var built = new List<RectInt>();
            for (int index = 0; index < skeleton.SiteCount; index++)
            {
                // A crag's top reaches a tile past its plateau; features only build where it is flat.
                WorldSite site = index == great
                    ? WorldSite.Area(structure, SiteSlot.Grounds, Square(skeleton.SiteAt(index), _greatPlateauHalfWidth), wayIn, built)
                    : WorldSite.Round(structure, SiteSlot.Plot, skeleton.SiteAt(index), _plateauRadius + 1, wayIn, built);
                if (index == hostSite && place.HasValue && place.Value.Function != null) Host(site, place.Value, random);
                else if (PickFeature(site.Slot, random, hostsOnly: false) is WorldFeature feature) site.TryBuild(feature, null, random);
            }
            KeepPathsClear(structure, skeleton, built);
            LinePaths(structure, skeleton, built, random);
        }

        // The place on its site: built by a feature that can host it, or else as a one-room building.
        private void Host(WorldSite site, HostedPlace place, RandomStream random)
        {
            WorldFeature feature = PickFeature(site.Slot, random, hostsOnly: true);
            if (feature != null && site.TryBuild(feature, place, random)) return;
            site.TryMiddleBuilding(place.Function, place.Layout, null, _hostMinSize, _hostMaxSize, random);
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

            var order = new List<int>(skeleton.SiteCount);
            for (int site = 0; site < skeleton.SiteCount; site++) order.Add(site);
            HighlandSkeleton sites = skeleton;
            order.Sort((a, b) => (sites.SiteAt(b) - wayIn).sqrMagnitude.CompareTo((sites.SiteAt(a) - wayIn).sqrMagnitude));
            foreach (int site in order)
            {
                if (!TryGreatCentre(structure, skeleton.SiteAt(site), out Vector2Int centre)) continue;
                skeleton = skeleton.ClearedRound(site, centre, _greatPlateauHalfWidth + _plateauRadius + 2, _loops, out int kept);
                return kept;
            }
            return -1;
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
