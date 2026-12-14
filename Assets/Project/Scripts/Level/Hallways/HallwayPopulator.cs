using System.Collections.Generic;
using UnityEngine;
using CGD.Core;
using CGD.Map;

namespace CGD.Level
{
    // Puts a level's hallway pieces down (HallwayPlanner, HallwayDressing): each backed against
    // its wall as a room's wall furniture is (PropWallClearance.SetBack), on its floor, at the tier
    // of the deeper of the two rooms its way joins, so its loot runs as theirs. Returns what it
    // placed with that connection (or the room a gallery's piece stands in), for the search finds
    // (SearchLootDistributor) to weigh by where the way leads. A piece goes under its deck's Hallways,
    // or a gallery's under its room (LevelHierarchy).
    public static class HallwayPopulator
    {
        // How far a hallway piece one tile deep with nothing solid to measure moves toward its wall,
        // in tiles; a solid one goes flush against it (PropWallClearance.SetBack).
        private const float UnmeasuredSetBack = 0.3f;
        // A corridor's walls stand wholly outside its floor (LevelWallBuilder): their face is on the tile's edge.
        private const float OwnWallInset = 0f;

        public static List<(MapConnection Connection, LevelRoom Room, GameObject Placed)> Place(HallwayDressing dressing, LevelLayout layout,
                                                                                 LevelBuildSettings settings, LevelHierarchy hierarchy, Seed seed)
        {
            var placed = new List<(MapConnection, LevelRoom, GameObject)>();
            if (dressing == null) return placed;

            List<HallwaySpot> spots = HallwayPlanner.Plan(layout, dressing.Density, seed.Derive("spots"));
            RandomStream picks = seed.Derive("prefabs").Stream();
            for (int i = 0; i < spots.Count; i++)
            {
                HallwaySpot spot = spots[i];
                GameObject prefab = dressing.PrefabFor(spot.Kind, picks);
                if (prefab == null) continue;

                Vector2 at = spot.Tile + Vector2.one * 0.5f
                           + (Vector2)spot.Wall * SetBack(prefab);
                var local = new Vector3(at.x * layout.TileSize, layout.FloorHeight(spot.Deck, spot.Tile) + spot.Lift, at.y * layout.TileSize);
                Transform level = hierarchy.Level;
                Quaternion facing = level.rotation * Quaternion.Euler(0f, PropHalves.YawOf(-spot.Wall), 0f);
                Transform parent = spot.Room != null ? hierarchy.Room(spot.Room) : hierarchy.Hallways(spot.Deck);
                GameObject piece = Object.Instantiate(prefab, level.TransformPoint(local), facing, parent);

                int tier = spot.Room != null ? Mathf.Max(1, spot.Room.Node.EffectiveTier) : TierOf(layout, spot.Connection);
                PlacedObjects.Prepare(piece, seed.Derive("placed").Derive(i), settings.LootLuckFor(tier), tier,
                                      spot.Room?.Faction?.ResourceLean);
                placed.Add((spot.Connection, spot.Room, piece));
            }
            return placed;
        }

        private static int TierOf(LevelLayout layout, MapConnection connection)
        {
            int tier = 1;
            if (connection == null) return tier;
            if (layout.Rooms.TryGetValue(connection.A, out LevelRoom a)) tier = Mathf.Max(tier, a.Node.EffectiveTier);
            if (layout.Rooms.TryGetValue(connection.B, out LevelRoom b)) tier = Mathf.Max(tier, b.Node.EffectiveTier);
            return tier;
        }

        // Flush against its wall when it has a back to measure.
        private static float SetBack(GameObject prefab) =>
            PropReach.TryGetBehindOrigin(prefab, out float behind) ? PropWallClearance.SetBack(behind, OwnWallInset) : UnmeasuredSetBack;
    }
}
