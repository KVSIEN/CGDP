using System;
using UnityEngine;

namespace CGD.Level
{
    // A castle's crown on the walls standing on a keep (WallKitChoice.CastleOf): the outer walls of
    // the room on it, the walls of its courtyard and of its wall-walks. Each gets a parapet over
    // its top, rising past the roof, and merlons on that with gaps between, a merlon at either end
    // so the corners close. Like the wall, it stands just outside the wall's line, as thick as the
    // wall. A wall too tall for them to fit under the deck above gets none, and so does one at the
    // foot of a stair tower, whose shaft walls rise on from its top.
    internal static class Battlements
    {
        // Metres the parapet rises over the roof's top, and the merlons over the parapet.
        private const float ParapetRise  = 0.5f;
        private const float MerlonHeight = 0.7f;
        // Metres along the wall each merlon and gap aims for.
        private const float MerlonWidth  = 0.9f;

        // `stoneOf` gives the builder a keep's stone is drawn in. `roof`: the ceiling slab's
        // thickness over a wall's top; `ceiling`: how high over the deck's floor the deck above's
        // floor begins, which nothing may reach into.
        public static void Add(LevelLayout layout, LevelWallPlan walls, WallKitChoice kits, Func<LevelKeep, BoxMeshBuilder> stoneOf,
                               float thickness, float roof, float ceiling)
        {
            foreach (LevelWallPlan.Segment segment in walls.Segments)
            {
                if (segment.Shared || kits.CastleOf(segment) is not { } keep) continue;
                if (layout.StairwellAt(WallKitChoice.FloorTile(segment)) is { } stairwell && stairwell.LowerDeck == layout.PlanDeck) continue;
                float parapetTop = segment.Height + roof + ParapetRise;
                if (parapetTop + MerlonHeight > ceiling) continue;
                AddTo(stoneOf(keep), segment, layout.TileSize, thickness, parapetTop);
            }
        }

        private static void AddTo(BoxMeshBuilder stone, LevelWallPlan.Segment segment, float tile, float thickness, float parapetTop)
        {
            Vector3 a = new Vector3(segment.From.x, 0f, segment.From.y) * tile;
            Vector3 b = new Vector3(segment.To.x, 0f, segment.To.y) * tile;
            Vector3 along = b - a;
            float length = along.magnitude;
            if (length < 0.01f) return;

            // Reaching half a thickness past each end, so neighbouring walls' crowns meet at a corner.
            Vector3 dir = along / length;
            Vector3 outward = new(dir.z, 0f, -dir.x);
            Vector3 start = a - dir * (thickness * 0.5f) + outward * (thickness * 0.5f);
            float span = length + thickness;
            Quaternion rotation = Quaternion.LookRotation(dir);

            float bottom = segment.Height;
            stone.AddBox(start + dir * (span * 0.5f) + Vector3.up * ((bottom + parapetTop) * 0.5f),
                         new Vector3(thickness, parapetTop - bottom, span), rotation);

            // An odd number of equal stretches, merlons on the even ones: n merlons, n - 1 gaps.
            int merlons = Mathf.Max(1, Mathf.RoundToInt((span / MerlonWidth + 1f) * 0.5f));
            float width = span / (merlons * 2 - 1);
            float middle = parapetTop + MerlonHeight * 0.5f;
            for (int i = 0; i < merlons; i++)
                stone.AddBox(start + dir * (width * (i * 2 + 0.5f)) + Vector3.up * middle,
                             new Vector3(thickness, MerlonHeight, width), rotation);
        }
    }
}
