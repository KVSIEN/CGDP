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
    // As a world's outside (IPlaceHost) the room's own place is a building on the site farthest
    // from the way in, the first raised as a crag: a keep, a hall, a cottage, furnished as the
    // place. The other sites get a building of the rule's own by chance, or stay open plateaus
    // (a camp, a clearing).
    //
    // Does nothing in a room already raised or sunk anywhere, or one that allows no level above 0.
    [CreateAssetMenu(fileName = "HighlandStructureRule", menuName = "CGD/Level/Structure/Highland")]
    public class HighlandStructureRule : RoomStructureRule, IPlaceHost
    {
        private const RoomTileTags KeepOut = RoomTileTags.NearDoor | RoomTileTags.Centre | RoomTileTags.Structure;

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

        [Header("Buildings")]
        [Tooltip("Smallest and largest inside, in tiles, of the building that holds the room's own place")]
        [SerializeField] private Vector2Int _hostMinSize = new(4, 4);
        [SerializeField] private Vector2Int _hostMaxSize = new(5, 5);
        [Tooltip("What may stand on the other sites, one picked by weight for each that gets one")]
        [SerializeField] private PavilionKind[] _buildings = Array.Empty<PavilionKind>();
        [Tooltip("Chance each other site gets a building; the rest stay open plateaus")]
        [SerializeField, Range(0f, 1f)] private float _buildingChance = 0.5f;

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
            for (int site = 0; site < skeleton.SiteCount; site++)
            {
                if (site == hostSite && place.HasValue && place.Value.Function != null)
                {
                    TryBuilding(structure, skeleton.SiteAt(site), place.Value.Function, place.Value.Layout, null, _hostMinSize, _hostMaxSize, wayIn, built, random);
                    continue;
                }
                if (_buildings.Length == 0 || !random.Chance(_buildingChance)) continue;
                PavilionKind kind = random.PickWeighted(_buildings, k => k != null && k.Function != null ? k.Weight : 0f);
                if (kind != null && kind.Function != null)
                    TryBuilding(structure, skeleton.SiteAt(site), kind.Function, null, kind.Name, kind.MinSize, kind.MaxSize, wayIn, built, random);
            }
            KeepPathsClear(structure, skeleton, built);
        }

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

        // A building centred on the site, as large as it rolls or smaller down to the least, on
        // flat clear ground; its door faces the way in where it can.
        private static void TryBuilding(RoomStructure structure, Vector2Int site, RoomFunction function, RoomLayout layout, string name,
                                        Vector2Int minSize, Vector2Int maxSize, Vector2 wayIn, List<RectInt> built, RandomStream random)
        {
            var min = Vector2Int.Max(Vector2Int.one * BuildingPlan.MinRoomTiles, minSize);
            var max = Vector2Int.Max(min, maxSize);
            var size = new Vector2Int(random.Range(min.x, max.x + 1), random.Range(min.y, max.y + 1));
            for (; size.x >= min.x && size.y >= min.y; size -= Vector2Int.one)
            {
                var spot = new RectInt(site.x - size.x / 2, site.y - size.y / 2, size.x, size.y);
                if (!IsFlatAndClear(structure, spot, built)) continue;
                if (!SiteBuilding.TryBuild(structure, spot, function, layout, name, wayIn, out _)) continue;
                built.Add(spot);
                return;
            }
        }

        private static bool IsFlatAndClear(RoomStructure structure, RectInt spot, List<RectInt> built)
        {
            int level = structure.LevelOf(spot.min);
            foreach (Vector2Int tile in spot.allPositionsWithin)
                if (!structure.IsFree(tile) || structure.Has(tile, KeepOut) || structure.LevelOf(tile) != level) return false;
            var apart = new RectInt(spot.x - 1, spot.y - 1, spot.width + 2, spot.height + 2);
            foreach (RectInt other in built)
                if (apart.Overlaps(other)) return false;
            return true;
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
