using System;
using System.Collections.Generic;
using UnityEngine;

namespace CGD.Level
{
    // Which kit each wall of a deck wears. A wall wears its room's kit (a corridor's: the default),
    // but a wall standing on a castle keep belongs to the world the keep stands in, wearing the kit
    // of the outdoor room under it (LevelKeep.Lower): a room on a keep wears that kit on its
    // outside faces and its own inside; a corridor on a keep (its courtyard, its porch) or on a
    // stair tower's link to it (its wall-walks, LevelLayout.CastleAt) wears that kit on both faces.
    public sealed class WallKitChoice
    {
        private readonly LevelLayout _layout;
        private readonly Func<LevelRoom, WallKit> _kitFor;
        private readonly Dictionary<LevelRoom, LevelKeep> _keepUnder = new();

        // `layout`: the deck's view; `kitFor`: a room's own kit (null room = a corridor's).
        public WallKitChoice(LevelLayout layout, Func<LevelRoom, WallKit> kitFor)
        {
            _layout = layout;
            _kitFor = kitFor;
        }

        // The kit of a room's own walls, and of its doorways' frames.
        public WallKit For(LevelRoom room) => _kitFor(room);

        // The kit facing the segment's floor (on both faces, unless Outside says otherwise).
        public WallKit Inside(LevelWallPlan.Segment segment) =>
            segment.Room == null && CastleOf(segment) is { } keep ? _kitFor(keep.Lower) : _kitFor(segment.Room);

        // The kit on the face away from the segment's floor where it differs from Inside: a keep
        // room's outside walls. Null for every other wall, and for a half shared with the room
        // behind (that room dresses its own side).
        public WallKit Outside(LevelWallPlan.Segment segment)
        {
            if (segment.Room == null || segment.Shared || KeepUnder(segment.Room) is not { } keep) return null;
            WallKit outside = _kitFor(keep.Lower);
            return outside != _kitFor(segment.Room) ? outside : null;
        }

        // The keep whose castle the segment's wall belongs to: its room's keep, or for a corridor's
        // wall, the keep under its floor, else the keep whose stair tower or wall-walk it is
        // (LevelLayout.CastleAt). Null for every other wall.
        public LevelKeep CastleOf(LevelWallPlan.Segment segment)
        {
            if (segment.Room != null) return KeepUnder(segment.Room);
            Vector2Int tile = FloorTile(segment);
            return _layout.KeepAt(_layout.PlanDeck - 1, tile) ?? _layout.CastleAt(_layout.PlanDeck, tile);
        }

        // The keep any of a room's tiles stands on (a room hanging partly off its keep still
        // belongs to it), looked up once per room.
        private LevelKeep KeepUnder(LevelRoom room)
        {
            if (_keepUnder.TryGetValue(room, out LevelKeep keep)) return keep;
            foreach (Vector2Int tile in room.Footprint.Tiles)
                if ((keep = _layout.KeepAt(room.Deck - 1, tile)) != null) break;
            return _keepUnder[room] = keep;
        }

        // The tile just inside the segment's middle: the plan keeps the floor on a wall's left.
        internal static Vector2Int FloorTile(LevelWallPlan.Segment segment)
        {
            Vector2 along = (segment.To - segment.From).normalized;
            Vector2 inside = (segment.From + segment.To) * 0.5f + new Vector2(-along.y, along.x) * 0.25f;
            return new Vector2Int(Mathf.FloorToInt(inside.x), Mathf.FloorToInt(inside.y));
        }
    }
}
