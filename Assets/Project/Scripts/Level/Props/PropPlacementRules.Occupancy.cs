using System.Collections.Generic;
using UnityEngine;

namespace CGD.Level
{
    // Whether a spot is still placeable as props go down: free floor, spacing, bare ground and access.
    internal sealed partial class PropPlacementRules
    {
        // What changes as props go down: free floor, spacing and access. A decoration only needs
        // to keep off pillars and props.
        internal bool Placeable(PropCandidate candidate, RoomPropPlacement placement, List<RectInt> own)
        {
            RectInt rect = candidate.Rect;
            for (int y = rect.yMin; y < rect.yMax; y++)
                for (int x = rect.xMin; x < rect.xMax; x++)
                {
                    var tile = new Vector2Int(x, y);
                    if (placement.Decor && !placement.Area ? _structure.Has(tile, SightBlocking.Tiles) : !_structure.IsFree(tile)) return false;
                }

            // An area is a patch of its own: apart from every other one.
            if (placement.Area)
                foreach (RectInt other in _areas)
                    if (PropGrid.TileDistance(rect, other) <= 1) return false;

            foreach (RectInt other in own)
                if (PropGrid.TileDistance(rect, other) <= placement.Spacing) return false;

            if (placement.MinEmpty > 0 && !IsBare(rect, placement.MinEmpty)) return false;
            return placement.Decor || placement.Clearance == 0 || ClearanceIsOpen(candidate, placement.Clearance);
        }

        // Whether no prop or pillar stands within `reach` tiles round a rectangle, in its own zone:
        // what stands behind a wall doesn't furnish this room.
        private bool IsBare(RectInt rect, int reach)
        {
            int zone = _structure.ZoneOf(rect.min);
            for (int y = rect.yMin - reach; y < rect.yMax + reach; y++)
                for (int x = rect.xMin - reach; x < rect.xMax + reach; x++)
                {
                    var tile = new Vector2Int(x, y);
                    if (_structure.ZoneOf(tile) == zone && _structure.Has(tile, RoomTileTags.Prop | RoomTileTags.Structure)) return false;
                }
            return true;
        }

        // Whether a barrier-like prop would face the way its sightline runs.
        internal bool Eligible(PropCandidate candidate, RoomPropPlacement placement)
        {
            if (placement.Facing != PropFacing.AcrossSightline) return true;

            (int alongX, int alongY) = _sight.Runs(candidate.Rect.min);
            bool facesX = candidate.Rotation % 2 == 1;
            return alongX == alongY || facesX == (alongX > alongY);
        }

        private bool ClearanceIsOpen(PropCandidate candidate, int depth)
        {
            Vector2Int forward = candidate.Forward;
            PropGrid.SideSpan(candidate.Rect, forward, out Vector2Int first, out Vector2Int along, out int length);
            for (int i = 0; i < length; i++)
            {
                Vector2Int tile = first + along * i;
                for (int step = 0; step < depth; step++)
                {
                    Vector2Int next = tile + forward;
                    if (!_structure.CanStep(tile, next)
                        || _structure.Has(next, RoomTileTags.Structure | RoomTileTags.Prop)) return false;
                    tile = next;
                }
            }
            return true;
        }
    }
}
