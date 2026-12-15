using System.Collections.Generic;
using CGD.Core;
using UnityEngine;

namespace CGD.Level
{
    // A building of several rooms off a hall, walled and roofed (a BuildingPlan: BIO's keep from
    // its castle plan), standing on the middle of the site with its door toward the way in. As a
    // host, the room's place takes the room across the far end of its hall (BuildingHosting).
    //
    // With a Terrace Rise, it stands raised on a terrace of its own footprint and a deck in front
    // of its door (a keep on its motte): its walls reach down to the ground, a flight climbs from
    // the ground onto the middle of the deck's front, and the door opens onto the deck. The deck
    // is open ground up there, guarded round its edge, the one way in being the stairs. The
    // terrace and the building go up together or not at all (tried on a copy of the room first).
    [CreateAssetMenu(fileName = "PlanBuildingFeature", menuName = "CGD/Level/Worlds/Features/Plan Building")]
    public class PlanBuildingFeature : WorldFeature
    {
        [SerializeField] private BuildingPlan _plan;
        [Tooltip("Smallest and largest outside, in tiles; tried from as large as it rolls down to the least")]
        [SerializeField] private Vector2Int _minSize = new(6, 6);
        [SerializeField] private Vector2Int _maxSize = new(7, 7);

        [Header("Terrace")]
        [Tooltip("Levels (a metre each) the building stands over the ground on its terrace, a step each on the flight up. 0 = on the ground, as before; 2 or more is too high to mantle, so the stairs are the way up")]
        [SerializeField] private IntRange _terraceRise = new(0, 0);
        [Tooltip("Tiles of open deck in front of the door on the terrace, as wide as the building")]
        [SerializeField, Min(1)] private int _deckDepth = 2;
        [Tooltip("What stands round the deck's edge: a parapet (HalfWall, low cover) or a railing")]
        [SerializeField] private LedgeGuard _deckGuard = LedgeGuard.HalfWall;

        public override bool CanHost => _plan != null;

        public override bool TryBuild(WorldSite site, HostedPlace? place, RandomStream random)
        {
            if (_plan == null) return false;

            var planner = new BuildingLayoutPlanner(_plan);
            // Drawn only for a terrace, so buildings on the ground draw as they did before terraces.
            int rise = _terraceRise.Max > 0 ? _terraceRise.Evaluate(random) : 0;
            foreach (Vector2Int size in SiteSize.DownFrom(SiteSize.Roll(_minSize, _maxSize, random), _minSize))
                foreach (Vector2Int front in SiteBuilding.FrontsToward(site.Middle(size), site.WayIn))
                {
                    // The terrace and the flight up its front centred together, so the stairs fit on the site too.
                    RectInt ground = rise > 0 ? Trimmed(site.Middle(Lengthened(size, front, _deckDepth + rise + 1)), front, rise + 1) : site.Middle(size);
                    RectInt spot = rise > 0 ? Trimmed(ground, front, _deckDepth) : ground;
                    if (!site.IsFlatAndClear(ground)) continue;

                    BuildingBlueprint blueprint = planner.Plan(spot, front, random);
                    if (blueprint == null) continue;
                    if (place.HasValue && place.Value.Function != null && !BuildingHosting.TryHostInBackRoom(blueprint, place.Value)) continue;
                    if (rise <= 0)
                    {
                        if (!SiteBuilding.OpensOntoItsLevel(site.Structure, spot, blueprint)) continue;
                        if (!BuildingBlueprintWriter.Write(site.Structure, blueprint, shell: true, keepRoutesOpen: false)) continue;
                        site.AddBuilt(spot);
                        return true;
                    }
                    if (!TryOnTerrace(site, ground, spot, front, rise, blueprint, out RectInt flight)) continue;
                    site.AddBuilt(ground);
                    site.AddBuilt(flight);
                    return true;
                }
            return false;
        }

        // The terrace (`ground`: the building's spot and its deck) raised `rise` levels with a
        // flight up the deck's front, then the building on it: on a copy of the room first, and
        // only here when both stood there. `flight`: the ground the flight takes.
        private bool TryOnTerrace(WorldSite site, RectInt ground, RectInt spot, Vector2Int front, int rise, BuildingBlueprint blueprint,
                                  out RectInt flight)
        {
            StairFlight stairs = RaisedFeature.FlightUp(ground, front, rise);
            flight = RaisedFeature.FlightGround(stairs, front);
            if (!site.InBounds(flight) || !site.IsFlatAndClear(flight)) return false;
            if (!site.Structure.AllowsFloor(site.Structure.LevelOf(ground.min) + rise)) return false;

            if (!Raise(site.Structure.Copy(), ground, spot, stairs, rise, blueprint)) return false;
            return Raise(site.Structure, ground, spot, stairs, rise, blueprint);
        }

        private bool Raise(RoomStructure structure, RectInt ground, RectInt spot, StairFlight stairs, int rise, BuildingBlueprint blueprint)
        {
            var tiles = new List<Vector2Int>(ground.width * ground.height);
            foreach (Vector2Int tile in ground.allPositionsWithin) tiles.Add(tile);
            int level = structure.LevelOf(ground.min) + rise;
            var terrace = new ElevatedArea(ElevationKind.Island, level, tiles, new[] { stairs }, LedgeGuards.All(_deckGuard));
            if (!structure.TryAddElevationOn(terrace)) return false;
            return SiteBuilding.OpensOntoItsLevel(structure, spot, blueprint)
                && BuildingBlueprintWriter.Write(structure, blueprint, shell: true, keepRoutesOpen: false);
        }

        // `size` with `tiles` more toward `front`.
        private static Vector2Int Lengthened(Vector2Int size, Vector2Int front, int tiles) =>
            front.x != 0 ? new Vector2Int(size.x + tiles, size.y) : new Vector2Int(size.x, size.y + tiles);

        // `rect` without its `tiles` rows along the side facing `front`: the terrace without the
        // flight before it, the building's spot without the deck.
        private static RectInt Trimmed(RectInt rect, Vector2Int front, int tiles)
        {
            if (front == Vector2Int.right) return new RectInt(rect.x, rect.y, rect.width - tiles, rect.height);
            if (front == Vector2Int.left)  return new RectInt(rect.x + tiles, rect.y, rect.width - tiles, rect.height);
            if (front == Vector2Int.up)    return new RectInt(rect.x, rect.y, rect.width, rect.height - tiles);
            return new RectInt(rect.x, rect.y + tiles, rect.width, rect.height - tiles);
        }
    }
}
