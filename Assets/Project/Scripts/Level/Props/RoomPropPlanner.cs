using System;
using System.Collections.Generic;
using UnityEngine;
using CGD.Core;

namespace CGD.Level
{
    // Furnishes one room from RoomPropPlacements, in the order they are added: each picks tiles
    // that carry its tags, sit in its zone, keep its spacing and have the floor in front it
    // asks for, and claims them (Prop) so later placements, enemies and consoles go elsewhere.
    //
    // A placement may set pieces round each prop (a group: chairs round a card table), stand
    // near what an earlier keyed placement put down (loungers round the pool) and grow with the
    // room (a pool basin), its prefab stretched to the floor it gets.
    //
    // Whatever a placement asks, a prop is only put down if every free tile of the room stays
    // reachable from every doorway (RoomStructure.TryClaim). Clutter stops at a share of the
    // floor (MaxFill), so a room is never packed solid. Add the important things first —
    // what a player comes for, then furniture, then cover and loose clutter — as each one
    // takes space the next can't have.
    //
    // Placements added as *refinable* may be moved afterwards, one prop at a time (IRefinablePlan,
    // RoomPlanRefiner): the loose cover and clutter that a room's traits depend on.
    public partial class RoomPropPlanner : IRefinablePlan
    {
        // How far an AgainstWall prop one tile deep with nothing solid to measure (a decoration)
        // moves from its tile's middle toward the wall, in tiles; a solid one goes flush (SetBack).
        private const float UnmeasuredWallOffset = 0.25f;
        // Props in a pile stand this far from the tile's middle along each axis, in tiles.
        private const float PileOffset = 0.22f;
        // How far a fully jittered prop wanders from its spot, in tiles.
        private const float JitterReach = 0.2f;
        // How far a pile's members are turned off square, in degrees.
        private const float PileTurn = 12f;

        // Share of the floor props may take by default, with pillars and furniture counted in.
        public const float DefaultFillShare = 0.35f;
        // Floor area a placement's Count is written for, and how far room size may scale it.
        private const float ReferenceTiles = 64f;
        // Up to 4x: a hall of 300-450 tiles capped at 2x was furnished at a third of a small room's density.
        private const float MinScale = 0.4f, MaxScale = 4f;
        private const int MaxPile = 4;

        private static readonly Vector2[] Quarters = { new(-1f, -1f), new(1f, -1f), new(-1f, 1f), new(1f, 1f) };

        private readonly RoomStructure _structure;
        private readonly RandomStream _random;
        private readonly int _fillCap;
        private readonly float _fillShare;
        private readonly float _countScale;
        private readonly float _concealmentScale;
        private readonly RectInt _bounds;
        // What a standing eye sees (the traits, the arrival's view) and what a crouching one does:
        // cover goes where someone crouched has nothing to hide behind, so a crate breaks a
        // crouched firing lane though a standing eye sees over it.
        private readonly SightlineMap _sight;
        private readonly SightlineMap _coverSight;
        // What can be seen from each tile, in every direction, standing and crouched; only for the
        // readers that asked for it (IsovistUse).
        private readonly RoomVisibility _visibility;
        private readonly RoomVisibility _coverVisibility;
        private readonly bool _traitsUseIsovist;
        private readonly RouteMap _routes;
        private readonly PropPlacementRules _rules;
        private readonly PropSelector _selector;
        private readonly List<PlannedProp> _planned = new();
        // Scratch for PropObstruction.
        private readonly List<Vector2[]> _boxes = new();
        private readonly List<PropPlacementOutcome> _outcomes = new();
        // What each keyed placement put down (RoomPropPlacement.Key), for the ones Near it.
        private readonly Dictionary<string, List<RectInt>> _keyed = new();
        // Every activity area marked out (RoomPropPlacement.Area), whatever its key.
        private readonly List<RectInt> _areas = new();
        // The props that may be moved (placements added refinable, RoomPropPlacement.CanRelocate), in the order they went down.
        private readonly List<PlacedPiece> _pieces = new();
        private int _claimed;
        private bool _hitFillCap;
        // Whether the placement being added records its props as movable pieces.
        private bool _recordsPieces;

        // fillShare: the part of the floor props may take (a clean hall less, a crowded office
        // more). countScale multiplies every placement's count, required ones excepted;
        // concealmentScale multiplies it again for placements of concealment props. `isovist`: which
        // readings of the room see in every direction rather than along rows and columns.
        public RoomPropPlanner(RoomStructure structure, Vector2 anchor, RandomStream random, float fillShare = DefaultFillShare,
                               float countScale = 1f, float concealmentScale = 1f, IsovistUse isovist = IsovistUse.None)
        {
            _structure  = structure;
            _random     = random;
            _fillShare  = Mathf.Clamp01(fillShare);
            _fillCap    = Mathf.FloorToInt(structure.Footprint.Count * _fillShare);
            _countScale = Mathf.Max(0f, countScale);
            _concealmentScale = Mathf.Max(0f, concealmentScale);

            foreach (Vector2Int tile in structure.Footprint.Tiles)
                if (structure.Has(tile, RoomTileTags.Structure | RoomTileTags.Prop)) _claimed++;

            _bounds   = structure.Footprint.Bounds;
            _sight      = new SightlineMap(structure);
            _coverSight = new SightlineMap(structure, new SightBlocking(structure, SightBlocking.CrouchingEyeHeight));
            _traitsUseIsovist = (isovist & IsovistUse.Traits) != 0;
            if (_traitsUseIsovist) _visibility = new RoomVisibility(structure, _sight.Blocking);
            if ((isovist & IsovistUse.Cover) != 0) _coverVisibility = new RoomVisibility(structure, _coverSight.Blocking);
            _routes   = new RouteMap(structure);
            _rules    = new PropPlacementRules(structure, anchor, _coverSight, _routes, _keyed, _areas);
            _selector = new PropSelector(_rules, _sight, _coverSight, random, structure, _planned, _coverVisibility);
        }

        public IReadOnlyList<PlannedProp> Planned => _planned;
        // How the furnished room reads on each trait, from the sightlines kept while placing.
        public RoomTraitReading Traits => RoomTraitMeasure.Measure(_structure, _planned, _sight, _traitsUseIsovist ? _visibility : null);
        // One per placement added, in order: what it asked for and what it got.
        public IReadOnlyList<PropPlacementOutcome> Outcomes => _outcomes;

        // `exactConcealment`: concealment placements keep their counts whatever the
        // concealment scale (what a room type needs whoever holds it). `zones`: only in these
        // zones of the room (one faction's side of a Breach room), with counts that scale by
        // room size read from their floor alone; null = the whole room. `countScale`: these
        // placements' counts only, on top of the room's (a frontier faction's thinner props).
        // `refinable`: the props may be moved afterwards, where their placement allows it.
        public void Add(IEnumerable<RoomPropPlacement> placements, bool exactConcealment = false, ICollection<int> zones = null,
                        float countScale = 1f, bool refinable = false)
        {
            foreach (RoomPropPlacement placement in placements) Add(placement, exactConcealment, zones, countScale, refinable);
        }

        // Places one kind of furnishing; returns how many it placed.
        public int Add(RoomPropPlacement placement, bool exactConcealment = false, ICollection<int> zones = null, float countScale = 1f,
                       bool refinable = false)
        {
            if (placement == null || !placement.IsUsed) return 0;
            if (zones != null && zones.Count == 0) return 0;
            // A room with no diagonal walls has no halves to fill: not a shortfall.
            if (placement.HalfTile && _structure.Diagonals.Count == 0) return 0;
            // A piece for bigger rooms is left out of a small one: not a shortfall.
            if (placement.MinRoomTiles > 0 && FloorTiles(zones) < placement.MinRoomTiles) return 0;

            _recordsPieces = refinable && placement.CanRelocate;

            int asked = 0, placed = 0;
            bool hitFillCap = false, relaxed = false;
            foreach (ICollection<int> area in Areas(placement, zones))
            {
                int count = Scaled(placement, RollCount(placement, area), exactConcealment, countScale);
                if (count <= 0) continue;

                asked += count;
                placed += placement.HalfTile ? PlaceInHalves(placement, count, area) : PlaceIn(placement, count, area, ref hitFillCap, ref relaxed);
            }
            if (asked > 0) _outcomes.Add(new PropPlacementOutcome(placement, asked, placed, hitFillCap, relaxed));
            return placed;
        }

        // Where a placement's count applies: the zones it was given as one area, or with Each
        // Zone, every zone it may use on its own (each cabin of a row, each bay of a ward).
        private IEnumerable<ICollection<int>> Areas(RoomPropPlacement placement, ICollection<int> zones)
        {
            if (!placement.EachZone)
            {
                yield return zones;
                yield break;
            }
            for (int zone = 0; zone < _structure.ZoneCount; zone++)
            {
                if (zones != null && !zones.Contains(zone)) continue;
                if (placement.Zone == PropZone.Largest && zone != _structure.LargestZone) continue;
                if (placement.Zone == PropZone.Others && zone == _structure.LargestZone) continue;
                yield return new[] { zone };
            }
        }

        // Puts down up to `count` in the open halves of the diagonal walls' tiles (PropHalves), at
        // random among them, each facing out of the wall with its back clear of it (PropHalves.SpotIn);
        // a half too small for the prop drawn is left empty. They take none of the grid's floor;
        // the room's structure keeps their heights for sight.
        private int PlaceInHalves(RoomPropPlacement placement, int count, ICollection<int> zones)
        {
            if (placement.Prefabs == null || placement.Prefabs.Length == 0) return 0;
            List<(Vector2Int tile, Vector2Int normal)> halves = PropHalves.Open(_structure, zones);
            int placed = 0;
            while (placed < count && halves.Count > 0)
            {
                int pick = _random.Range(0, halves.Count);
                var (tile, normal) = halves[pick];
                halves.RemoveAt(pick);

                GameObject prefab = _random.Pick(placement.Prefabs);
                _structure.TryGetDiagonal(tile, out DiagonalWall wall);
                var prop = new PlannedProp(prefab, PropHalves.SpotIn(wall, normal, prefab), PropHalves.YawOf(normal),
                                           new RectInt(tile, Vector2Int.one), placement.Decor);
                if (!placement.Decor && PropObstruction.Find(_structure, prop, _boxes) != null) continue;

                _structure.TryAddHalfProp(tile, normal, PropHeights.Of(prefab));
                _planned.Add(prop);
                placed++;
            }
            return placed;
        }

        // Whether any of the `count` props planned from `first` on reaches into the room's structure.
        private bool Obstructed(int first, int count)
        {
            for (int i = first; i < first + count; i++)
                if (PropObstruction.Find(_structure, _planned[i], _boxes) != null) return true;
            return false;
        }

        // Puts down up to `count` in one area; a Required placement that finds no spot is
        // loosened until it does.
        private int PlaceIn(RoomPropPlacement placement, int count, ICollection<int> zones, ref bool hitFillCap, ref bool relaxed)
        {
            _hitFillCap = false;
            var own = new List<RectInt>();
            int placed = Fill(placement, count, required: false, zones, own);
            hitFillCap |= _hitFillCap;
            for (int level = 1; placed == 0 && placement.Required && level <= 2; level++)
            {
                placed  = Fill(placement.Relaxed(level), 1, required: true, zones, own);
                relaxed |= placed > 0;
            }
            Remember(placement.Key, own);
            return placed;
        }

        private void Remember(string key, List<RectInt> placed)
        {
            if (string.IsNullOrEmpty(key) || placed.Count == 0) return;
            if (!_keyed.TryGetValue(key, out List<RectInt> rects)) _keyed[key] = rects = new List<RectInt>();
            rects.AddRange(placed);
        }

        private int RollCount(RoomPropPlacement placement, ICollection<int> zones)
        {
            int count = placement.Count.Evaluate(_random);
            if (!placement.ScaleByRoomSize || count <= 0) return count;

            float scale = Mathf.Clamp(FloorTiles(zones) / ReferenceTiles, MinScale, MaxScale);
            return Mathf.Max(1, Mathf.RoundToInt(count * scale));
        }

        private int FloorTiles(ICollection<int> zones)
        {
            if (zones == null) return _structure.Footprint.Count;
            int tiles = 0;
            foreach (Vector2Int tile in _structure.Footprint.Tiles)
                if (zones.Contains(_structure.ZoneOf(tile))) tiles++;
            return tiles;
        }

        // What the room's style does to a placement's count: Required placements are exempt.
        private int Scaled(RoomPropPlacement placement, int count, bool exactConcealment, float countScale)
        {
            if (placement.Required || count <= 0) return count;

            float scale = _countScale * Mathf.Max(0f, countScale);
            if (!exactConcealment && !Mathf.Approximately(_concealmentScale, 1f) && Conceals(placement)) scale *= _concealmentScale;
            return Mathf.Approximately(scale, 1f) ? count : Mathf.Max(1, Mathf.RoundToInt(count * scale));
        }

        private static bool Conceals(RoomPropPlacement placement)
        {
            foreach (GameObject prefab in placement.Prefabs)
                if (RoomTraitMeasure.Conceals(prefab)) return true;
            if (!placement.HasMembers) return false;
            foreach (PropMember member in placement.Members)
                foreach (GameObject prefab in member.Prefabs)
                    if (RoomTraitMeasure.Conceals(prefab)) return true;
            return false;
        }

    }
}
