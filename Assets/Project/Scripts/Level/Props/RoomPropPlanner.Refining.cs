using System;
using System.Collections.Generic;
using UnityEngine;
using CGD.Core;

namespace CGD.Level
{
    // Moving one placed prop afterwards (IRefinablePlan), undoing it if the room is worse for it.
    public partial class RoomPropPlanner
    {
        public int MovableCount => _pieces.Count;

        // Moves one piece to a random other spot that suits its placement (its rules, spacing
        // from the others of its kind and a room that stays whole), keeping its prefab. The
        // rest of the plan is untouched, and `undo` puts it all back.
        public bool TryMove(int index, RandomStream random, out Action undo)
        {
            undo = null;
            PlacedPiece piece = _pieces[index];
            RoomPropPlacement placement = piece.Placement;
            PropCandidate origin = piece.Spot;
            PlannedProp before = _planned[piece.PlanIndex];

            // Its own floor is free to move to, so it is let go before a spot is looked for.
            Vacate(placement, origin.Rect);
            if (!TryRelocate(piece, origin, random))
            {
                Reoccupy(placement, origin.Rect, before.Prefab);
                return false;
            }

            PropCandidate destination = piece.Spot;
            undo = () =>
            {
                Vacate(placement, destination.Rect);
                Reoccupy(placement, origin.Rect, before.Prefab);
                piece.Spot = origin;
                _planned[piece.PlanIndex] = before;
            };
            return true;
        }

        private bool TryRelocate(PlacedPiece piece, PropCandidate origin, RandomStream random)
        {
            RoomPropPlacement placement = piece.Placement;
            List<PropCandidate> pool = _rules.Candidates(placement, piece.Size, piece.Zones);
            List<RectInt> others = RectsOfOthers(piece);
            while (pool.Count > 0)
            {
                int pick = random.Range(0, pool.Count);
                PropCandidate spot = pool[pick];
                pool[pick] = pool[pool.Count - 1];
                pool.RemoveAt(pool.Count - 1);

                if (spot.Rect.Equals(origin.Rect) && spot.Rotation == origin.Rotation) continue;
                if (!_rules.Placeable(spot, placement, others) || !_rules.Eligible(spot, placement)) continue;
                if (!placement.Decor && !_structure.TryClaim(TilesOf(spot.Rect), RoomTileTags.Prop)) continue;

                PlannedProp before = _planned[piece.PlanIndex];
                Settle(piece, spot, random);
                if (Obstructed(piece.PlanIndex, 1))
                {
                    Vacate(placement, spot.Rect);
                    _planned[piece.PlanIndex] = before;
                    piece.Spot = origin;
                    continue;
                }
                return true;
            }
            return false;
        }

        // The tiles of the other pieces from the same placement: what its spacing keeps clear of.
        private List<RectInt> RectsOfOthers(PlacedPiece piece)
        {
            var rects = new List<RectInt>();
            foreach (PlacedPiece other in _pieces)
                if (other != piece && other.Placement == piece.Placement) rects.Add(other.Spot.Rect);
            return rects;
        }

        // The piece stands on its new spot, turned and set on it as a freshly placed one would be.
        private void Settle(PlacedPiece piece, PropCandidate spot, RandomStream random)
        {
            RoomPropPlacement placement = piece.Placement;
            if (!placement.Decor)
            {
                if (UsesFill(placement)) _claimed += spot.Rect.width * spot.Rect.height;
                SetHeight(spot.Rect, PropHeights.Of(_planned[piece.PlanIndex].Prefab));
                Changed(spot.Rect);
            }
            float yaw = YawFor(spot, placement, piece.Size, random);
            GameObject prefab = _planned[piece.PlanIndex].Prefab;
            Vector2 position = PositionOf(spot, placement, piece.Size, 1, prefab, random);
            piece.Spot = spot;
            _planned[piece.PlanIndex] = Single(prefab, position, yaw, spot, placement, piece.Size);
            if (!placement.Decor) PropWallClearance.KeepOut(_structure, spot.Rect, _planned, piece.PlanIndex, 1);
        }

        // Lets go of a piece's floor, as when it moves away (a decoration takes none).
        private void Vacate(RoomPropPlacement placement, RectInt rect)
        {
            if (placement.Decor) return;

            _structure.Release(TilesOf(rect), RoomTileTags.Prop);
            if (UsesFill(placement)) _claimed -= rect.width * rect.height;
            Changed(rect);
        }

        // Takes a piece's floor back, known to be free and to keep the room whole, as it was before it moved.
        private void Reoccupy(RoomPropPlacement placement, RectInt rect, GameObject prefab)
        {
            if (placement.Decor) return;

            foreach (Vector2Int tile in rect.allPositionsWithin) _structure.Tag(tile, RoomTileTags.Prop);
            SetHeight(rect, PropHeights.Of(prefab));
            if (UsesFill(placement)) _claimed += rect.width * rect.height;
            Changed(rect);
        }
    }
}
