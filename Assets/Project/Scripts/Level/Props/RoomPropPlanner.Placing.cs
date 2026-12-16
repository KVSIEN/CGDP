using System;
using System.Collections.Generic;
using UnityEngine;
using CGD.Core;

namespace CGD.Level
{
    // Placing the chosen props: claiming tiles, turning, setting back and emitting the planned pieces.
    public partial class RoomPropPlanner
    {
        private bool TryPlace(PropCandidate candidate, RoomPropPlacement placement, Vector2Int size, List<RectInt> own, ICollection<int> zones)
        {
            int firstPlanned = _planned.Count;
            GameObject sized = PropSizing.Roll(placement, size, _structure.WallHeight, _random);
            if (placement.Decor || placement.Area)
            {
                Emit(candidate, placement, size, sized);
                own.Add(candidate.Rect);
                if (placement.Area) _areas.Add(candidate.Rect);
                Record(candidate, placement, size, zones, firstPlanned);
                return true;
            }

            Vector2Int needed = PropSizing.FootprintFor(placement, sized, size);
            if (needed != size && TryClaimLarger(ref candidate, placement, needed, own, zones)) size = needed;
            else
            {
                // No room for a size that needs more floor: the listed one stands there instead.
                if (needed != size) sized = PropSizing.ListedFor(placement, sized);
                if (!_structure.TryClaim(TilesOf(candidate.Rect), RoomTileTags.Prop)) return false;
            }

            Emit(candidate, placement, size, sized);
            PropWallClearance.KeepOut(_structure, candidate.Rect, _planned, firstPlanned, _planned.Count - firstPlanned);
            // Still into something kept clear of (a pillar, a 45° wall, a ledge): not this spot.
            if (Obstructed(firstPlanned, _planned.Count - firstPlanned))
            {
                _planned.RemoveRange(firstPlanned, _planned.Count - firstPlanned);
                _structure.Release(TilesOf(candidate.Rect), RoomTileTags.Prop);
                return false;
            }
            ReserveAccess(candidate, placement.Clearance);
            if (placement.MarksRoute) MarkRoute(candidate);
            SetHeight(candidate.Rect, TallestSince(firstPlanned));
            Changed(candidate.Rect);
            own.Add(candidate.Rect);
            _selector.NotePlaced(candidate.Rect.center);
            if (UsesFill(placement)) _claimed += candidate.Rect.width * candidate.Rect.height;
            Record(candidate, placement, size, zones, firstPlanned);
            return true;
        }

        // For a size that needs more floor than its placement gives: moves the candidate to a spot
        // of that footprint over the same tiles that suits the placement and claims it.
        private bool TryClaimLarger(ref PropCandidate candidate, RoomPropPlacement placement, Vector2Int size, List<RectInt> own,
                                    ICollection<int> zones)
        {
            foreach (PropCandidate larger in PropSizing.Covering(candidate, size))
            {
                int tiles = larger.Rect.width * larger.Rect.height;
                if (!placement.Required && OverFill(placement, tiles, zones)) return false;
                if (!_rules.Suits(larger, placement, size, checkLattice: false, zones) || !_rules.Placeable(larger, placement, own)) continue;
                if (!_structure.TryClaim(TilesOf(larger.Rect), RoomTileTags.Prop)) continue;

                candidate = larger;
                return true;
            }
            return false;
        }

        // A prop that went down as one entry of the plan, from a placement that allows it, may be moved later.
        private void Record(PropCandidate candidate, RoomPropPlacement placement, Vector2Int size, ICollection<int> zones, int firstPlanned)
        {
            if (_recordsPieces && _planned.Count - firstPlanned == 1)
                _pieces.Add(new PlacedPiece(placement, size, zones, candidate, firstPlanned));
        }

        private static List<Vector2Int> TilesOf(RectInt rect)
        {
            var tiles = new List<Vector2Int>(rect.width * rect.height);
            foreach (Vector2Int tile in rect.allPositionsWithin) tiles.Add(tile);
            return tiles;
        }

        // The tallest of the props planned from `first` on: the pieces one placement just put on its
        // tiles (a pile, a group and its members). Infinite when it put none down.
        private float TallestSince(int first)
        {
            if (first >= _planned.Count) return float.PositiveInfinity;

            float tallest = 0f;
            for (int i = first; i < _planned.Count; i++) tallest = Mathf.Max(tallest, PropHeights.Of(_planned[i].Prefab));
            return tallest;
        }

        // How tall what stands on a prop's tiles is, before what can be seen across them is measured again.
        private void SetHeight(RectInt rect, float height)
        {
            foreach (Vector2Int tile in rect.allPositionsWithin) _structure.SetPropHeight(tile, height);
        }

        // Floor props stand on changed: what can be seen across it is measured again.
        private void Changed(RectInt rect)
        {
            _sight.Refresh(rect);
            _coverSight.Refresh(rect);
            _visibility?.Invalidate(rect);
            _coverVisibility?.Invalidate(rect);
        }

        // Decorations take no floor, and a feature that grows with the room is part of its plan.
        // An area only marks floor out for what goes in it.
        private static bool UsesFill(RoomPropPlacement placement) => !placement.Decor && !placement.GrowsWithRoom && !placement.Area;

        // Whether `tiles` more floor for the placement would take it over its share. One with Each
        // Zone is held to the zone's own share (Areas hands it one zone at a time), not the room's:
        // in a building of many small rooms the first rooms' furniture would otherwise use up the
        // room's share and leave the last ones with nothing of what every room should get.
        private bool OverFill(RoomPropPlacement placement, int tiles, ICollection<int> zones)
        {
            if (!UsesFill(placement)) return false;
            if (placement.EachZone && zones != null && zones.Count == 1)
                return ClaimedIn(zones) + tiles > Mathf.FloorToInt(FloorTiles(zones) * _fillShare);
            return _claimed + tiles > _fillCap;
        }

        private int ClaimedIn(ICollection<int> zones)
        {
            int claimed = 0;
            foreach (Vector2Int tile in _structure.Footprint.Tiles)
                if (zones.Contains(_structure.ZoneOf(tile)) && _structure.Has(tile, RoomTileTags.Structure | RoomTileTags.Prop)) claimed++;
            return claimed;
        }

        private void ReserveAccess(PropCandidate candidate, int depth)
        {
            Vector2Int forward = candidate.Forward;
            PropPlacementRules.SideSpan(candidate.Rect, forward, out Vector2Int first, out Vector2Int along, out int length);
            for (int i = 0; i < length; i++)
                for (int step = 1; step <= depth; step++)
                    _structure.Tag(first + along * i + forward * step, RoomTileTags.Access);
        }

        // The row of floor in front of a door-like prop: where its traffic comes out.
        private void MarkRoute(PropCandidate candidate)
        {
            Vector2Int forward = candidate.Forward;
            PropPlacementRules.SideSpan(candidate.Rect, forward, out Vector2Int first, out Vector2Int along, out int length);
            for (int i = 0; i < length; i++) _routes.Mark(first + along * i + forward);
        }

        // `size`: the footprint it was given, across and front to back (before turning).
        // `sized`: the size of prop rolled for it, null when its placement has none.
        private void Emit(PropCandidate candidate, RoomPropPlacement placement, Vector2Int size, GameObject sized)
        {
            bool single = size == Vector2Int.one;
            float yaw = YawFor(candidate, placement, size, _random);

            int pile = single && !placement.HasMembers ? Mathf.Clamp(placement.Pile.Evaluate(_random), 1, MaxPile) : 1;
            // A bigger or smaller size stands alone: it takes the floor a pile would have.
            if (PropSizing.IsVariant(placement, sized)) pile = 1;
            Vector2 position = PositionOf(candidate, placement, size, pile, sized, _random);

            if (pile == 1)
            {
                if (placement.Prefabs != null && placement.Prefabs.Length > 0)
                {
                    GameObject prefab = sized != null ? sized : _random.Pick(placement.Prefabs);
                    _planned.Add(Single(prefab, position, yaw, candidate, placement, size));
                }
                if (placement.HasMembers) EmitMembers(placement, position, yaw, candidate.Rect, PropSizing.MemberShift(placement, sized));
                return;
            }

            var quarters = new List<Vector2>(Quarters);
            _random.Shuffle(quarters);
            for (int i = 0; i < pile; i++)
            {
                float turn = _random.Range(-PileTurn, PileTurn);
                _planned.Add(new PlannedProp(_random.Pick(placement.Prefabs), position + quarters[i] * PileOffset, yaw + turn,
                                             candidate.Rect, placement.Decor));
            }
        }

        // A group's members, turned with it about its middle; each comes in by its chance.
        private void EmitMembers(RoomPropPlacement placement, Vector2 position, float yaw, RectInt tiles, Vector2 shift)
        {
            float turn = yaw * Mathf.Deg2Rad;
            var front = new Vector2(Mathf.Sin(turn), Mathf.Cos(turn));
            var right = new Vector2(front.y, -front.x);
            foreach (PropMember member in placement.Members)
            {
                if (member == null || member.Prefabs == null || member.Prefabs.Length == 0) continue;
                if (member.Chance < 1f && !_random.Chance(member.Chance)) continue;

                Vector2 offset = PropSizing.Shifted(member.Offset, shift);
                Vector2 at = position + right * offset.x + front * offset.y;
                _planned.Add(new PlannedProp(_random.Pick(member.Prefabs), at, yaw + member.Yaw, tiles, placement.Decor));
            }
        }

        // Loose clutter takes any angle (searchable clutter one whose front is clear of walls,
        // PropPlacementRules.OpenFacing); everything else its candidate's quarter turn.
        // Diagonal: its quarter turn and 45° more. AgainstDiagonal: straight out from the angled wall beside it.
        private float YawFor(PropCandidate candidate, RoomPropPlacement placement, Vector2Int size, RandomStream random)
        {
            if (PropPlacementRules.HasFreeYaw(placement, size))
            {
                float yaw = random.Range(0f, 360f);
                return _rules.IsSearchable(placement) ? _rules.OpenFacing(candidate.Rect.min, yaw) : yaw;
            }
            if (placement.Facing == PropFacing.Diagonal && size == Vector2Int.one) return candidate.Rotation * 90f + 45f;
            if (placement.Facing == PropFacing.AgainstDiagonal && _rules.TryDiagonalBeside(candidate.Rect.min, out DiagonalWall wall))
            {
                Vector2Int normal = wall.NormalToward(candidate.Rect.min);
                return Mathf.Atan2(normal.x, normal.y) * Mathf.Rad2Deg;
            }
            return candidate.Rotation * 90f;
        }

        // Where a prop of a placement stands on its tiles: the middle, set back against the wall
        // for a wall prop one tile deep, and jittered where the placement asks. `prefab`: what
        // stands there, when already chosen. Another size of a prop isn't jittered, as the reach
        // is written for the listed one and a bigger one would poke into its neighbours.
        private Vector2 PositionOf(PropCandidate candidate, RoomPropPlacement placement, Vector2Int size, int pile, GameObject prefab,
                                   RandomStream random)
        {
            Vector2 forward = candidate.Forward;
            Vector2 position = candidate.Rect.center;
            if (placement.Facing == PropFacing.AgainstWall && size.y == 1 && pile == 1) position -= forward * SetBack(candidate, placement, prefab);
            if (placement.Jitter > 0f && size == Vector2Int.one && !placement.Symmetric && !PropSizing.IsVariant(placement, prefab))
                position += Jitter(placement, forward, random);
            return position;
        }

        // How far a wall prop sits from its tile's middle toward the wall: flush, its back on the
        // face of the wall it stands against. Its back is the one standing there's, or before one
        // is chosen the deepest of its prefabs, so none pokes into the wall. With nothing solid to
        // measure (a decoration) it moves the usual way.
        private float SetBack(PropCandidate candidate, RoomPropPlacement placement, GameObject standing)
        {
            if (!PropReach.TryGetBehindOrigin(standing, out float behind) && !TryGetDeepest(placement.Prefabs, out behind))
                return UnmeasuredWallOffset;

            float wallInset = 0f;
            foreach (Vector2Int tile in candidate.Rect.allPositionsWithin)
                wallInset = Mathf.Max(wallInset, PropWallClearance.WallInset(_structure, tile, -candidate.Forward));
            return PropWallClearance.SetBack(behind, wallInset);
        }

        private static bool TryGetDeepest(GameObject[] prefabs, out float behind)
        {
            behind = 0f;
            bool solid = false;
            if (prefabs == null) return false;
            foreach (GameObject prefab in prefabs)
            {
                if (!PropReach.TryGetBehindOrigin(prefab, out float depth)) continue;
                behind = Mathf.Max(behind, depth);
                solid = true;
            }
            return solid;
        }

        // Along the wall for wall props, any way for the rest.
        private static Vector2 Jitter(RoomPropPlacement placement, Vector2 forward, RandomStream random)
        {
            float reach = placement.Jitter * JitterReach;
            if (placement.Facing == PropFacing.AgainstWall)
                return new Vector2(Mathf.Abs(forward.y), Mathf.Abs(forward.x)) * random.Range(-reach, reach);
            return new Vector2(random.Range(-reach, reach), random.Range(-reach, reach));
        }

        // One prop of a placement, on the tiles of its candidate.
        private static PlannedProp Single(GameObject prefab, Vector2 position, float yaw, PropCandidate candidate, RoomPropPlacement placement, Vector2Int size)
        {
            Vector2 stretch = placement.Stretch ? (Vector2)size : Vector2.one;
            return new PlannedProp(prefab, position, yaw, candidate.Rect, placement.Decor, stretch, placement.Decor ? null : placement.Activity);
        }
    }
}
