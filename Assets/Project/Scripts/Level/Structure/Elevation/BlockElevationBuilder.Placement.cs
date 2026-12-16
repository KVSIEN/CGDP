using System.Collections.Generic;
using CGD.Algorithms;
using UnityEngine;
using CGD.Core;

namespace CGD.Level
{
    // Where a block of raised ground goes: against a wall or out in the room, and what fits there.
    internal sealed partial class BlockElevationBuilder
    {
        // `depth` rows of `length` tiles standing out from a stretch of the room's wall, all of it
        // free floor nothing keeps clear. `back` is the side the wall is on. A tile's rank is the
        // highest tier that reaches it: inner tiers keep in from the front and the ends. A stage
        // mostly backs onto the wall across from the way in, and stands centred on the room's middle.
        private List<(Vector2Int, int)> AgainstAWall(RoomStructure structure, RandomStream random, int depth, int length, out Vector2Int back)
        {
            if (_entrance.HasValue) return AtTheEntrance(structure, random, _entrance.Value, depth, length, out back);

            back = GridNeighbours.Four[random.Range(0, GridNeighbours.Four.Length)];
            if (IsStage && random.Chance(StageOnAxis) && structure.Arrival.HasValue) back = FarSide(structure);
            RoomFootprint footprint = structure.Footprint;
            var starts = new List<Vector2Int>();
            foreach (Vector2Int tile in footprint.Tiles)
                if (!footprint.Contains(tile + back)) starts.Add(tile);
            if (starts.Count == 0) return null;

            Vector2Int start = starts[random.Range(0, starts.Count)];
            var along = new Vector2Int(back.y, back.x);
            if (random.Chance(0.5f)) along = -along;
            if (IsStage) start = Centred(starts, footprint.Anchor, along, length);

            var tiles = new List<(Vector2Int, int)>(depth * length);
            for (int i = 0; i < length; i++)
            {
                if (footprint.Contains(start + along * i + back)) return null;   // the back row stays against the wall
                for (int j = 0; j < depth; j++)
                {
                    Vector2Int tile = start + along * i - back * j;
                    if (!ElevationGround.IsBare(structure, tile)) return null;
                    int rank = Mathf.Min(Mathf.Min(i + 1, length - i), (depth - 1 - j) / Inset + 1);
                    tiles.Add((tile, rank));
                }
            }
            return tiles;
        }

        // As AgainstAWall, the block centred on a raisable entrance with its back row on the
        // doorway's wall (an even length leaning either way), so the entrance is on the back row's
        // middle: the highest tier the block's size gives reaches it. Its tiles are free floor not
        // kept clear for anything but the entrance itself (its front and its route on).
        private List<(Vector2Int, int)> AtTheEntrance(RoomStructure structure, RandomStream random, RaisableEntrance entrance,
                                                      int depth, int length, out Vector2Int back)
        {
            back = entrance.Outward;
            var along = new Vector2Int(back.y, back.x);
            if (random.Chance(0.5f)) along = -along;
            Vector2Int start = entrance.Tile - along * ((length - 1) / 2);

            RoomFootprint footprint = structure.Footprint;
            var tiles = new List<(Vector2Int, int)>(depth * length);
            for (int i = 0; i < length; i++)
            {
                if (footprint.Contains(start + along * i + back)) return null;
                for (int j = 0; j < depth; j++)
                {
                    Vector2Int tile = start + along * i - back * j;
                    if (!IsEntranceGround(structure, tile)) return null;
                    int rank = Mathf.Min(Mathf.Min(i + 1, length - i), (depth - 1 - j) / Inset + 1);
                    tiles.Add((tile, rank));
                }
            }
            return tiles;
        }

        // Free floor on the doorways' level, outside any building, kept clear for nothing but the
        // entrance being built at (its front and route): no centre spot, structure, stairs or deck.
        private static bool IsEntranceGround(RoomStructure structure, Vector2Int tile)
        {
            const RoomTileTags Kept = RoomTileTags.Centre | RoomTileTags.Structure | RoomTileTags.Stairs | RoomTileTags.Overpass;
            return structure.IsFree(tile) && !structure.Has(tile, Kept) && structure.LevelOf(tile) == 0 && !structure.SpaceAt(tile).HasValue;
        }

        // A `depth` by `length` block with floor all round it, away from the walls. No side is a
        // back, so `back` is zero. Bridged: the row across the middle of its length stays level
        // with the room (still free floor, so nothing stands on the bridge), and the floor is one
        // tier only: a deeper tier would leave the bridge two levels above its neighbours.
        // An island stands as near the room's middle as its routes and centre spot leave room for:
        // one of the IslandChoices nearest spots that fit.
        private List<(Vector2Int, int)> OutInTheRoom(RoomStructure structure, RandomStream random, int depth, int length, bool bridged, out Vector2Int back)
        {
            back = Vector2Int.zero;
            RoomFootprint footprint = structure.Footprint;
            Vector2Int corner = footprint.Tiles[random.Range(0, footprint.Tiles.Count)];
            bool longAlongX = random.Chance(0.5f);
            Vector2Int size = longAlongX ? new Vector2Int(length, depth) : new Vector2Int(depth, length);
            if (_kind == ElevationKind.Island && !TryNearTheMiddle(structure, size, random, out corner)) return null;
            int bridgeAt = bridged && length >= BridgedLength ? length / 2 : -1;

            var tiles = new List<(Vector2Int, int)>(depth * length);
            for (int y = 0; y < size.y; y++)
                for (int x = 0; x < size.x; x++)
                {
                    Vector2Int tile = corner + new Vector2Int(x, y);
                    if (!footprint.IsInterior(tile, SunkenMargin) || !ElevationGround.IsBare(structure, tile)) return null;
                    if ((longAlongX ? x : y) == bridgeAt) continue;

                    int inset = Mathf.Min(Mathf.Min(x, size.x - 1 - x), Mathf.Min(y, size.y - 1 - y));
                    tiles.Add((tile, bridgeAt >= 0 ? 1 : inset / Inset + 1));
                }
            return tiles;
        }

        // Flights onto a platform's tier from the floor in front of it, or down into a sunken
        // floor's from the floor round it, nearest the room's centre first (so the first faces into
        // the room), kept apart from each other: one to each separate piece of it, then spread
        // round it up to Stairs, as many as the role asks (ElevationAccess). `region`: the tier and
        // every tier above it. `below`: the tier it stands on, which every tile of a flight outside
        // the region must be on (null for the first tier, on the room's floor).
        private List<StairFlight> ChooseStairs(RoomStructure structure, List<Vector2Int> region, Vector2Int back,
                                               HashSet<Vector2Int> below, HashSet<Vector2Int> cuts, RandomStream random)
        {
            var inside = new HashSet<Vector2Int>(region);
            Vector2 centre = structure.Footprint.Anchor;
            var candidates = new List<(StairFlight stairs, float score, int order)>();
            foreach (Vector2Int tile in region)
                foreach (Vector2Int side in GridNeighbours.Four)
                {
                    if (inside.Contains(tile + side) || side == back) continue;

                    // A platform's or an island's flight stands in front of it and climbs onto it; a
                    // sunken floor's stands just inside its rim and climbs out of it.
                    StairFlight stairs = IsRaised ? new StairFlight(tile + side * _rise, -side, rise: _rise)
                                                  : new StairFlight(tile - side * (_rise - 1), side, rise: _rise);
                    if (!CanStand(structure, stairs, inside, below) || OnACut(stairs, cuts)) continue;

                    float distance = Vector2.Distance(stairs.Tile + Vector2.one * 0.5f, centre);
                    candidates.Add((stairs, distance + random.Value, candidates.Count));
                }
            // List.Sort is unstable: ties fall back to the order the candidates were found in, so the choice is seeded.
            candidates.Sort((a, b) => a.score != b.score ? a.score.CompareTo(b.score) : a.order.CompareTo(b.order));
            var preferred = new List<StairFlight>(candidates.Count);
            foreach (var candidate in candidates) preferred.Add(candidate.stairs);

            List<HashSet<Vector2Int>> pieces = Pieces(region);
            // A stage's stairs are symmetric or it isn't built there: the rule tries it smaller or elsewhere.
            if (IsStage) return StageStairs(preferred, region, back, random.Chance(WideStageStairs));
            int wanted = ElevationAccess.Ways(_role, Mathf.Max(pieces.Count, _stairs.Evaluate(random)), region.Count);
            ElevationAccess.SeenFirst(preferred, structure, preferred.Count);
            return ElevationAccess.Pick(preferred, pieces, Reaches, null, wanted, StairSpacing);
        }

        // The corner of a block of `size` that fits (bare floor away from the walls), one of the
        // IslandChoices whose middle is nearest the room's.
        private static bool TryNearTheMiddle(RoomStructure structure, Vector2Int size, RandomStream random, out Vector2Int corner)
        {
            RoomFootprint footprint = structure.Footprint;
            Vector2 middle = footprint.Anchor;
            var fits = new List<(Vector2Int corner, float distance)>();
            foreach (Vector2Int start in footprint.Tiles)
            {
                if (!Fits(structure, start, size)) continue;
                fits.Add((start, (start + (Vector2)size * 0.5f - middle).sqrMagnitude));
            }
            corner = default;
            if (fits.Count == 0) return false;

            // Footprint order breaks ties, so the choice is seeded.
            fits.Sort((a, b) => a.distance.CompareTo(b.distance));
            corner = fits[random.Range(0, Mathf.Min(IslandChoices, fits.Count))].corner;
            return true;
        }

        private static bool Fits(RoomStructure structure, Vector2Int corner, Vector2Int size)
        {
            for (int y = 0; y < size.y; y++)
                for (int x = 0; x < size.x; x++)
                {
                    Vector2Int tile = corner + new Vector2Int(x, y);
                    if (!structure.Footprint.IsInterior(tile, SunkenMargin) || !ElevationGround.IsBare(structure, tile)) return false;
                }
            return true;
        }
    }
}
