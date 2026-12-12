using System.Collections.Generic;
using CGD.Algorithms;
using CGD.Core;
using UnityEngine;

namespace CGD.Level
{
    // Where a room's ground cover grows (GroundCoverProfile): over its rolling ground (or, for a
    // profile of Outdoor Floor, any of its floor: the caller hands it only outdoor rooms), thick
    // in some patches and thin in others (a noise), thinned beside the paths and kept off them,
    // off steep ground, out of buildings and off anything standing; with a Wall Reach, only near
    // the room's walls and what is built in it, thinning away from them. Plain C#: the heights come from the
    // caller, so it is the same whatever draws it.
    public static class GroundCoverPlanner
    {
        // Kept bare: the paths, anything standing on its tile, a closed-off chamber.
        private const RoomTileTags Bare = RoomTileTags.Walkway | RoomTileTags.Structure | RoomTileTags.Prop | RoomTileTags.Enclosed;
        // How far either side a point's slope is read, in tiles.
        private const float SlopeReach = 0.15f;

        public readonly struct Tuft
        {
            public Tuft(Vector3 position, float turn, float scale)
            {
                Position = position;
                Turn     = turn;
                Scale    = scale;
            }

            // In the level's space, metres: x and z across the floor plan, y the ground under it.
            public Vector3 Position { get; }
            // Degrees about the vertical.
            public float   Turn     { get; }
            // Times its element's own size.
            public float   Scale    { get; }
        }

        // `groundHeight`: metres at a point of the floor plan (tile units). `grows`: the ground tiles
        // it covers (null = all of them; a room's own world's, not a pocket's of another). Needs the
        // zones assigned (buildings are known by their roofs).
        public static List<Tuft> Plan(RoomStructure structure, float tileSize, System.Func<Vector2, float> groundHeight,
                                      GroundCoverProfile profile, RandomStream random, System.Func<Vector2Int, bool> grows = null)
        {
            var tufts = new List<Tuft>();
            if (structure == null || profile == null) return tufts;
            bool rolling = profile.Ground == GroundCoverGround.RollingGround;
            if (rolling && !structure.HasGround) return tufts;

            INoise2D patches = new SimplexNoise((int)(random.NextULong() & 0x7fffffff));
            foreach (Vector2Int tile in structure.Footprint.Tiles)
            {
                if (rolling ? !structure.IsGround(tile) : !structure.Contains(tile)) continue;
                if (grows != null && !grows(tile)) continue;
                if (structure.Has(tile, Bare) || structure.IsRoofed(tile)) continue;
                float density = Density(structure, tile, patches, profile) * NearWalls(structure, tile, profile.WallReach);
                int count = Mathf.FloorToInt(profile.TuftsPerTile * density + random.Value);
                for (int i = 0; i < count; i++)
                {
                    var point = new Vector2(tile.x + random.Value, tile.y + random.Value);
                    if (Slope(point, tileSize, groundHeight) > profile.Steepest) continue;
                    var position = new Vector3(point.x * tileSize, groundHeight(point), point.y * tileSize);
                    tufts.Add(new Tuft(position, random.Range(0f, 360f), profile.Scale.Evaluate(random)));
                }
            }
            return tufts;
        }

        // The patch's share, halved beside a path.
        private static float Density(RoomStructure structure, Vector2Int tile, INoise2D patches, GroundCoverProfile profile)
        {
            float patch = patches.Sample(tile.x / profile.PatchSize, tile.y / profile.PatchSize) * 0.5f + 0.5f;
            float density = Mathf.Lerp(profile.Thinnest, 1f, Mathf.Clamp01(patch));
            foreach (Vector2Int side in GridNeighbours.Four)
                if (structure.Has(tile + side, RoomTileTags.Walkway)) return density * 0.5f;
            return density;
        }

        // 1 beside a wall (or anything built), less each tile further out, 0 past `reach`; 1
        // everywhere with no reach.
        private static float NearWalls(RoomStructure structure, Vector2Int tile, int reach)
        {
            if (reach <= 0) return 1f;
            for (int ring = 1; ring <= reach; ring++)
                for (int x = -ring; x <= ring; x++)
                    for (int y = -ring; y <= ring; y++)
                    {
                        if (Mathf.Max(Mathf.Abs(x), Mathf.Abs(y)) != ring) continue;
                        Vector2Int near = tile + new Vector2Int(x, y);
                        if (!structure.Contains(near) || structure.Has(near, RoomTileTags.Structure))
                            return 1f - (ring - 1f) / reach;
                    }
            return 0f;
        }

        // 1 - the surface's upward facing at a point, from the heights a little either side.
        private static float Slope(Vector2 point, float tileSize, System.Func<Vector2, float> groundHeight)
        {
            float run = 2f * SlopeReach * tileSize;
            float alongX = (groundHeight(point + Vector2.right * SlopeReach) - groundHeight(point - Vector2.right * SlopeReach)) / run;
            float alongZ = (groundHeight(point + Vector2.up * SlopeReach) - groundHeight(point - Vector2.up * SlopeReach)) / run;
            return 1f - new Vector3(-alongX, 1f, -alongZ).normalized.y;
        }
    }
}
