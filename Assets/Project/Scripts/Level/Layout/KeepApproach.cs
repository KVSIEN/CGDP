using System;
using System.Collections.Generic;
using UnityEngine;

namespace CGD.Level
{
    // The ways up a keep's face from the outdoor room it stands in (DeckLinkBuilder.TryClimbKeep),
    // grandest first (Shapes): a stair straight at the keep, three tiles wide, a level a tile, with
    // a landing half way where the floor is deep enough (Gallery.Approach); the same a tile wide;
    // else the stair along the keep's face (ThroughRoomEntrance). Each arrives at the deck above's
    // floor on the gate's tile, against the keep. Pure, from the floor plan alone.
    internal static class KeepApproach
    {
        // The approaches tried, in order: width in tiles, and whether it has a landing.
        private static readonly (int width, bool landing)[] Shapes = { (3, true), (3, false), (1, true), (1, false) };

        // How many shapes For tries: every approach, then the stair along the face.
        public static int ShapeCount => Shapes.Length + 1;

        // The way up of shape `shape` (ShapeCount) onto `gate`, a tile of `footprint` against the
        // keep (toward `wall`), `levels` up; null when it doesn't fit: a tile off the floor plan,
        // the row it arrives on not all against the keep (`isKeep`), or the floor left in pieces.
        public static Gallery For(int shape, RoomFootprint footprint, Vector2Int gate, Vector2Int wall, int levels,
                                  Func<Vector2Int, bool> isKeep, Vector2 prefer)
        {
            if (shape >= Shapes.Length) return ThroughRoomEntrance.GalleryFor(footprint, gate, wall, levels, prefer);
            (int width, bool landing) = Shapes[shape];
            return Straight(footprint, gate, wall, levels, width, landing, isKeep);
        }

        private static Gallery Straight(RoomFootprint footprint, Vector2Int gate, Vector2Int wall, int levels, int width, bool landing,
                                        Func<Vector2Int, bool> isKeep)
        {
            var along = new Vector2Int(-wall.y, wall.x);
            var top = new List<Vector2Int>(width);
            for (int i = -(width / 2); i < width - width / 2; i++) top.Add(gate + along * i);
            foreach (Vector2Int tile in top)
                if (!footprint.Contains(tile) || footprint.Contains(tile + wall) || !isKeep(tile + wall)) return null;

            Gallery stair = Gallery.Approach(levels, wall, top, landing);
            if (stair == null) return null;
            foreach (Vector2Int tile in stair.Solid)
                if (!footprint.Contains(tile)) return null;
            foreach (Vector2Int foot in stair.Feet)
                if (!footprint.Contains(foot)) return null;
            return footprint.StaysWholeWithout(stair.Solid) ? stair : null;
        }
    }
}
